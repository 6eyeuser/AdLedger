using System.Globalization;
using System.Text;
using AdLedger.Api.Reports;
using AdLedger.Data.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Auth;

[ApiController]
[Route("api/v1/campaigns")]
[Authorize]
public sealed class CampaignsController(
    ReportRepository reports,
    ILogger<CampaignsController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] string? publisher,
        [FromQuery] string? search,
        [FromQuery] string? sort,
        [FromQuery] string? dir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!ReportFormatting.TryParseFilters(from, to, publisher, out var range, out var pub, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        var sortKey = string.IsNullOrWhiteSpace(sort) ? "spend" : sort.Trim().ToLowerInvariant();
        if (!ReportFormatting.AllowedSorts.Contains(sortKey))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, $"Invalid sort column '{sort}'.");
        }

        var direction = string.Equals(dir, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var (items, total) = await reports.CampaignsAsync(
            User.TenantId(), range, pub, search, sortKey, direction, safePage, safePageSize, cancellationToken);

        return Ok(new
        {
            items = items.Select(ToCampaignRow).ToArray(),
            page = safePage,
            pageSize = safePageSize,
            total,
        });
    }

    [HttpGet("export.csv")]
    [Authorize(Policy = RolePolicies.CanExport)]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] string? publisher,
        [FromQuery] string? search,
        [FromQuery] string? sort,
        [FromQuery] string? dir,
        CancellationToken cancellationToken = default)
    {
        if (!ReportFormatting.TryParseFilters(from, to, publisher, out var range, out var pub, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        var sortKey = string.IsNullOrWhiteSpace(sort) ? "spend" : sort.Trim().ToLowerInvariant();
        if (!ReportFormatting.AllowedSorts.Contains(sortKey))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, $"Invalid sort column '{sort}'.");
        }

        var direction = string.Equals(dir, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        var rows = await reports.CampaignRowsAsync(
            User.TenantId(), range, pub, search, sortKey, direction, cancellationToken);

        Response.Headers.CacheControl = "no-store";
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = "attachment; filename=\"campaigns.csv\"";

        await using var writer = new StreamWriter(Response.Body, new UTF8Encoding(false), leaveOpen: true);
        await writer.WriteAsync("campaignId,name,publisher,impressions,clicks,ctr,spend,conversions,cpa,revenue,roas\r\n");

        foreach (var row in rows)
        {
            var m = row.Metrics;
            var ctr = m.Impressions == 0 ? string.Empty : Math.Round((decimal)m.Clicks / m.Impressions, 6).ToString(CultureInfo.InvariantCulture);
            var cpa = m.Conversions == 0 ? string.Empty : Math.Round(m.Spend / m.Conversions, 4).ToString(CultureInfo.InvariantCulture);
            var roas = m.Spend == 0 ? string.Empty : Math.Round(m.Revenue / m.Spend, 4).ToString(CultureInfo.InvariantCulture);

            var line = string.Join(",",
                row.CampaignId.ToString(CultureInfo.InvariantCulture),
                ReportFormatting.EscapeCsvCell(row.Name),
                ReportFormatting.EscapeCsvCell(row.Publisher),
                m.Impressions.ToString(CultureInfo.InvariantCulture),
                m.Clicks.ToString(CultureInfo.InvariantCulture),
                ctr,
                m.Spend.ToString(CultureInfo.InvariantCulture),
                m.Conversions.ToString(CultureInfo.InvariantCulture),
                cpa,
                m.Revenue.ToString(CultureInfo.InvariantCulture),
                roas);

            await writer.WriteAsync(line + "\r\n");
        }

        await writer.FlushAsync(cancellationToken);
        return new EmptyResult();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(
        int id,
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken cancellationToken = default)
    {
        if (!ReportFormatting.TryParseFilters(from, to, null, out var range, out _, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        var tenantId = User.TenantId();
        var detail = await reports.CampaignDetailAsync(tenantId, id, range, cancellationToken);
        if (detail is null)
        {
            logger.LogWarning(
                "resource_not_visible tenantId={TenantId} requestedId={RequestedId} resource={Resource}",
                tenantId,
                id,
                "campaign");

            var problem = new ProblemDetails
            {
                Type = "https://httpstatuses.io/404",
                Title = "Campaign not found",
                Status = StatusCodes.Status404NotFound,
                Detail = "The campaign does not exist or belongs to another tenant.",
            };
            problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
            return new ObjectResult(problem)
            {
                StatusCode = StatusCodes.Status404NotFound,
                ContentTypes = { "application/problem+json" },
            };
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(new
        {
            campaign = new
            {
                campaignId = detail.CampaignId,
                name = detail.Name,
                publisher = detail.Publisher,
            },
            totals = ReportFormatting.ToTotals(detail.Totals),
            previous = detail.Previous is null ? null : ReportFormatting.ToTotals(detail.Previous),
            series = detail.Series.Select(ReportFormatting.ToSeriesPoint).ToArray(),
            anomalies = detail.Anomalies.Select(a => new
            {
                date = a.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                score = a.Score,
                direction = a.Score >= 0 ? "above" : "below",
            }).ToArray(),
            ads = detail.Ads.Select(ad =>
            {
                var m = ad.Metrics;
                return new
                {
                    adId = ad.AdId,
                    name = ad.Name,
                    impressions = m.Impressions,
                    clicks = m.Clicks,
                    spend = m.Spend,
                    conversions = m.Conversions,
                    revenue = m.Revenue,
                    ctr = m.Impressions == 0 ? (decimal?)null : Math.Round((decimal)m.Clicks / m.Impressions, 6),
                    cpc = m.Clicks == 0 ? (decimal?)null : Math.Round(m.Spend / m.Clicks, 4),
                    cpa = m.Conversions == 0 ? (decimal?)null : Math.Round(m.Spend / m.Conversions, 4),
                    roas = m.Spend == 0 ? (decimal?)null : Math.Round(m.Revenue / m.Spend, 4),
                };
            }).ToArray(),
        });
    }

    private static object ToCampaignRow(CampaignAgg row)
    {
        var m = row.Metrics;
        return new
        {
            campaignId = row.CampaignId,
            name = row.Name,
            publisher = row.Publisher,
            impressions = m.Impressions,
            clicks = m.Clicks,
            spend = m.Spend,
            conversions = m.Conversions,
            revenue = m.Revenue,
            ctr = m.Impressions == 0 ? (decimal?)null : Math.Round((decimal)m.Clicks / m.Impressions, 6),
            cpc = m.Clicks == 0 ? (decimal?)null : Math.Round(m.Spend / m.Clicks, 4),
            cpa = m.Conversions == 0 ? (decimal?)null : Math.Round(m.Spend / m.Conversions, 4),
            roas = m.Spend == 0 ? (decimal?)null : Math.Round(m.Revenue / m.Spend, 4),
        };
    }
}