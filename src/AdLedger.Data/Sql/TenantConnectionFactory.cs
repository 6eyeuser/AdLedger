using Microsoft.Data.SqlClient;

namespace AdLedger.Data.Sql;

/// <summary>
/// Opens every tenant-scoped connection with SESSION_CONTEXT(N'TenantId') set,
/// which is what sec.TenantPolicy reads. A missing tenant fails closed instead
/// of returning every tenant's rows.
/// </summary>
public interface ITenantConnectionFactory
{
    Task<SqlConnection> OpenAsync(int tenantId, CancellationToken cancellationToken = default);
}

public sealed class TenantConnectionFactory : ITenantConnectionFactory
{
    private readonly string _connectionString;

    public TenantConnectionFactory(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("A SQL connection string is required.", nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<SqlConnection> OpenAsync(int tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId <= 0)
        {
            throw new InvalidOperationException("No tenant in the signed-in context; refusing to query tenant data.");
        }

        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                "EXEC sys.sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = @readOnly;";
            command.Parameters.Add(new SqlParameter("@tenantId", System.Data.SqlDbType.Int) { Value = tenantId });
            command.Parameters.Add(new SqlParameter("@readOnly", System.Data.SqlDbType.Bit) { Value = false });
            await command.ExecuteNonQueryAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
