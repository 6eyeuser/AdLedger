using System.Reflection;
using DbUp;
using DbUp.Engine;
using DbUp.Engine.Output;

namespace AdLedger.Data;

/// <summary>Runs the ordered SQL scripts and the demo seed. Used by the migrator and by the tests.</summary>
public static class DatabaseBootstrapper
{
    public static string BuildConnectionString(string host, string database, string user, string password) =>
        new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
        {
            DataSource = host,
            InitialCatalog = database,
            UserID = user,
            Password = password,
            TrustServerCertificate = true,
            Encrypt = false,
            Pooling = false,
        }.ConnectionString;

    /// <summary>Creates the database when missing and applies every embedded script in name order.</summary>
    public static DatabaseUpgradeResult Migrate(string ownerConnectionString, string appPassword, Action<string>? log = null)
    {
        EnsureDatabase.For.SqlDatabase(ownerConnectionString);

        var builder = DeployChanges.To
            .SqlDatabase(ownerConnectionString)
            .WithScriptsEmbeddedInAssembly(
                Assembly.GetExecutingAssembly(),
                name => name.Contains(".Migrations.Scripts.", StringComparison.Ordinal))
            .WithVariable("AppPassword", appPassword.Replace("'", "''", StringComparison.Ordinal));

        if (log is null)
        {
            builder.LogToConsole();
        }
        else
        {
            builder.LogTo(new ActionLog(log));
        }

        return builder.Build().PerformUpgrade();
    }

    private sealed class ActionLog(Action<string> write) : IUpgradeLog
    {
        public void LogTrace(string format, params object[] args) => write(string.Format(format, args));

        public void LogDebug(string format, params object[] args) => write(string.Format(format, args));

        public void LogInformation(string format, params object[] args) => write(string.Format(format, args));

        public void LogWarning(string format, params object[] args) => write($"warning: {string.Format(format, args)}");

        public void LogError(string format, params object[] args) => write($"error: {string.Format(format, args)}");

        public void LogError(Exception exception, string format, params object[] args) =>
            write($"error: {string.Format(format, args)} {exception.Message}");
    }
}
