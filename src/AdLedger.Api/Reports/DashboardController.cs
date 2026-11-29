using AdLedger.Api.Auth;
using AdLedger.Data.Reports;
using AdLedger.Data.Repositories;
using AdLedger.Data.Sql;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Reports;

[ApiController]
[Route("api/v1/dashboard")]
[Authorize]
public sealed class DashboardController(
    ReportRepository reports,
    TenantRepository tenants,
    ITenantConnectionFactory tenantConnections,
    ReportCache cache) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] string? publisher,
        CancellationToken cancellationToken)
    {
        if (!ReportFormatting.TryParseFilters(from, to, publisher, out var range, out var pub, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        var tenantId = User.TenantId();
        var tenant = await tenants.FindAsync(tenantId, cancellationToken);
        var dataVersion = tenant?.DataVersion ?? 0;
        var key = $"summary:{range.From:yyyy-MM-dd}:{range.To:yyyy-MM-dd}:{pub ?? "all"}";

        var payload = await cache.GetOrCreateAsync<object>(tenantId, dataVersion, key, async () =>
        {
            var totals = await reports.TotalsAsync(tenantId, range, pub, cancellationToken);
            var previous = await reports.TotalsAsync(tenantId, range.Previous(), pub, cancellationToken);
            var series = await reports.SeriesAsync(tenantId, range, pub, cancellationToken);
            var byPublisher = await reports.ByPublisherAsync(tenantId, range, pub, cancellationToken);
            var freshness = await reports.FreshnessAsync(tenantId, cancellationToken);
            var anomalyCount = await reports.AnomalyCountAsync(tenantId, range, cancellationToken);

            return new
            {
                totals = ReportFormatting.ToTotals(totals),
                previous = ReportFormatting.ToTotals(previous),
                series = series.Select(ReportFormatting.ToSeriesPoint).ToArray(),
                byPublisher = byPublisher.Select(p => new
                {
                    publisher = p.Publisher,
                    impressions = p.Metrics.Impressions,
                    clicks = p.Metrics.Clicks,
                    spend = p.Metrics.Spend,
                    conversions = p.Metrics.Conversions,
                    revenue = p.Metrics.Revenue,
                }).ToArray(),
                freshness = freshness.Select(f => new
                {
                    publisher = f.Publisher,
                    lastSyncAt = f.LastSyncAt,
                    status = f.Status,
                }).ToArray(),
                anomalyCount,
            };
        });

        return Ok(payload);
    }

    [HttpGet("breakdown")]
    public async Task<IActionResult> Breakdown(
        [FromQuery] string? by,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] string? publisher,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(by, "device", StringComparison.Ordinal))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, "Query parameter 'by' must be 'device'.");
        }

        if (!ReportFormatting.TryParseFilters(from, to, publisher, out var range, out var pub, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        var tenantId = User.TenantId();
        var tenant = await tenants.FindAsync(tenantId, cancellationToken);
        var dataVersion = tenant?.DataVersion ?? 0;
        var key = $"breakdown:device:{range.From:yyyy-MM-dd}:{range.To:yyyy-MM-dd}:{pub ?? "all"}";

        var payload = await cache.GetOrCreateAsync<object>(tenantId, dataVersion, key, async () =>
        {
            var rows = await reports.ByDeviceAsync(tenantId, range, pub, cancellationToken);
            var totalSpend = rows.Sum(r => r.Metrics.Spend);
            var items = rows.Select(r => new
            {
                label = ReportFormatting.DeviceLabel(r.Device),
                spend = r.Metrics.Spend,
                share = totalSpend == 0 ? 0m : Math.Round(r.Metrics.Spend / totalSpend, 6),
            }).ToArray();

            return new { items };
        });

        return Ok(payload);
    }

    [HttpGet("histogram")]
    public async Task<IActionResult> Histogram(
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] string? publisher,
        CancellationToken cancellationToken)
    {
        if (!ReportFormatting.TryParseFilters(from, to, publisher, out var range, out var pub, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        var tenantId = User.TenantId();
        var tenant = await tenants.FindAsync(tenantId, cancellationToken);
        var dataVersion = tenant?.DataVersion ?? 0;
        var key = $"histogram:{range.From:yyyy-MM-dd}:{range.To:yyyy-MM-dd}:{pub ?? "all"}";

        var payload = await cache.GetOrCreateAsync<object>(tenantId, dataVersion, key, async () =>
        {
            var values = await reports.CampaignDailySpendAsync(tenantId, range, pub, cancellationToken);
            return ReportFormatting.BuildHistogram(values);
        });

        return Ok(payload);
    }

    [HttpGet("live")]
    public async Task<IActionResult> Live(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var tenantId = User.TenantId();
        var tenant = await tenants.FindAsync(tenantId, cancellationToken);

        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var activeBatches = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM dbo.IngestBatch WHERE Status IN ('queued', 'running');",
            cancellationToken: cancellationToken));

        var lastSyncAt = await connection.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
            "SELECT MAX(LastSyncAt) FROM dbo.DataSource;",
            cancellationToken: cancellationToken));

        return Ok(new
        {
            dataVersion = tenant?.DataVersion ?? 0,
            activeBatches,
            lastSyncAt,
        });
    }
}