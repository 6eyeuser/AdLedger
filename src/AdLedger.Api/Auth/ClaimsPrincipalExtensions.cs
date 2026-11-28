using System.Security.Claims;

namespace AdLedger.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The tenant comes from the signed token and nowhere else: never from a
    /// query string, body or header.
    /// </summary>
    public static int TenantId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue("tenantId");
        if (!int.TryParse(value, out var tenantId) || tenantId <= 0)
        {
            throw new InvalidOperationException("The signed-in token has no tenant.");
        }

        return tenantId;
    }

    public static string Email(this ClaimsPrincipal principal) =>
        principal.FindFirstValue("email") ?? string.Empty;

    public static string Role(this ClaimsPrincipal principal) =>
        principal.FindFirstValue("role") ?? string.Empty;
}
