using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AdLedger.Specs.Infrastructure;

public sealed class ApiFactory(string connectionString, int loginPerMinute = 1000) : WebApplicationFactory<Program>
{
    public const string SigningKey = "spec-signing-key-0123456789-0123456789-abcdefgh";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:App"] = connectionString,
                ["Jwt:SigningKey"] = SigningKey,
                ["Jwt:Issuer"] = "adledger",
                ["RateLimits:LoginPerMinute"] = loginPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
        });

        builder.ConfigureLogging(logging => logging.AddProvider(CapturingLoggerProvider.Instance));
    }
}
