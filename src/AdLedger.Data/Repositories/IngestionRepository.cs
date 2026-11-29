using AdLedger.Data.Ingestion;
using AdLedger.Data.Sql;
using Dapper;

namespace AdLedger.Data.Repositories;

public sealed record SourceRow(
    int SourceId,
    string Publisher,
    string ExternalAccountId,
    DateTime? LastSyncAt,
    string? LastSyncStatus);

public sealed record BatchRow(
    Guid BatchId,
    int SourceId,
    string Publisher,
    DateTime DateFrom,
    DateTime DateTo,
    string Status,
    int Received,
    int Inserted,
    int Changed,
    int Unchanged,
    int Stale,
    int Duplicate,
    int Rejected,
    string? Error,
    DateTime? StartedAt,
    DateTime? FinishedAt);

public sealed class IngestionRepository(ITenantConnectionFactory tenantConnections)
{
    public async Task<IReadOnlyList<SourceRow>> SourcesAsync(int tenantId, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<SourceRow>(new CommandDefinition(
            """
            SELECT SourceId, Publisher, ExternalAccountId, LastSyncAt, LastSyncStatus
            FROM dbo.DataSource
            ORDER BY Publisher, SourceId;
            """,
            cancellationToken: cancellationToken));
        return rows.ToList();
    }

    public async Task<bool> SourceExistsAsync(int tenantId, int sourceId, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM dbo.DataSource WHERE SourceId = @SourceId;",
            new { SourceId = sourceId },
            cancellationToken: cancellationToken)) == 1;
    }

    /// <summary>Queues a batch. The worker picks it up; the API never fetches inline.</summary>
    public async Task<Guid> EnqueueAsync(
        int tenantId, int sourceId, DateOnly from, DateOnly to, string? correlationId, CancellationToken cancellationToken = default)
    {
        var batchId = Guid.NewGuid();
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO dbo.IngestBatch (BatchId, TenantId, SourceId, DateFrom, DateTo, Status, CorrelationId)
            VALUES (@BatchId, @TenantId, @SourceId, @DateFrom, @DateTo, 'queued', @CorrelationId);

            UPDATE dbo.DataSource SET LastSyncStatus = 'queued' WHERE SourceId = @SourceId;
            """,
            new
            {
                BatchId = batchId,
                TenantId = tenantId,
                SourceId = sourceId,
                DateFrom = from.ToDateTime(TimeOnly.MinValue),
                DateTo = to.ToDateTime(TimeOnly.MinValue),
                CorrelationId = correlationId is null || correlationId.Length <= 64 ? correlationId : correlationId[..64],
            },
            cancellationToken: cancellationToken));

        return batchId;
    }

    public async Task<(IReadOnlyList<BatchRow> Items, int Total)> BatchesAsync(
        int tenantId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var items = await connection.QueryAsync<BatchRow>(new CommandDefinition(
            """
            SELECT b.BatchId, b.SourceId, s.Publisher, b.DateFrom, b.DateTo, b.Status,
                   b.Received, b.Inserted, b.Changed, b.Unchanged, b.Stale, b.Duplicate, b.Rejected,
                   b.[Error], b.StartedAt, b.FinishedAt
            FROM dbo.IngestBatch b
            JOIN dbo.DataSource s ON s.TenantId = b.TenantId AND s.SourceId = b.SourceId
            ORDER BY b.ReceivedAt DESC, b.BatchId
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken));

        var total = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM dbo.IngestBatch;",
            cancellationToken: cancellationToken));

        return (items.ToList(), total);
    }

    /// <summary>Queued work for one tenant; a failed batch waits out its cooldown.</summary>
    public async Task<IReadOnlyList<BatchWork>> ClaimableAsync(int tenantId, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<BatchWorkRow>(new CommandDefinition(
            """
            SELECT TOP (5) b.BatchId, b.TenantId, b.SourceId, s.Publisher, s.ExternalAccountId,
                   b.DateFrom, b.DateTo
            FROM dbo.IngestBatch b
            JOIN dbo.DataSource s ON s.TenantId = b.TenantId AND s.SourceId = b.SourceId
            WHERE b.Status = 'queued'
              AND (b.[Error] IS NULL OR b.ReceivedAt < DATEADD(minute, -10, SYSUTCDATETIME()))
            ORDER BY b.ReceivedAt;
            """,
            cancellationToken: cancellationToken));
        return rows.Select(r => new BatchWork(
            r.BatchId,
            r.TenantId,
            r.SourceId,
            r.Publisher,
            r.ExternalAccountId,
            DateOnly.FromDateTime(r.DateFrom),
            DateOnly.FromDateTime(r.DateTo))).ToList();
    }

    private sealed class BatchWorkRow
    {
        public Guid BatchId { get; init; }
        public int TenantId { get; init; }
        public int SourceId { get; init; }
        public string Publisher { get; init; } = string.Empty;
        public string ExternalAccountId { get; init; } = string.Empty;
        public DateTime DateFrom { get; init; }
        public DateTime DateTo { get; init; }
    }
}

