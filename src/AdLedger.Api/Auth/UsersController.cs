using System.Net.Mail;
using AdLedger.Core.Users;
using AdLedger.Data.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AdLedger.Api.Auth;

public sealed record UserListResponse(IReadOnlyList<UserListItem> Items);

public sealed record UserListItem(int UserId, string Email, string Role);

public sealed record CreateUserRequest(string? Email, string? Password, string? Role);

/// <summary>Tenant administration: an Admin lists accounts and appoints Analysts or Viewers.</summary>
[ApiController]
[Route("api/v1/users")]
[Authorize(Roles = UserRoles.Admin)]
public sealed class UsersController(
    UserRepository users,
    ILogger<UsersController> logger) : ControllerBase
{
    private const int MinPasswordLength = 8;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var items = await users.ListAsync(User.TenantId(), cancellationToken);
        Response.Headers.CacheControl = "no-store";

        return Ok(new UserListResponse(
            items.Select(user => new UserListItem(user.UserId, user.Email, user.Role.ToContract())).ToArray()));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (email.Length is 0 or > 256 || !MailAddress.TryCreate(email, out _))
        {
            return Problem(400, "Invalid user", "Enter a valid email address.");
        }

        if (request.Password is not { Length: >= MinPasswordLength and <= 200 })
        {
            return Problem(400, "Invalid user", $"Password must be at least {MinPasswordLength} characters.");
        }

        if (!UserRoles.TryParse(request.Role, out var role) || role == UserRole.Admin)
        {
            return Problem(400, "Invalid user", "Role must be Analyst or Viewer.");
        }

        var tenantId = User.TenantId();
        try
        {
            var userId = await users.CreateAsync(
                tenantId,
                email,
                PasswordHashing.Hash(request.Password),
                role,
                cancellationToken);

            logger.LogInformation("user_created tenantId={TenantId} role={Role}", tenantId, role.ToContract());

            return Created(
                $"/api/v1/users/{userId}",
                new UserListItem(userId, email, role.ToContract()));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Problem(409, "User already exists", "An account with that email address already exists.");
        }
    }

    private ObjectResult Problem(int status, string title, string detail)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.io/{status}",
            Title = title,
            Status = status,
            Detail = detail,
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" },
        };
    }
}
