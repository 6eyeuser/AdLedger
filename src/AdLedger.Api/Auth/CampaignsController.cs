using AdLedger.Data.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Auth;

/// <summary>
/// The single read M2 needs: it proves that another tenant's campaign is not
/// visible. The report endpoints arrive with M4.
/// </summary>
[ApiController]
[Route("api/v1/campaigns")]
[Authorize]
public sealed class CampaignsController(CampaignRepository campaigns, ILogger<CampaignsController> logger) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        var tenantId = User.TenantId();
        var campaign = await campaigns.FindAsync(tenantId, id, cancellationToken);
        if (campaign is null)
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
            campaignId = campaign.CampaignId,
            name = campaign.Name,
            publisher = campaign.Publisher,
            externalId = campaign.ExternalId,
        });
    }
}
