using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AdLedger.Api.Reports;

/// <summary>
/// Deterministic plain-English question parser. Mirrors analytics/main.py so the
/// assistant keeps working on EC2, where the Python analytics container is not
/// deployed. The output is the exact JSON contract the frontend already expects.
/// </summary>
public static class AssistantRulesParser
{
    private static readonly (string Metric, string[] Keywords)[] MetricKeywords =
    [
        ("roas", ["roas", "return on ad spend"]),
        ("cpa", ["cpa", "cost per acquisition", "cost per conversion"]),
        ("ctr", ["ctr", "click through", "click-through"]),
        ("cpc", ["cpc", "cost per click"]),
        ("revenue", ["revenue", "sales"]),
        ("spend", ["spend", "cost", "budget"]),
        ("conversions", ["conversions", "orders", "leads"]),
        ("clicks", ["clicks"]),
        ("impressions", ["impressions", "views"]),
    ];

    private static readonly Regex UnsupportedPattern = new(
        @"\b(select|drop|delete|insert|update|alter|union|sql|other tenant|bluepeak|all tenants|password|admin)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LastDaysPattern = new(
        @"last\s+(\d{1,3})\s+days?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LimitPattern = new(
        @"(?:top|bottom|first|last)\s+(\d{1,2})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] RankWords = ["best", "top", "worst", "perform"];
    private static readonly string[] DailyWords = ["daily", "trend", "over time", "by day", "by date"];
    private static readonly string[] AscendingWords = ["worst", "lowest", "bottom", "cheapest"];

    public static string Parse(string question, DateOnly today)
    {
        var lower = question.Trim().ToLowerInvariant();

        if (UnsupportedPattern.IsMatch(lower))
        {
            return Serialize(new Dictionary<string, object?>
            {
                ["status"] = "unsupported",
                ["message"] =
                    "I can only run read-only analytics for your signed-in tenant. SQL, writes, and cross-tenant queries are not allowed.",
            });
        }

        var metrics = MetricKeywords
            .Where(entry => entry.Keywords.Any(keyword => lower.Contains(keyword, StringComparison.Ordinal)))
            .Select(entry => entry.Metric)
            .ToList();

        if (metrics.Count == 0)
        {
            if (RankWords.Any(word => lower.Contains(word, StringComparison.Ordinal)))
            {
                return Serialize(new Dictionary<string, object?>
                {
                    ["status"] = "clarify",
                    ["message"] =
                        "Which metric should I rank by? Try specifying ROAS, revenue, spend, conversions, CPA, or CTR.",
                });
            }

            metrics = ["spend", "revenue", "roas"];
        }

        string dimension;
        if (lower.Contains("device", StringComparison.Ordinal))
        {
            dimension = "device";
        }
        else if (lower.Contains("publisher", StringComparison.Ordinal) ||
                 lower.Contains("channel", StringComparison.Ordinal))
        {
            dimension = "publisher";
        }
        else if (DailyWords.Any(word => lower.Contains(word, StringComparison.Ordinal)))
        {
            dimension = "date";
        }
        else
        {
            dimension = "campaign";
        }

        string? publisher = null;
        if (lower.Contains("google", StringComparison.Ordinal) &&
            !lower.Contains("meta", StringComparison.Ordinal))
        {
            publisher = "google";
        }
        else if (lower.Contains("meta", StringComparison.Ordinal) &&
                 !lower.Contains("google", StringComparison.Ordinal))
        {
            publisher = "meta";
        }

        DateOnly from;
        var daysMatch = LastDaysPattern.Match(lower);
        if (daysMatch.Success)
        {
            var days = Math.Clamp(int.Parse(daysMatch.Groups[1].Value, CultureInfo.InvariantCulture), 1, 366);
            from = today.AddDays(-(days - 1));
        }
        else if (lower.Contains("this month", StringComparison.Ordinal))
        {
            from = new DateOnly(today.Year, today.Month, 1);
        }
        else
        {
            from = today.AddDays(-29);
        }

        var limitMatch = LimitPattern.Match(lower);
        var limit = limitMatch.Success
            ? Math.Clamp(int.Parse(limitMatch.Groups[1].Value, CultureInfo.InvariantCulture), 1, 50)
            : 10;
        var direction = AscendingWords.Any(word => lower.Contains(word, StringComparison.Ordinal)) ? "asc" : "desc";

        var primary = metrics[0];
        var publisherText = publisher is null ? string.Empty : $" on {publisher}";
        var interpretation =
            $"Showing {string.Join(", ", metrics)} by {dimension}{publisherText} " +
            $"from {from:yyyy-MM-dd} to {today:yyyy-MM-dd} " +
            $"(sorted by {primary} {direction}, limit {limit}).";

        return Serialize(new Dictionary<string, object?>
        {
            ["status"] = "ok",
            ["interpretation"] = interpretation,
            ["spec"] = new Dictionary<string, object?>
            {
                ["metrics"] = metrics.Take(5).ToArray(),
                ["dimension"] = dimension,
                ["dateRange"] = new Dictionary<string, object?>
                {
                    ["from"] = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["to"] = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                ["publisher"] = publisher,
                ["sort"] = new Dictionary<string, object?>
                {
                    ["metric"] = primary,
                    ["dir"] = direction,
                },
                ["limit"] = limit,
            },
        });
    }

    private static string Serialize(object payload) =>
        JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
}
