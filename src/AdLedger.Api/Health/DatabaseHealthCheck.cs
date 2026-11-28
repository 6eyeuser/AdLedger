using AdLedger.Data.Sql;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AdLedger.Api.Health;

public sealed class DatabaseHealthCheck(ISqlConnectionFactory connections) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await connections.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1;";
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy("SQL Server answered.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("SQL Server did not answer.", exception);
        }
    }
}
