using AdLedger.Data.Sql;
using Dapper;

namespace AdLedger.Data.Reports;

public sealed record Metrics(long Impressions, long Clicks, decimal Spend, long Conversions, decimal Revenue);

public sealed record DateRange(DateOnly From, DateOnly To)
{
    public int Days => To.DayNumber - From.DayNumber + 1;

    /// <summary>The equal-length period immediately before this one.</summary>
    public DateRange Previous() => new(From.AddDays(-Days), From.AddDays(-1));
}

public sealed record SeriesPoint(DateOnly Date, Metrics Metrics);

public sealed record PublisherPoint(string Publisher, Metrics Metrics);

public sealed record DevicePoint(byte Device, Metrics Metrics);

public sealed record SourceFreshness(string Publisher, DateTime? LastSyncAt, string Status);

public sealed record CampaignAgg(int CampaignId, string Name, string Publisher, Metrics Metrics);

public sealed record AdAgg(int AdId, string Name, Metrics Metrics);

public sealed record CampaignDetailRow(
    int CampaignId, string Name, string Publisher, Metrics Totals, Metrics? Previous,
    IReadOnlyList<SeriesPoint> Series, IReadOnlyList<(DateOnly Date, decimal Score)> Anomalies,
    IReadOnlyList<AdAgg> Ads);

public sealed record DashboardSummaryData(
    Metrics Totals, Metrics Previous, IReadOnlyList<SeriesPoint> Series,
    IReadOnlyList<PublisherPoint> ByPublisher, IReadOnlyList<SourceFreshness> Freshness,
    int AnomalyCount);

/// <summary>
/// Every report reads one immutable metric version per key (FactDimension points
/// at it), so a restatement changes history without ever double counting.
/// </summary>
public sealed class ReportRepository(ITenantConnectionFactory tenantConnections)
{
    private const string Join = """
        FROM dbo.FactDimension d
        JOIN dbo.FactMetric m ON m.MetricId = d.MetricId
        JOIN dbo.Ad a ON a.TenantId = d.TenantId AND a.AdId = d.AdId
        JOIN dbo.Campaign c ON c.TenantId = a.TenantId AND c.CampaignId = a.CampaignId
        JOIN dbo.DataSource s ON s.TenantId = c.TenantId AND s.SourceId = c.SourceId
        WHERE d.StatDate BETWEEN @From AND @To
          AND (@Publisher IS NULL OR s.Publisher = @Publisher)
        """;

    private const string Aggregate = """
        COALESCE(SUM(m.Impressions), 0) AS Impressions,
        COALESCE(SUM(m.Clicks), 0) AS Clicks,
        COALESCE(SUM(m.Spend), 0) AS Spend,
        COALESCE(SUM(m.Conversions), 0) AS Conversions,
        COALESCE(SUM(m.Revenue), 0) AS Revenue
        """;

    // The plan for these joins estimates the tenant RLS predicate badly and picks
    // hash joins whose memory grant cannot be satisfied on this instance, so each
    // request waits on RESOURCE_SEMAPHORE for 20-25s with almost no CPU. Nested
    // loops need no grant, and MAXDOP 1 keeps the tiny aggregates serial.
    private const string Hint = "\n            OPTION (LOOP JOIN, MAXDOP 1)";

    private static string ForPreviousWindow(string sql) =>
        sql.Replace("@From", "@PrevFrom", StringComparison.Ordinal)
           .Replace("@To", "@PrevTo", StringComparison.Ordinal);

    /// <summary>
    /// The whole Overview in one round trip: six independent reads share one
    /// connection, one SESSION_CONTEXT setup and one batch instead of seven
    /// pooled connections opened one after another.
    /// </summary>
    public async Task<DashboardSummaryData> SummaryAsync(
        int tenantId, DateRange range, string? publisher, CancellationToken cancellationToken = default)
    {
        var previous = range.Previous();
        var parameters = new
        {
            From = range.From.ToDateTime(TimeOnly.MinValue),
            To = range.To.ToDateTime(TimeOnly.MinValue),
            PrevFrom = previous.From.ToDateTime(TimeOnly.MinValue),
            PrevTo = previous.To.ToDateTime(TimeOnly.MinValue),
            Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
        };

        var sql = $"""
            SELECT {Aggregate} {Join}{Hint};
            SELECT {Aggregate} {ForPreviousWindow(Join)}{Hint};
            SELECT d.StatDate AS Date, {Aggregate} {Join} GROUP BY d.StatDate ORDER BY d.StatDate{Hint};
            SELECT s.Publisher, {Aggregate} {Join} GROUP BY s.Publisher ORDER BY s.Publisher{Hint};
            SELECT Publisher, LastSyncAt, COALESCE(LastSyncStatus, 'queued') AS Status FROM dbo.DataSource ORDER BY Publisher;
            SELECT COUNT(*) FROM dbo.Anomaly WHERE StatDate BETWEEN @From AND @To;
            """;

        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));

        var totals = await multi.ReadSingleAsync<Metrics>();
        var previousTotals = await multi.ReadSingleAsync<Metrics>();
        var series = (await multi.ReadAsync<SeriesRow>())
            .Select(row => new SeriesPoint(DateOnly.FromDateTime(row.Date), row.ToMetrics()))
            .ToList();
        var byPublisher = (await multi.ReadAsync<PublisherRow>())
            .Select(row => new PublisherPoint(row.Publisher, row.ToMetrics()))
            .ToList();
        var freshness = (await multi.ReadAsync<SourceFreshness>()).ToList();
        var anomalyCount = await multi.ReadSingleAsync<int>();

        return new DashboardSummaryData(totals, previousTotals, series, byPublisher, freshness, anomalyCount);
    }

    public async Task<Metrics> TotalsAsync(int tenantId, DateRange range, string? publisher, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        return await connection.QuerySingleAsync<Metrics>(new CommandDefinition(
            $"SELECT {Aggregate} {Join}{Hint};",
            Parameters(range, publisher),
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<SeriesPoint>> SeriesAsync(
        int tenantId, DateRange range, string? publisher, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<SeriesRow>(new CommandDefinition(
            $"""
             SELECT d.StatDate AS Date, {Aggregate}
             {Join}
             GROUP BY d.StatDate
             ORDER BY d.StatDate{Hint};
             """,
            Parameters(range, publisher),
            cancellationToken: cancellationToken));

        return rows.Select(row => new SeriesPoint(DateOnly.FromDateTime(row.Date), row.ToMetrics())).ToList();
    }

    public async Task<IReadOnlyList<PublisherPoint>> ByPublisherAsync(
        int tenantId, DateRange range, string? publisher, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<PublisherRow>(new CommandDefinition(
            $"""
             SELECT s.Publisher, {Aggregate}
             {Join}
             GROUP BY s.Publisher
             ORDER BY s.Publisher{Hint};
             """,
            Parameters(range, publisher),
            cancellationToken: cancellationToken));

        return rows.Select(row => new PublisherPoint(row.Publisher, row.ToMetrics())).ToList();
    }

    public async Task<IReadOnlyList<DevicePoint>> ByDeviceAsync(
        int tenantId, DateRange range, string? publisher, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<DeviceRow>(new CommandDefinition(
            $"""
             SELECT d.Device, {Aggregate}
             {Join}
             GROUP BY d.Device
             ORDER BY d.Device{Hint};
             """,
            Parameters(range, publisher),
            cancellationToken: cancellationToken));

        return rows.Select(row => new DevicePoint(row.Device, row.ToMetrics())).ToList();
    }

    /// <summary>Per-campaign daily spend, the sample the histogram bins.</summary>
    public async Task<IReadOnlyList<decimal>> CampaignDailySpendAsync(
        int tenantId, DateRange range, string? publisher, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<decimal>(new CommandDefinition(
            """
            SELECT cd.Spend
            FROM dbo.CampaignDaily cd
            JOIN dbo.Campaign c ON c.TenantId = cd.TenantId AND c.CampaignId = cd.CampaignId
            JOIN dbo.DataSource s ON s.TenantId = c.TenantId AND s.SourceId = c.SourceId
            WHERE cd.StatDate BETWEEN @From AND @To
              AND (@Publisher IS NULL OR s.Publisher = @Publisher);
            """,
            Parameters(range, publisher),
            cancellationToken: cancellationToken));

        return rows.ToList();
    }

    public async Task<IReadOnlyList<SourceFreshness>> FreshnessAsync(int tenantId, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<SourceFreshness>(new CommandDefinition(
            """
            SELECT Publisher, LastSyncAt, COALESCE(LastSyncStatus, 'queued') AS Status
            FROM dbo.DataSource
            ORDER BY Publisher;
            """,
            cancellationToken: cancellationToken));

        return rows.ToList();
    }

    public async Task<int> AnomalyCountAsync(int tenantId, DateRange range, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM dbo.Anomaly WHERE StatDate BETWEEN @From AND @To;",
            new { From = range.From.ToDateTime(TimeOnly.MinValue), To = range.To.ToDateTime(TimeOnly.MinValue) },
            cancellationToken: cancellationToken));
    }

    public async Task<(IReadOnlyList<CampaignAgg> Items, int Total)> CampaignsAsync(
        int tenantId, DateRange range, string? publisher, string? search,
        string sort, string direction, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var (orderBy, expression) = SortOf(sort);
        var dir = direction == "asc" ? "ASC" : "DESC";

        var sql = $"""
            WITH agg AS (
                SELECT c.CampaignId, c.Name, s.Publisher, {Aggregate}
                {Join}
                  AND (@Search IS NULL OR c.Name LIKE '%' + @Search + '%')
                GROUP BY c.CampaignId, c.Name, s.Publisher
            )
            SELECT CampaignId, Name, Publisher, Impressions, Clicks, Spend, Conversions, Revenue,
                   COUNT(*) OVER () AS Total
            FROM agg
            ORDER BY CASE WHEN {expression} IS NULL THEN 1 ELSE 0 END, {expression} {dir}, CampaignId
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY{Hint};
            """;

        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<CampaignRow>(new CommandDefinition(
            sql,
            new
            {
                From = range.From.ToDateTime(TimeOnly.MinValue),
                To = range.To.ToDateTime(TimeOnly.MinValue),
                Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                Offset = (page - 1) * pageSize,
                PageSize = pageSize,
            },
            cancellationToken: cancellationToken));

        var list = rows.ToList();
        var total = list.Count == 0 ? await CountCampaignsAsync(tenantId, range, publisher, search, cancellationToken) : list[0].Total;
        return (list.Select(row => new CampaignAgg(row.CampaignId, row.Name, row.Publisher, row.ToMetrics())).ToList(), total);
    }

    public async Task<IReadOnlyList<CampaignAgg>> CampaignRowsAsync(
        int tenantId, DateRange range, string? publisher, string? search,
        string sort, string direction, CancellationToken cancellationToken = default)
    {
        var (_, expression) = SortOf(sort);
        var dir = direction == "asc" ? "ASC" : "DESC";

        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<CampaignRow>(new CommandDefinition(
            $"""
             WITH agg AS (
                 SELECT c.CampaignId, c.Name, s.Publisher, {Aggregate}
                 {Join}
                   AND (@Search IS NULL OR c.Name LIKE '%' + @Search + '%')
                 GROUP BY c.CampaignId, c.Name, s.Publisher
             )
             SELECT CampaignId, Name, Publisher, Impressions, Clicks, Spend, Conversions, Revenue, 0 AS Total
             FROM agg
             ORDER BY CASE WHEN {expression} IS NULL THEN 1 ELSE 0 END, {expression} {dir}, CampaignId{Hint};
             """,
            new
            {
                From = range.From.ToDateTime(TimeOnly.MinValue),
                To = range.To.ToDateTime(TimeOnly.MinValue),
                Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            },
            cancellationToken: cancellationToken));

        return rows.Select(row => new CampaignAgg(row.CampaignId, row.Name, row.Publisher, row.ToMetrics())).ToList();
    }

    public async Task<CampaignDetailRow?> CampaignDetailAsync(
        int tenantId, int campaignId, DateRange range, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);

        var campaign = await connection.QuerySingleOrDefaultAsync<CampaignHead>(new CommandDefinition(
            """
            SELECT c.CampaignId, c.Name, s.Publisher
            FROM dbo.Campaign c
            JOIN dbo.DataSource s ON s.TenantId = c.TenantId AND s.SourceId = c.SourceId
            WHERE c.CampaignId = @CampaignId;
            """,
            new { CampaignId = campaignId },
            cancellationToken: cancellationToken));

        if (campaign is null)
        {
            return null;
        }

        async Task<Metrics> TotalsFor(DateRange window) =>
            await connection.QuerySingleAsync<Metrics>(new CommandDefinition(
                $"""
                 SELECT {Aggregate}
                 FROM dbo.FactDimension d
                 JOIN dbo.FactMetric m ON m.MetricId = d.MetricId
                 JOIN dbo.Ad a ON a.TenantId = d.TenantId AND a.AdId = d.AdId
                 WHERE a.CampaignId = @CampaignId AND d.StatDate BETWEEN @From AND @To{Hint};
                 """,
                new { CampaignId = campaignId, From = window.From.ToDateTime(TimeOnly.MinValue), To = window.To.ToDateTime(TimeOnly.MinValue) },
                cancellationToken: cancellationToken));

        var totals = await TotalsFor(range);
        var previous = await TotalsFor(range.Previous());

        var series = (await connection.QueryAsync<SeriesRow>(new CommandDefinition(
            $"""
             SELECT d.StatDate AS Date, {Aggregate}
             FROM dbo.FactDimension d
             JOIN dbo.FactMetric m ON m.MetricId = d.MetricId
             JOIN dbo.Ad a ON a.TenantId = d.TenantId AND a.AdId = d.AdId
             WHERE a.CampaignId = @CampaignId AND d.StatDate BETWEEN @From AND @To
             GROUP BY d.StatDate
             ORDER BY d.StatDate{Hint};
             """,
            new { CampaignId = campaignId, From = range.From.ToDateTime(TimeOnly.MinValue), To = range.To.ToDateTime(TimeOnly.MinValue) },
            cancellationToken: cancellationToken)))
            .Select(row => new SeriesPoint(DateOnly.FromDateTime(row.Date), row.ToMetrics()))
            .ToList();

        var anomalies = (await connection.QueryAsync<AnomalyRow>(new CommandDefinition(
            """
            SELECT StatDate, Score FROM dbo.Anomaly
            WHERE CampaignId = @CampaignId AND StatDate BETWEEN @From AND @To
            ORDER BY StatDate;
            """,
            new { CampaignId = campaignId, From = range.From.ToDateTime(TimeOnly.MinValue), To = range.To.ToDateTime(TimeOnly.MinValue) },
            cancellationToken: cancellationToken)))
            .Select(row => (DateOnly.FromDateTime(row.StatDate), (decimal)row.Score))
            .ToList();

        var ads = (await connection.QueryAsync<AdRow>(new CommandDefinition(
            $"""
             SELECT a.AdId, a.Name, {Aggregate}
             FROM dbo.FactDimension d
             JOIN dbo.FactMetric m ON m.MetricId = d.MetricId
             JOIN dbo.Ad a ON a.TenantId = d.TenantId AND a.AdId = d.AdId
             WHERE a.CampaignId = @CampaignId AND d.StatDate BETWEEN @From AND @To
             GROUP BY a.AdId, a.Name
             ORDER BY Spend DESC{Hint};
             """,
            new { CampaignId = campaignId, From = range.From.ToDateTime(TimeOnly.MinValue), To = range.To.ToDateTime(TimeOnly.MinValue) },
            cancellationToken: cancellationToken)))
            .Select(row => new AdAgg(row.AdId, row.Name, row.ToMetrics()))
            .ToList();

        return new CampaignDetailRow(campaign.CampaignId, campaign.Name, campaign.Publisher, totals, previous, series, anomalies, ads);
    }

    private async Task<int> CountCampaignsAsync(
        int tenantId, DateRange range, string? publisher, string? search, CancellationToken cancellationToken)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"""
             SELECT COUNT(DISTINCT c.CampaignId)
             {Join}
               AND (@Search IS NULL OR c.Name LIKE '%' + @Search + '%'){Hint};
             """,
            new
            {
                From = range.From.ToDateTime(TimeOnly.MinValue),
                To = range.To.ToDateTime(TimeOnly.MinValue),
                Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            },
            cancellationToken: cancellationToken));
    }

    /// <summary>Only the eight documented sorts are accepted; the direction is never interpolated raw.</summary>
    private static (string OrderBy, string Expression) SortOf(string sort) => sort switch
    {
        "name" => ("Name", "Name"),
        "impressions" => ("Impressions", "Impressions"),
        "clicks" => ("Clicks", "Clicks"),
        "ctr" => ("Ctr", "CASE WHEN Impressions = 0 THEN NULL ELSE Clicks * 1.0 / Impressions END"),
        "conversions" => ("Conversions", "Conversions"),
        "cpa" => ("Cpa", "CASE WHEN Conversions = 0 THEN NULL ELSE Spend / Conversions END"),
        "roas" => ("Roas", "CASE WHEN Spend = 0 THEN NULL ELSE Revenue / Spend END"),
        _ => ("Spend", "Spend"),
    };

    private static object Parameters(DateRange range, string? publisher) => new
    {
        From = range.From.ToDateTime(TimeOnly.MinValue),
        To = range.To.ToDateTime(TimeOnly.MinValue),
        Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
    };

    private sealed class SeriesRow
    {
        public DateTime Date { get; init; }
        public long Impressions { get; init; }
        public long Clicks { get; init; }
        public decimal Spend { get; init; }
        public long Conversions { get; init; }
        public decimal Revenue { get; init; }

        public Metrics ToMetrics() => new(Impressions, Clicks, Spend, Conversions, Revenue);
    }

    private sealed class PublisherRow
    {
        public string Publisher { get; init; } = string.Empty;
        public long Impressions { get; init; }
        public long Clicks { get; init; }
        public decimal Spend { get; init; }
        public long Conversions { get; init; }
        public decimal Revenue { get; init; }

        public Metrics ToMetrics() => new(Impressions, Clicks, Spend, Conversions, Revenue);
    }

    private sealed class DeviceRow
    {
        public byte Device { get; init; }
        public long Impressions { get; init; }
        public long Clicks { get; init; }
        public decimal Spend { get; init; }
        public long Conversions { get; init; }
        public decimal Revenue { get; init; }

        public Metrics ToMetrics() => new(Impressions, Clicks, Spend, Conversions, Revenue);
    }

    private sealed class CampaignRow
    {
        public int CampaignId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Publisher { get; init; } = string.Empty;
        public long Impressions { get; init; }
        public long Clicks { get; init; }
        public decimal Spend { get; init; }
        public long Conversions { get; init; }
        public decimal Revenue { get; init; }
        public int Total { get; init; }

        public Metrics ToMetrics() => new(Impressions, Clicks, Spend, Conversions, Revenue);
    }

    private sealed class CampaignHead
    {
        public int CampaignId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Publisher { get; init; } = string.Empty;
    }

    private sealed class AdRow
    {
        public int AdId { get; init; }
        public string Name { get; init; } = string.Empty;
        public long Impressions { get; init; }
        public long Clicks { get; init; }
        public decimal Spend { get; init; }
        public long Conversions { get; init; }
        public decimal Revenue { get; init; }

        public Metrics ToMetrics() => new(Impressions, Clicks, Spend, Conversions, Revenue);
    }
}

public sealed record AnomalyRow(DateTime StatDate, decimal Score)
{
    public DateTime StatDate { get; init; } = StatDate;
    public decimal Score { get; init; } = Score;
}
