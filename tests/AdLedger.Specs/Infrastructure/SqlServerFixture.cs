using AdLedger.Data;
using AdLedger.Data.Seed;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Xunit;

namespace AdLedger.Specs.Infrastructure;

/// <summary>
/// A real SQL Server container. Correctness and isolation are never tested
/// against an in-memory substitute (spec section 8).
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public const string AppPassword = "AdLedger!TestApp1";
    public const string SeedPassword = "AdLedger!2026";
    private const string DatabaseName = "AdLedger";

    private MsSqlContainer _container = null!;

    public string OwnerConnection { get; private set; } = string.Empty;

    public string AppConnection { get; private set; } = string.Empty;

    public string DataSource { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .Build();

        await _container.StartAsync();

        var baseConnection = new SqlConnectionStringBuilder(_container.GetConnectionString());
        DataSource = baseConnection.DataSource;
        OwnerConnection = DatabaseBootstrapper.BuildConnectionString(DataSource, DatabaseName, "sa", baseConnection.Password);
        AppConnection = DatabaseBootstrapper.BuildConnectionString(DataSource, DatabaseName, "adledger_app", AppPassword);

        var upgrade = DatabaseBootstrapper.Migrate(OwnerConnection, AppPassword);
        if (!upgrade.Successful)
        {
            throw new InvalidOperationException($"Migration failed: {upgrade.Error}");
        }

        DataSeeder.Seed(OwnerConnection, SeedPassword);
    }

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    /// <summary>A fresh owner connection, optionally scoped to one tenant.</summary>
    public async Task<SqlConnection> OpenOwnerAsync(int? tenantId = null)
    {
        var connection = new SqlConnection(OwnerConnection);
        await connection.OpenAsync();
        if (tenantId is not null)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "EXEC sys.sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 0;";
            command.Parameters.Add(new SqlParameter("@tenantId", tenantId.Value));
            await command.ExecuteNonQueryAsync();
        }

        return connection;
    }

    /// <summary>A connection as the application login, which the tenant policy applies to.</summary>
    public async Task<SqlConnection> OpenAppAsync(int tenantId)
    {
        var connection = new SqlConnection(AppConnection);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "EXEC sys.sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 1;";
        command.Parameters.Add(new SqlParameter("@tenantId", tenantId));
        await command.ExecuteNonQueryAsync();
        return connection;
    }
}
