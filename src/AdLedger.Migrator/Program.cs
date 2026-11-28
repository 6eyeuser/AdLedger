using AdLedger.Data;
using AdLedger.Data.Seed;

// Applies the embedded SQL scripts and the demo seed. Run by hand or by the
// compose stack; the API never creates schema.
EnvFile.LoadFrom(AppContext.BaseDirectory);

var host = Environment.GetEnvironmentVariable("SQL_HOST") ?? "localhost,1433";
var database = Environment.GetEnvironmentVariable("SQL_DATABASE") ?? "AdLedger";
var ownerUser = Environment.GetEnvironmentVariable("SQL_OWNER_USER") ?? "sa";
var ownerPassword = Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD");
var appPassword = Environment.GetEnvironmentVariable("SQL_APP_PASSWORD");
var seedPassword = Environment.GetEnvironmentVariable("SEED_PASSWORD") ?? "AdLedger!2026";

if (string.IsNullOrWhiteSpace(ownerPassword) || string.IsNullOrWhiteSpace(appPassword))
{
    Console.Error.WriteLine("MSSQL_SA_PASSWORD and SQL_APP_PASSWORD must be set (see .env.example).");
    return 2;
}

var ownerConnection = DatabaseBootstrapper.BuildConnectionString(host, database, ownerUser, ownerPassword);

Console.WriteLine($"Migrating {database} on {host} as {ownerUser}...");
var upgrade = DatabaseBootstrapper.Migrate(ownerConnection, appPassword, Console.WriteLine);
if (!upgrade.Successful)
{
    Console.Error.WriteLine($"Migration failed: {upgrade.Error}");
    return 1;
}

Console.WriteLine($"Applied {upgrade.Scripts.Count()} script(s).");

var seed = DataSeeder.Seed(ownerConnection, seedPassword);
Console.WriteLine(
    $"Seeded tenants={seed.Tenants} users={seed.Users} sources={seed.Sources} campaigns={seed.Campaigns} ads={seed.Ads}.");
return 0;
