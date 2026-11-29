using AdLedger.Api.Auth;
using AdLedger.Data.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Data;

/// <summary>
/// Ingestion surface: the source list, the admin-only sync request and the
/// batch history. The API only queues work; the worker performs the fetch and
/// the merge, so a slow publisher never holds an HTTP request open.
/// </summary>
[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class DataController(IngestionRepository ingestion, ILogger<DataController> logger) : ControllerBase
{
    [HttpGet("sources")]
    public async Task<IActionResult> Sources(CancellationToken cancellationToken)
    {
        var rows = await ingestion.SourcesAsync(User.TenantId(), cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(new
        {
            items = rows.Select(row => new
            {
                sourceId = row.SourceId,
                publisher = row.Publisher,
                externalAccountId = row.ExternalAccountId,
                lastSyncAt = row.LastSyncAt,
                lastSyncStatus = row.LastSyncStatus ?? "queued",
            }),
        });
    }

    public sealed record SyncRequest(DateOnly From, DateOnly To);

    [HttpPost("sources/{id:int}/sync")]
    [Authorize(Policy = RolePolicies.CanSync)]
    public async Task<IActionResult> Sync(int id, [FromBody] SyncRequest request, CancellationToken cancellationToken)
    {
        var tenantId = User.TenantId();

        if (request.To < request.From)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid date range",
                detail: "`to` must not be earlier than `from`.");
        }

        if (request.To.DayNumber - request.From.DayNumber > 366)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Range too wide",
                detail: "A single sync covers at most 366 days.");
        }

        if (!await ingestion.SourceExistsAsync(tenantId, id, cancellationToken))
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Source not found",
                detail: "The source does not exist or belongs to another tenant.");
        }

        var batchId = await ingestion.EnqueueAsync(
            tenantId, id, request.From, request.To, HttpContext.TraceIdentifier, cancellationToken);

        logger.LogInformation(
            "batch_queued tenantId={TenantId} sourceId={SourceId} batchId={BatchId} from={From} to={To}",
            tenantId, id, batchId, request.From, request.To);

        Response.Headers.CacheControl = "no-store";
        return Accepted(new { batchId });
    }

    [HttpGet("batches")]
    public async Task<IActionResult> Batches(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var (items, total) = await ingestion.BatchesAsync(User.TenantId(), page, pageSize, cancellationToken);
        Response.Headers.CacheControl = "no-store";

        return Ok(new
        {
            items = items.Select(row => new
            {
                batchId = row.BatchId,
                sourceId = row.SourceId,
                publisher = row.Publisher,
                dateFrom = DateOnly.FromDateTime(row.DateFrom),
                dateTo = DateOnly.FromDateTime(row.DateTo),
                status = row.Status,
                received = row.Received,
                inserted = row.Inserted,
                changed = row.Changed,
                unchanged = row.Unchanged,
                stale = row.Stale,
                duplicate = row.Duplicate,
                rejected = row.Rejected,
                error = row.Error,
                startedAt = row.StartedAt,
                finishedAt = row.FinishedAt,
            }),
            page,
            pageSize,
            total,
        });
    }
}
