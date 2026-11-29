using System.Globalization;
using AdLedger.Api.Auth;
using AdLedger.Data.Sql;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Reports;

[ApiController]
[Route("api/v1/anomalies")]
[Authorize]
public sealed class AnomaliesController(ITenantConnectionFactory tenantConnections) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken cancellationToken = default)
    {
        if (!ReportFormatting.TryParseFilters(from, to, null, out var range, out _, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        await using var connection = await tenantConnections.OpenAsync(User.TenantId(), cancellationToken);
        var rows = await connection.QueryAsync<AnomalyItemRow>(new CommandDefinition(
            """
            SELECT a.CampaignId, c.Name AS CampaignName, a.StatDate, a.Spend, a.Median, a.Mad, a.Score
            FROM dbo.Anomaly a
            JOIN dbo.Campaign c ON c.TenantId = a.TenantId AND c.CampaignId = a.CampaignId
            WHERE a.StatDate BETWEEN @From AND @To
            ORDER BY a.StatDate DESC, ABS(a.Score) DESC;
            """,
            new
            {
                From = range.From.ToDateTime(TimeOnly.MinValue),
                To = range.To.ToDateTime(TimeOnly.MinValue),
            },
            cancellationToken: cancellationToken));

        var items = rows.Select(r => new
        {
            campaignId = r.CampaignId,
            campaignName = r.CampaignName,
            statDate = DateOnly.FromDateTime(r.StatDate).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            spend = r.Spend,
            median = r.Median,
            mad = r.Mad,
            score = r.Score,
            direction = r.Score >= 0 ? "above" : "below",
        }).ToArray();

        return Ok(new { items });
    }

    private sealed class AnomalyItemRow
    {
        public int CampaignId { get; init; }
        public string CampaignName { get; init; } = string.Empty;
        public DateTime StatDate { get; init; }
        public decimal Spend { get; init; }
        public decimal Median { get; init; }
        public decimal Mad { get; init; }
        public decimal Score { get; init; }
    }
}