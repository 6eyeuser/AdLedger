using System.Text.RegularExpressions;

namespace AdLedger.Api.Reports;

/// <summary>
/// Groq's answer is untrusted text, so this is the only gate between the model and
/// the tenant-scoped connection: one statement, SELECT/WITH only, no comments and
/// no write, DDL, admin or linked-server surface. The executor also caps rows.
/// </summary>
public static partial class AssistantSqlSafety
{
    private const int MaxLength = 8000;

    private static readonly string[] BlockedWords =
    [
        "insert", "update", "delete", "drop", "alter", "create", "truncate", "merge",
        "exec", "execute", "grant", "revoke", "deny", "into", "waitfor", "shutdown",
        "openrowset", "openquery", "opendatasource", "bulk",
    ];

    private static readonly string[] BlockedPrefixes = ["xp_", "sp_"];

    private static readonly string[] BlockedQualifiers = ["sys.", "information_schema."];

    [GeneratedRegex(@"\boption\s*\(", RegexOptions.IgnoreCase)]
    private static partial Regex OptionPattern();

    public static bool TryValidate(string? raw, out string safeSql, out string? error)
    {
        safeSql = string.Empty;

        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "empty sql";
            return false;
        }

        var sql = raw.Trim();
        while (sql.Length > 0 && (sql.EndsWith(';') || char.IsWhiteSpace(sql[^1])))
        {
            sql = sql[..^1].TrimEnd();
        }

        if (sql.Length == 0 || sql.Length > MaxLength)
        {
            error = "empty or oversized sql";
            return false;
        }

        if (sql.Contains(';'))
        {
            error = "multiple statements";
            return false;
        }

        if (sql.Contains("--") || sql.Contains("/*") || sql.Contains("*/"))
        {
            error = "sql comments";
            return false;
        }

        var head = sql.TrimStart('(', ' ', '\r', '\n', '\t');
        if (!head.StartsWith("select", StringComparison.OrdinalIgnoreCase) &&
            !head.StartsWith("with", StringComparison.OrdinalIgnoreCase))
        {
            error = "not a select";
            return false;
        }

        foreach (var word in BlockedWords)
        {
            if (Regex.IsMatch(sql, $@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase))
            {
                error = $"blocked keyword {word}";
                return false;
            }
        }

        foreach (var prefix in BlockedPrefixes)
        {
            if (Regex.IsMatch(sql, $@"\b{Regex.Escape(prefix)}", RegexOptions.IgnoreCase))
            {
                error = $"blocked procedure prefix {prefix}";
                return false;
            }
        }

        foreach (var qualifier in BlockedQualifiers)
        {
            if (sql.Contains(qualifier, StringComparison.OrdinalIgnoreCase))
            {
                error = $"blocked schema qualifier {qualifier}";
                return false;
            }
        }

        // The RLS predicate makes the optimizer estimate these joins badly and pick
        // a hash join whose grant cannot be met on the small instance.
        if (!OptionPattern().IsMatch(sql))
        {
            sql += "\nOPTION (LOOP JOIN, MAXDOP 1)";
        }

        safeSql = sql;
        error = null;
        return true;
    }
}
