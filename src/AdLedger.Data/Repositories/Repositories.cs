using AdLedger.Core.Campaigns;
using AdLedger.Core.Users;
using AdLedger.Data.Sql;
using Dapper;

namespace AdLedger.Data.Repositories;

public sealed record TenantUser(int UserId, string Email, UserRole Role);

public sealed class UserRepository(ISqlConnectionFactory connections, ITenantConnectionFactory tenantConnections)
{
    /// <summary>AppUser is exempt from the tenant policy, so this lookup runs without a tenant.</summary>
    public async Task<AppUser?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT UserId, TenantId, Email, PasswordHash, Role
            FROM dbo.AppUser
            WHERE Email = @Email;
            """;

        await using var connection = await connections.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<UserRow>(
            new CommandDefinition(sql, new { Email = email }, cancellationToken: cancellationToken));

        if (row is null || !UserRoles.TryParse(row.Role, out var role))
        {
            return null;
        }

        return new AppUser(row.UserId, row.TenantId, row.Email, row.PasswordHash, role);
    }

    /// <summary>Admin view of the signed-in tenant's accounts, newest email first.</summary>
    public async Task<IReadOnlyList<TenantUser>> ListAsync(int tenantId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT UserId, Email, Role
            FROM dbo.AppUser
            WHERE TenantId = @TenantId
            ORDER BY Email;
            """;

        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var rows = await connection.QueryAsync<UserListRow>(
            new CommandDefinition(sql, new { TenantId = tenantId }, cancellationToken: cancellationToken));

        return rows
            .Select(row => UserRoles.TryParse(row.Role, out var role)
                ? new TenantUser(row.UserId, row.Email, role)
                : null)
            .OfType<TenantUser>()
            .ToArray();
    }

    /// <summary>Creates an account under the caller's tenant with the shared Identity hasher.</summary>
    public async Task<int> CreateAsync(
        int tenantId,
        string email,
        string passwordHash,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.AppUser (TenantId, Email, PasswordHash, Role)
            OUTPUT INSERTED.UserId
            VALUES (@TenantId, @Email, @PasswordHash, @Role);
            """;

        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new
            {
                TenantId = tenantId,
                Email = email,
                PasswordHash = passwordHash,
                Role = role.ToContract(),
            },
            cancellationToken: cancellationToken));
    }

    private sealed record UserRow(int UserId, int TenantId, string Email, string PasswordHash, string Role);

    private sealed record UserListRow(int UserId, string Email, string Role);
}

public sealed class TenantRepository(ISqlConnectionFactory connections)
{
    /// <summary>Tenant has no TenantId column, so it is not behind the policy.</summary>
    public async Task<Tenant?> FindAsync(int tenantId, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT TenantId, Name, DataVersion FROM dbo.Tenant WHERE TenantId = @TenantId;";

        await using var connection = await connections.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<TenantRow>(
            new CommandDefinition(sql, new { TenantId = tenantId }, cancellationToken: cancellationToken));

        return row is null ? null : new Tenant(row.TenantId, row.Name, row.DataVersion);
    }

    private sealed record TenantRow(int TenantId, string Name, long DataVersion);
}

public sealed class CampaignRepository(ITenantConnectionFactory tenantConnections)
{
    /// <summary>
    /// Reads through a tenant connection, so another tenant's campaign is not
    /// merely rejected: it is invisible to the query.
    /// </summary>
    public async Task<CampaignSummary?> FindAsync(int tenantId, int campaignId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT c.CampaignId, c.Name, s.Publisher, c.ExternalId
            FROM dbo.Campaign c
            JOIN dbo.DataSource s ON s.TenantId = c.TenantId AND s.SourceId = c.SourceId
            WHERE c.CampaignId = @CampaignId;
            """;

        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<CampaignRow>(
            new CommandDefinition(sql, new { CampaignId = campaignId }, cancellationToken: cancellationToken));

        return row is null ? null : new CampaignSummary(row.CampaignId, row.Name, row.Publisher, row.ExternalId);
    }

    private sealed record CampaignRow(int CampaignId, string Name, string Publisher, string ExternalId);
}
