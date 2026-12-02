using System.Data;
using System.Globalization;
using AdLedger.Data.Sql;

namespace AdLedger.Api.Reports;

public sealed record AssistantTable(IReadOnlyList<string> Columns, List<object?[]> Rows);

/// <summary>
/// Runs one already-validated SELECT on the tenant connection, which has
/// SESSION_CONTEXT(N'TenantId') set, so SQL Server RLS scopes every row.
/// </summary>
public sealed class AssistantSqlExecutor(ITenantConnectionFactory tenantConnections)
{
    private const int MaxRows = 50;

    public async Task<AssistantTable> ExecuteAsync(
        int tenantId, string sql, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(tenantId, cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 10;

        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken);
        if (reader.FieldCount == 0)
        {
            throw new InvalidOperationException("Query returned no columns.");
        }

        var columns = new List<string>(reader.FieldCount);
        for (var i = 0; i < reader.FieldCount; i++)
        {
            columns.Add(reader.GetName(i));
        }

        var rows = new List<object?[]>();
        while (rows.Count < MaxRows && await reader.ReadAsync(cancellationToken))
        {
            var values = new object?[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
            {
                values[i] = reader.IsDBNull(i) ? null : Normalize(reader.GetValue(i));
            }

            rows.Add(values);
        }

        return new AssistantTable(columns, rows);
    }

    private static object? Normalize(object value) => value switch
    {
        DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset stamp => stamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        double number => Math.Round(number, 4),
        float number => Math.Round(number, 4),
        _ => value,
    };
}
