using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Middleware;

/// <summary>
/// A cookie-authenticated API is open to cross-site form posts unless it checks
/// a header a cross-origin page cannot set. The Vue client always sends it.
/// </summary>
public sealed class RequestedWithMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Requested-With";
    public const string ExpectedValue = "adledger";

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsStateChanging(context.Request.Method) && context.Request.Path.StartsWithSegments("/api"))
        {
            var value = context.Request.Headers[HeaderName].FirstOrDefault();
            if (!string.Equals(value, ExpectedValue, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Type = "https://httpstatuses.io/400",
                    Title = "Missing request header",
                    Status = StatusCodes.Status400BadRequest,
                    Detail = $"State-changing requests must send {HeaderName}: {ExpectedValue}.",
                    Extensions = { ["traceId"] = context.TraceIdentifier },
                });
                return;
            }
        }

        await next(context);
    }

    private static bool IsStateChanging(string method) =>
        !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method));
}
