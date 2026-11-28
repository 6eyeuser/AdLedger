using AdLedger.Core.Users;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AdLedger.Data.Seed;

/// <summary>
/// Seeds two tenants with the same external campaign and ad ids, so a
/// cross-tenant read can be proven to return nothing. Idempotent: running it
/// twice changes nothing.
/// </summary>
public static class DataSeeder
{
    public const int NorthwindTenantId = 1;
    public const int BluepeakTenantId = 2;

    public sealed record SeedResult(int Tenants, int Users, int Sources, int Campaigns, int Ads);

    private sealed record TenantSeed(int TenantId, string Name, string GoogleAccount, string MetaAccount, string CampaignPrefix);

    private static readonly TenantSeed[] Tenants =
    [
        new(NorthwindTenantId, "Northwind Media", "g-100", "m-100", "Northwind"),
        new(BluepeakTenantId, "Bluepeak Agency", "g-200", "m-200", "Bluepeak"),
    ];

    private static readonly (string Email, UserRole Role, int TenantId)[] Users =
    [
        ("admin@northwind.test", UserRole.Admin, NorthwindTenantId),
        ("analyst@northwind.test", UserRole.Analyst, NorthwindTenantId),
        ("viewer@northwind.test", UserRole.Viewer, NorthwindTenantId),
        ("admin@bluepeak.test", UserRole.Admin, BluepeakTenantId),
    ];

    public static SeedResult Seed(string ownerConnectionString, string seedPassword)
    {
        using var connection = new SqlConnection(ownerConnectionString);
        connection.Open();

        foreach (var tenant in Tenants)
        {
            // The block predicate rejects rows from any other tenant, even for the
            // owner login, so the seeder states which tenant it is writing.
            Execute(connection,
                "EXEC sys.sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 0;",
                new { tenantId = tenant.TenantId });

            Execute(connection,
                """
                IF NOT EXISTS (SELECT 1 FROM dbo.Tenant WHERE TenantId = @TenantId)
                    INSERT INTO dbo.Tenant (TenantId, Name, DataVersion) VALUES (@TenantId, @Name, 0);
                """,
                new { tenant.TenantId, tenant.Name });

            foreach (var (publisher, account) in new[] { ("google", tenant.GoogleAccount), ("meta", tenant.MetaAccount) })
            {
                Execute(connection,
                    """
                    IF NOT EXISTS (SELECT 1 FROM dbo.DataSource WHERE TenantId = @TenantId AND Publisher = @Publisher)
                        INSERT INTO dbo.DataSource (TenantId, Publisher, ExternalAccountId, LastSyncAt, LastSyncStatus)
                        VALUES (@TenantId, @Publisher, @Account, NULL, 'queued');
                    """,
                    new { tenant.TenantId, Publisher = publisher, Account = account });
            }

            for (var c = 1; c <= 6; c++)
            {
                var publisher = c <= 3 ? "google" : "meta";
                var externalId = $"cmp-{c}";
                Execute(connection,
                    """
                    IF NOT EXISTS (SELECT 1 FROM dbo.Campaign WHERE TenantId = @TenantId AND ExternalId = @ExternalId)
                        INSERT INTO dbo.Campaign (TenantId, SourceId, ExternalId, Name)
                        SELECT @TenantId, s.SourceId, @ExternalId, @Name
                        FROM dbo.DataSource s
                        WHERE s.TenantId = @TenantId AND s.Publisher = @Publisher;
                    """,
                    new
                    {
                        tenant.TenantId,
                        ExternalId = externalId,
                        Name = $"{tenant.CampaignPrefix} Campaign {c}",
                        Publisher = publisher,
                    });

                for (var a = 1; a <= 4; a++)
                {
                    Execute(connection,
                        """
                        IF NOT EXISTS (SELECT 1 FROM dbo.Ad WHERE TenantId = @TenantId AND ExternalId = @ExternalId)
                            INSERT INTO dbo.Ad (TenantId, CampaignId, ExternalId, Name)
                            SELECT @TenantId, c.CampaignId, @ExternalId, @Name
                            FROM dbo.Campaign c
                            WHERE c.TenantId = @TenantId AND c.ExternalId = @CampaignExternal;
                        """,
                        new
                        {
                            tenant.TenantId,
                            ExternalId = $"ad-{c}-{a}",
                            Name = $"Ad {c}-{a}",
                            CampaignExternal = externalId,
                        });
                }
            }
        }

        Execute(connection, "EXEC sys.sp_set_session_context @key = N'TenantId', @value = NULL;", new { });

        foreach (var (email, role, tenantId) in Users)
        {
            var existing = connection.ExecuteScalar<string>(
                "SELECT PasswordHash FROM dbo.AppUser WHERE Email = @Email", new { Email = email });

            // Rehashing on every run would invalidate the seeded password, so only
            // insert a missing user and leave an existing hash alone.
            if (existing is null)
            {
                connection.Execute(
                    """
                    INSERT INTO dbo.AppUser (TenantId, Email, PasswordHash, Role)
                    VALUES (@TenantId, @Email, @PasswordHash, @Role);
                    """,
                    new
                    {
                        TenantId = tenantId,
                        Email = email,
                        PasswordHash = PasswordHashing.Hash(seedPassword),
                        Role = role.ToContract(),
                    });
            }
        }

        // Tenant-scoped counts must run with a tenant set, otherwise the filter
        // predicate correctly reports zero rows.
        var sources = 0;
        var campaigns = 0;
        var ads = 0;
        foreach (var tenant in Tenants)
        {
            Execute(connection,
                "EXEC sys.sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 0;",
                new { tenantId = tenant.TenantId });
            sources += Count(connection, "dbo.DataSource");
            campaigns += Count(connection, "dbo.Campaign");
            ads += Count(connection, "dbo.Ad");
        }

        Execute(connection, "EXEC sys.sp_set_session_context @key = N'TenantId', @value = NULL;", new { });

        return new SeedResult(
            Tenants: Count(connection, "dbo.Tenant"),
            Users: Count(connection, "dbo.AppUser"),
            Sources: sources,
            Campaigns: campaigns,
            Ads: ads);
    }

    private static void Execute(SqlConnection connection, string sql, object parameters) =>
        connection.Execute(sql, parameters);

    private static int Count(SqlConnection connection, string table) =>
        connection.ExecuteScalar<int>($"SELECT COUNT(*) FROM {table};");
}
