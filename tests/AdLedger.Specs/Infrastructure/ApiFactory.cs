using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace AdLedger.Specs.Infrastructure;

/// <param name="captureLogs">
/// Only the shared host registers the capturing provider. A second host that
/// registered the same instance would dispose it when the host is torn down,
/// which silently stops the capture for every later scenario.
/// </param>
public sealed class ApiFactory(string connectionString, int loginPerMinute = 1000, bool captureLogs = true)
    : WebApplicationFactory<Program>
{
    public const string SigningKey = "spec-signing-key-0123456789-0123456789-abcdefgh";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // UseSetting is applied to the host configuration before Program reads
        // it. ConfigureAppConfiguration is applied later, which silently left
        // the API pointing at the local development database instead of the
        // test container.
        builder.UseSetting("ConnectionStrings:App", connectionString);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Jwt:Issuer", "adledger");
        builder.UseSetting(
            "RateLimits:LoginPerMinute",
            loginPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));

        if (captureLogs)
        {
            builder.ConfigureLogging(logging => logging.AddProvider(CapturingLoggerProvider.Instance));
        }
    }
}
