using AdLedger.Core.Users;
using AdLedger.Data.Repositories;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;

namespace AdLedger.Api.Auth;

public sealed record LoginRequest(string? Email, string? Password);

public sealed record UserResponse(string Email, string Role, string TenantName);

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256).EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MaximumLength(200);
    }
}

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    UserRepository users,
    TenantRepository tenants,
    TokenService tokens,
    LoginThrottle throttle,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var validation = new LoginRequestValidator().Validate(request);
        if (!validation.IsValid)
        {
            return Problem(400, "Invalid sign-in request",
                string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        var email = request.Email!.Trim().ToLowerInvariant();
        if (throttle.IsLocked(email))
        {
            return Problem(401, "Sign-in failed", "Too many failed attempts. Try again in a few minutes.");
        }

        var user = await users.FindByEmailAsync(email, cancellationToken);
        if (user is null || !PasswordHashing.Verify(user.PasswordHash, request.Password!))
        {
            throttle.RegisterFailure(email);
            logger.LogWarning("login_failed email={Email}", email);
            return Problem(401, "Sign-in failed", "Email or password is incorrect.");
        }

        throttle.Clear(email);
        var tenant = await tenants.FindAsync(user.TenantId, cancellationToken);
        if (tenant is null)
        {
            return Problem(401, "Sign-in failed", "Email or password is incorrect.");
        }

        var token = tokens.Create(user, tenant.Name);
        Response.Cookies.Append(TokenService.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = Request.IsHttps,
            Path = "/",
            MaxAge = TokenService.Lifetime,
        });

        logger.LogInformation("login_succeeded tenantId={TenantId} role={Role}", user.TenantId, user.Role.ToContract());
        return Ok(new UserResponse(user.Email, user.Role.ToContract(), tenant.Name));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var tenantId = User.TenantId();
        var tenant = await tenants.FindAsync(tenantId, cancellationToken);
        if (tenant is null)
        {
            return Problem(401, "Not signed in", "The account behind this session no longer exists.");
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(new UserResponse(User.Email(), User.Role(), tenant.Name));
    }

    [HttpPost("logout")]
    [Authorize]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(TokenService.CookieName, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = Request.IsHttps,
            Path = "/",
        });

        return NoContent();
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

/// <summary>Five failed sign-ins lock an email address for fifteen minutes.</summary>
public sealed class LoginThrottle(IMemoryCache cache)
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public bool IsLocked(string email) =>
        cache.TryGetValue(Key(email), out int failures) && failures >= MaxFailures;

    public void RegisterFailure(string email)
    {
        var key = Key(email);
        var failures = cache.TryGetValue(key, out int current) ? current : 0;
        cache.Set(key, failures + 1, Window);
    }

    public void Clear(string email) => cache.Remove(Key(email));

    private static string Key(string email) => $"login-failures:{email}";
}
