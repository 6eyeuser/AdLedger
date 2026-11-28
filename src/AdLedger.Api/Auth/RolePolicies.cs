using AdLedger.Core.Users;
using Microsoft.AspNetCore.Authorization;

namespace AdLedger.Api.Auth;

/// <summary>The three capability policies from the spec, enforced on the server.</summary>
public static class RolePolicies
{
    public const string CanExport = "CanExport";
    public const string CanSync = "CanSync";
    public const string CanAssistant = "CanAssistant";

    public static void AddRolePolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(CanExport, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(UserRoles.Admin, UserRoles.Analyst));

        options.AddPolicy(CanSync, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(UserRoles.Admin));

        options.AddPolicy(CanAssistant, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(UserRoles.Admin, UserRoles.Analyst));
    }
}
