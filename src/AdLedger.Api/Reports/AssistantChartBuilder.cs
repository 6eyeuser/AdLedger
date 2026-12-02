using System.Globalization;
using System.Text.RegularExpressions;

namespace AdLedger.Api.Reports;

public sealed record AssistantChartSpec(
    string Type,
    string Title,
    string XKey,
    IReadOnlyList<string> YKeys,
    string Format);

/// <summary>
/// Every successful answer must be drawable. A model chart is accepted only when
/// its keys really exist in the result set; otherwise the columns decide.
/// </summary>
public static partial class AssistantChartBuilder
{
    private static readonly string[] ChartTypes =
        ["bar", "horizontal_bar", "line", "area", "donut", "kpi", "table"];

    private static readonly Regex Suffix = new(@"[^A-Za-z0-9]+", RegexOptions.Compiled);

    [GeneratedRegex(@"\b(top|bottom|first|last|limit)\s+\d+", RegexOptions.IgnoreCase)]
    private static partial Regex RankingNoise();

    public static AssistantChartSpec Ensure(
        AssistantChartSpec? candidate, IReadOnlyList<string> columns, IReadOnlyList<object?[]> rows)
    {
        if (candidate is not null)
        {
            var xKey = MatchColumn(candidate.XKey, columns);
            var yKeys = candidate.YKeys
                .Select(key => MatchColumn(key, columns))
                .Where(key => key is not null)
                .Select(key => key!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (xKey is not null && yKeys.Count > 0)
            {
                return new AssistantChartSpec(
                    NormalizeType(candidate.Type, rows.Count, xKey),
                    string.IsNullOrWhiteSpace(candidate.Title) ? DefaultTitle(columns, yKeys) : candidate.Title!,
                    xKey,
                    yKeys,
                    NormalizeFormat(candidate.Format, yKeys));
            }
        }

        return Infer(columns, rows);
    }

    public static AssistantChartSpec Infer(IReadOnlyList<string> columns, IReadOnlyList<object?[]> rows)
    {
        var numeric = columns
            .Select((name, index) => (Name: name, Index: index))
            .Where(column => rows.Count == 0 || rows.All(row => IsNumeric(row[column.Index])))
            .ToList();

        var label = columns
            .Select((name, index) => (Name: name, Index: index))
            .FirstOrDefault(column => numeric.All(candidate => candidate.Index != column.Index));

        if (label.Name is null && numeric.Count == 0)
        {
            return new AssistantChartSpec("table", "Result", columns[0], [], "number");
        }

        var labelName = label.Name ?? columns[0];
        var valueKeys = numeric.Count > 0
            ? numeric.Take(3).Select(column => column.Name).ToList()
            : [columns[^1]];

        var type = IsDateLabel(labelName)
            ? (rows.Count > 1 ? "area" : "kpi")
            : rows.Count <= 1
                ? "kpi"
                : labelName.Length > 18
                    ? "horizontal_bar"
                    : "bar";

        return new AssistantChartSpec(
            type, DefaultTitle(columns, valueKeys), labelName, valueKeys, NormalizeFormat(null, valueKeys));
    }

    public static AssistantChartSpec FromSpec(
        string dimension,
        IReadOnlyList<string> metrics,
        IReadOnlyList<string> columns,
        IReadOnlyList<object?[]> rows)
    {
        var yKeys = metrics
            .Where(metric => columns.Any(column => Same(column, MetricLabel(metric))))
            .Select(MetricLabel)
            .ToList();

        if (yKeys.Count == 0)
        {
            return Infer(columns, rows);
        }

        var type = dimension switch
        {
            "date" => rows.Count > 1 ? "area" : "kpi",
            "device" => "donut",
            _ => rows.Count <= 1 ? "kpi" : "bar",
        };

        var primary = metrics[0];
        return new AssistantChartSpec(
            type,
            $"{TitleCase(primary)} by {TitleCase(dimension)}",
            columns[0],
            yKeys,
            FormatFor(primary));
    }

    public static string Summarize(
        IReadOnlyList<string> columns, IReadOnlyList<object?[]> rows, AssistantChartSpec chart)
    {
        if (rows.Count == 0)
        {
            return "The query returned no rows for that question. Try a wider date range or a different metric.";
        }

        if (chart.YKeys.Count == 0 || rows.Count == 1)
        {
            var single = chart.YKeys.Count > 0 ? Value(rows[0], columns, chart.YKeys[0]) : null;
            return single is null
                ? $"{rows.Count} row returned."
                : $"{chart.Title}: {Format(single, chart.Format)}.";
        }

        var primaryKey = chart.YKeys[0];
        var total = rows.Sum(row => Numeric(Value(row, columns, primaryKey)) ?? 0);
        var top = rows
            .Select(row => (
                Label: Convert.ToString(Value(row, columns, chart.XKey), CultureInfo.InvariantCulture) ?? string.Empty,
                Value: Numeric(Value(row, columns, primaryKey)) ?? 0))
            .OrderByDescending(row => row.Value)
            .First();

        var share = total > 0 ? top.Value / total * 100 : 0;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{top.Label} leads {primaryKey} with {Format(top.Value, chart.Format)} " +
            $"({share:0.#}% of {Format(total, chart.Format)} across {rows.Count} rows).");
    }

    public static string Format(object? value, string format)
    {
        var number = Numeric(value);
        if (number is null)
        {
            return value is null ? "—" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "—";
        }

        return format switch
        {
            "currency" => number.Value.ToString("C0", CultureInfo.InvariantCulture),
            "percent" => number.Value.ToString("0.##'%'", CultureInfo.InvariantCulture),
            "roas" => number.Value.ToString("0.##'x'", CultureInfo.InvariantCulture),
            _ => number.Value.ToString("#,0.##", CultureInfo.InvariantCulture),
        };
    }

    private static object? Value(object?[] row, IReadOnlyList<string> columns, string key)
    {
        for (var i = 0; i < columns.Count && i < row.Length; i++)
        {
            if (Same(columns[i], key))
            {
                return row[i];
            }
        }

        return null;
    }

    private static double? Numeric(object? value) => value switch
    {
        null => null,
        decimal number => (double)number,
        double number => number,
        float number => number,
        int number => number,
        long number => number,
        short number => number,
        byte number => number,
        string text => double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null,
        _ => null,
    };

    private static bool IsNumeric(object? value) => value is null || Numeric(value) is not null;

    private static bool IsDateLabel(string name) =>
        name.Contains("date", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("day", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("month", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("week", StringComparison.OrdinalIgnoreCase);

    private static string? MatchColumn(string? key, IReadOnlyList<string> columns)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var cleaned = key.Trim().Trim('[', ']', '"');
        return columns.FirstOrDefault(column => Same(column, cleaned))
            ?? columns.FirstOrDefault(column => Same(Normalize(column), Normalize(cleaned)));
    }

    private static string Normalize(string value) => Suffix.Replace(value, string.Empty).ToLowerInvariant();

    private static bool Same(string left, string right) =>
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeType(string? type, int rowCount, string xKey)
    {
        var normalized = (type ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized == "kpi" && rowCount > 1)
        {
            return "bar";
        }

        if (ChartTypes.Contains(normalized))
        {
            return normalized;
        }

        return rowCount <= 1 ? "kpi" : IsDateLabel(xKey) ? "area" : "bar";
    }

    private static string NormalizeFormat(string? format, IReadOnlyList<string> yKeys)
    {
        var normalized = (format ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized is "currency" or "percent" or "roas" or "number")
        {
            return normalized;
        }

        return FormatFor(yKeys.FirstOrDefault() ?? string.Empty);
    }

    private static string FormatFor(string metricOrColumn)
    {
        var key = metricOrColumn.ToLowerInvariant();
        if (key.Contains("roas")) return "roas";
        if (key.Contains("ctr") || key.Contains("rate") || key.Contains("share")) return "percent";
        if (key.Contains("spend") || key.Contains("revenue") || key.Contains("cost") ||
            key.Contains("value") || key.Contains("cpa") || key.Contains("cpc"))
        {
            return "currency";
        }

        return "number";
    }

    private static string DefaultTitle(IReadOnlyList<string> columns, IReadOnlyList<string> yKeys) =>
        yKeys.Count == 0
            ? "Result"
            : $"{TitleCase(yKeys[0])} by {TitleCase(columns[0])}";

    private static string MetricLabel(string metric) => metric switch
    {
        "impressions" => "Impressions",
        "clicks" => "Clicks",
        "spend" => "Spend",
        "conversions" => "Conversions",
        "revenue" => "Revenue",
        "ctr" => "CTR",
        "cpc" => "CPC",
        "cpa" => "CPA",
        "roas" => "ROAS",
        _ => TitleCase(metric),
    };

    private static string TitleCase(string value)
    {
        var trimmed = RankingNoise().Replace(value.Replace('_', ' '), string.Empty).Trim();
        return string.IsNullOrEmpty(trimmed)
            ? value
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(trimmed.ToLowerInvariant());
    }
}
