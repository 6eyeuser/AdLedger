using System.Globalization;
using AdLedger.Data.Reports;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Reports;

public static class ReportFormatting
{
    public static readonly HashSet<string> AllowedSorts = new(StringComparer.Ordinal)
    {
        "name", "impressions", "clicks", "ctr", "spend", "conversions", "cpa", "roas",
    };

    public static bool TryParseFilters(
        string? fromRaw,
        string? toRaw,
        string? publisherRaw,
        out DateRange range,
        out string? publisher,
        out string? error)
    {
        range = default!;
        publisher = null;
        error = null;

        var defaultToday = DateOnly.TryParse(Environment.GetEnvironmentVariable("DEMO_TODAY"), out var demoToday)
            ? demoToday
            : DateOnly.FromDateTime(DateTime.UtcNow);

        DateOnly to;
        if (string.IsNullOrWhiteSpace(toRaw))
        {
            to = defaultToday;
        }
        else if (!DateOnly.TryParseExact(toRaw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out to))
        {
            error = "Invalid 'to' date. Expected YYYY-MM-DD.";
            return false;
        }

        DateOnly from;
        if (string.IsNullOrWhiteSpace(fromRaw))
        {
            from = to.AddDays(-29);
        }
        else if (!DateOnly.TryParseExact(fromRaw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out from))
        {
            error = "Invalid 'from' date. Expected YYYY-MM-DD.";
            return false;
        }

        if (from > to)
        {
            error = "'from' must be on or before 'to'.";
            return false;
        }

        if (to.DayNumber - from.DayNumber + 1 > 366)
        {
            error = "Date range cannot exceed 366 days.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(publisherRaw))
        {
            var normalized = publisherRaw.Trim().ToLowerInvariant();
            if (normalized is not ("google" or "meta"))
            {
                error = "Publisher must be 'google' or 'meta'.";
                return false;
            }

            publisher = normalized;
        }

        range = new DateRange(from, to);
        return true;
    }

    public static ObjectResult BadRequestProblem(HttpContext httpContext, string detail)
    {
        var problem = new ProblemDetails
        {
            Type = "https://httpstatuses.io/400",
            Title = "Invalid request",
            Status = StatusCodes.Status400BadRequest,
            Detail = detail,
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" },
        };
    }

    public static object ToTotals(Metrics m) => new
    {
        impressions = m.Impressions,
        clicks = m.Clicks,
        spend = m.Spend,
        conversions = m.Conversions,
        revenue = m.Revenue,
        ctr = m.Impressions == 0 ? (decimal?)null : Math.Round((decimal)m.Clicks / m.Impressions, 6),
        cpc = m.Clicks == 0 ? (decimal?)null : Math.Round(m.Spend / m.Clicks, 4),
        cpa = m.Conversions == 0 ? (decimal?)null : Math.Round(m.Spend / m.Conversions, 4),
        roas = m.Spend == 0 ? (decimal?)null : Math.Round(m.Revenue / m.Spend, 4),
    };

    public static object ToSeriesPoint(SeriesPoint p) => new
    {
        date = p.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        impressions = p.Metrics.Impressions,
        clicks = p.Metrics.Clicks,
        spend = p.Metrics.Spend,
        conversions = p.Metrics.Conversions,
        revenue = p.Metrics.Revenue,
    };

    public static string DeviceLabel(byte device) => device switch
    {
        1 => "Desktop",
        2 => "Mobile",
        3 => "Tablet",
        _ => $"Device {device}",
    };

    public static object BuildHistogram(IReadOnlyList<decimal> values)
    {
        if (values.Count == 0)
        {
            return new { bins = Array.Empty<object>(), sampleSize = 0 };
        }

        const int binCount = 10;
        var min = values.Min();
        var max = values.Max();
        var span = max - min;
        var width = span > 0 ? span / binCount : 1m;
        var counts = new int[binCount];

        foreach (var value in values)
        {
            var idx = span > 0
                ? Math.Min(binCount - 1, (int)((value - min) / width))
                : 0;
            counts[idx]++;
        }

        var bins = new object[binCount];
        for (var i = 0; i < binCount; i++)
        {
            var binFrom = Math.Round(min + i * width, 2);
            var binTo = i == binCount - 1 && span > 0
                ? Math.Round(max, 2)
                : Math.Round(min + (i + 1) * width, 2);
            bins[i] = new { from = binFrom, to = binTo, count = counts[i] };
        }

        return new { bins, sampleSize = values.Count };
    }

    public static string EscapeCsvCell(string? raw)
    {
        var value = raw ?? string.Empty;
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@')
        {
            value = "'" + value;
        }

        if (value.Contains(',') || value.Contains('"') || value.Contains('\r') || value.Contains('\n'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}