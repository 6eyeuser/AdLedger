using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AdLedger.Api.Auth;
using AdLedger.Data.Reports;
using AdLedger.Data.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Reports;

[ApiController]
[Authorize]
public sealed class AnalyticsController(
    IHttpClientFactory httpClientFactory,
    ReportRepository reports,
    TenantRepository tenants,
    ReportCache cache,
    GroqAssistantClient groq,
    AssistantSqlExecutor sqlExecutor,
    ILogger<AnalyticsController> logger) : ControllerBase
{
    private static readonly HashSet<string> ValidModels = new(StringComparer.Ordinal)
    {
        "first", "last", "linear", "time-decay", "shapley",
    };

    private static readonly string[] Channels = ["google_search", "meta_social", "youtube", "display", "email"];

    [HttpGet("api/v1/attribution")]
    public async Task<IActionResult> Attribution(
        [FromQuery] string? model,
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(model) || !ValidModels.Contains(model))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, "Model must be one of: first, last, linear, time-decay, shapley.");
        }

        if (!ReportFormatting.TryParseFilters(from, to, null, out var range, out _, out var error))
        {
            return ReportFormatting.BadRequestProblem(HttpContext, error!);
        }

        var tenantId = User.TenantId();
        var tenant = await tenants.FindAsync(tenantId, cancellationToken);
        var dataVersion = tenant?.DataVersion ?? 0;
        var totals = await cache.GetOrCreateAsync(
            tenantId,
            dataVersion,
            $"attribution-totals:{range.From:yyyy-MM-dd}:{range.To:yyyy-MM-dd}",
            () => reports.TotalsAsync(tenantId, range, null, cancellationToken));
        var journeyCount = (int)Math.Clamp(totals.Conversions, 0, 250);
        var avgValue = totals.Conversions > 0 ? (double)(totals.Revenue / totals.Conversions) : 1200.0;

        var rng = new Random(tenantId * 10007 + range.From.DayNumber);
        var journeys = new List<AttributionJourney>(journeyCount);
        for (var i = 0; i < journeyCount; i++)
        {
            var touchCount = rng.Next(1, 7);
            var touches = new List<string>(touchCount);
            if (rng.NextDouble() > 0.04) // ~4% unattributed
            {
                for (var t = 0; t < touchCount; t++)
                {
                    touches.Add(Channels[rng.Next(Channels.Length)]);
                }
            }

            journeys.Add(new AttributionJourney(touches, true, Math.Round(avgValue, 2)));
        }

        // The Python analytics container is not part of the EC2 deployment. Compute
        // the same five models in-process instead of returning a 503 to the page.
        var analyticsUrl = Environment.GetEnvironmentVariable("ANALYTICS_URL");
        if (string.IsNullOrWhiteSpace(analyticsUrl) ||
            analyticsUrl.Contains("://analytics:", StringComparison.OrdinalIgnoreCase))
        {
            return Ok(ComputeAttribution(model, journeys));
        }

        try
        {
            var client = CreateAnalyticsClient();
            using var response = await client.PostAsJsonAsync(
                "/internal/attribution",
                new { model, journeys },
                cancellationToken);

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
            return Ok(json);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "analytics_service_unavailable endpoint=attribution; computing locally");
            return Ok(ComputeAttribution(model, journeys));
        }
    }

    [HttpPost("api/v1/assistant/query")]
    [Authorize(Policy = RolePolicies.CanAssistant)]
    public async Task<IActionResult> AssistantQuery(
        [FromBody] AssistantQueryRequest body,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(body.Question) || body.Question.Length > 500)
        {
            return ReportFormatting.BadRequestProblem(HttpContext, "Question must be between 1 and 500 characters.");
        }

        var referenceToday = ResolveReferenceToday();
        var tenantId = User.TenantId();
        var stopwatch = Stopwatch.StartNew();

        if (groq.IsConfigured)
        {
            try
            {
                var draft = await groq.GenerateAsync(body.Question, referenceToday, cancellationToken);
                if (draft is not null)
                {
                    if (!AssistantSqlSafety.TryValidate(draft.Sql, out var safeSql, out var reason))
                    {
                        logger.LogWarning("assistant_groq_sql_rejected reason={Reason}", reason);
                    }
                    else
                    {
                        var table = await sqlExecutor.ExecuteAsync(tenantId, safeSql, cancellationToken);
                        var chart = AssistantChartBuilder.Ensure(draft.Chart, table.Columns, table.Rows);
                        var summary = AssistantChartBuilder.Summarize(table.Columns, table.Rows, chart);
                        return Ok(new AssistantAnswer(
                            "ok",
                            string.IsNullOrWhiteSpace(draft.Explanation) ? summary : draft.Explanation!,
                            summary,
                            null,
                            table.Columns,
                            table.Rows,
                            chart,
                            safeSql,
                            "groq",
                            table.Rows.Count,
                            stopwatch.ElapsedMilliseconds));
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "assistant_groq_failed; falling back to local rules");
            }
        }

        return await LocalAssistantAsync(body.Question, referenceToday, tenantId, stopwatch, cancellationToken);
    }

    /// <summary>
    /// The four-rule parser stays as the guaranteed path: no key, Groq error, a
    /// rejected query or a failed execution all answer here instead of a 500.
    /// </summary>
    private async Task<IActionResult> LocalAssistantAsync(
        string question,
        DateOnly referenceToday,
        int tenantId,
        Stopwatch stopwatch,
        CancellationToken cancellationToken)
    {
        var defaultToday = referenceToday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        JsonElement parsed;
        var analyticsUrl = Environment.GetEnvironmentVariable("ANALYTICS_URL");
        if (string.IsNullOrWhiteSpace(analyticsUrl) ||
            analyticsUrl.Contains("://analytics:", StringComparison.OrdinalIgnoreCase))
        {
            // The Python analytics container is not part of the EC2 deployment, so
            // parse the question in-process instead of failing the page.
            using var local = JsonDocument.Parse(AssistantRulesParser.Parse(question, referenceToday));
            parsed = local.RootElement.Clone();
        }
        else
        {
            try
            {
                var client = CreateAnalyticsClient();
                using var response = await client.PostAsJsonAsync(
                    "/internal/assistant/parse",
                    new { question, today = defaultToday },
                    cancellationToken);

                response.EnsureSuccessStatusCode();
                parsed = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "analytics_service_unavailable endpoint=assistant; parsing locally");
                using var local = JsonDocument.Parse(AssistantRulesParser.Parse(question, referenceToday));
                parsed = local.RootElement.Clone();
            }
        }

        var status = parsed.GetProperty("status").GetString();
        if (status is "clarify" or "unsupported")
        {
            return Ok(parsed);
        }

        var spec = parsed.GetProperty("spec");
        var metrics = spec.GetProperty("metrics").EnumerateArray().Select(m => m.GetString()!).ToList();
        var dimension = spec.GetProperty("dimension").GetString()!;
        var dr = spec.GetProperty("dateRange");
        var range = new DateRange(
            DateOnly.ParseExact(dr.GetProperty("from").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateOnly.ParseExact(dr.GetProperty("to").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture));
        var publisher = spec.TryGetProperty("publisher", out var pubEl) && pubEl.ValueKind == JsonValueKind.String
            ? pubEl.GetString()
            : null;
        var sortMetric = spec.GetProperty("sort").GetProperty("metric").GetString() ?? "spend";
        var sortDir = spec.GetProperty("sort").GetProperty("dir").GetString() ?? "desc";
        var limit = Math.Clamp(spec.GetProperty("limit").GetInt32(), 1, 50);

        var columns = new List<string> { dimension };
        columns.AddRange(metrics);

        var rows = new List<object?[]>();
        if (dimension == "campaign")
        {
            var (items, _) = await reports.CampaignsAsync(tenantId, range, publisher, null, sortMetric, sortDir, 1, limit, cancellationToken);
            foreach (var item in items)
            {
                rows.Add(BuildRow(item.Name, item.Metrics, metrics));
            }
        }
        else if (dimension == "publisher")
        {
            var items = await reports.ByPublisherAsync(tenantId, range, publisher, cancellationToken);
            foreach (var item in items.Take(limit))
            {
                rows.Add(BuildRow(item.Publisher, item.Metrics, metrics));
            }
        }
        else if (dimension == "device")
        {
            var items = await reports.ByDeviceAsync(tenantId, range, publisher, cancellationToken);
            foreach (var item in items.Take(limit))
            {
                rows.Add(BuildRow(ReportFormatting.DeviceLabel(item.Device), item.Metrics, metrics));
            }
        }
        else
        {
            var items = await reports.SeriesAsync(tenantId, range, publisher, cancellationToken);
            foreach (var item in items.Take(limit))
            {
                rows.Add(BuildRow(item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), item.Metrics, metrics));
            }
        }

        var chart = AssistantChartBuilder.FromSpec(dimension, metrics, columns, rows);
        return Ok(new AssistantAnswer(
            "ok",
            parsed.GetProperty("interpretation").GetString() ?? string.Empty,
            AssistantChartBuilder.Summarize(columns, rows, chart),
            spec,
            columns,
            rows,
            chart,
            null,
            "local-fallback",
            rows.Count,
            stopwatch.ElapsedMilliseconds));
    }

    private static DateOnly ResolveReferenceToday()
    {
        var configured = Environment.GetEnvironmentVariable("DEMO_TODAY")
            ?? DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return DateOnly.TryParseExact(configured, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : DateOnly.FromDateTime(DateTime.UtcNow);
    }

    private sealed record AttributionJourney(List<string> Touches, bool Converted, double Value);

    /// <summary>Mirrors analytics/main.py so the page works without the Python service.</summary>
    private static object ComputeAttribution(string model, IReadOnlyList<AttributionJourney> journeys)
    {
        var converted = journeys.Where(j => j.Converted).ToList();
        var attributed = converted.Where(j => j.Touches.Any(Channels.Contains)).ToList();
        var unattributed = converted.Count - attributed.Count;

        var convByChannel = Channels.ToDictionary(c => c, _ => 0.0, StringComparer.Ordinal);
        var valByChannel = Channels.ToDictionary(c => c, _ => 0.0, StringComparer.Ordinal);

        if (model == "shapley")
        {
            (convByChannel, valByChannel) = ShapleyWeights(attributed);
        }
        else
        {
            foreach (var journey in attributed)
            {
                var touches = journey.Touches.Where(Channels.Contains).ToList();
                var n = touches.Count;
                if (n == 0)
                {
                    continue;
                }

                double[] weights;
                switch (model)
                {
                    case "first":
                        weights = Enumerable.Range(0, n).Select(i => i == 0 ? 1.0 : 0.0).ToArray();
                        break;
                    case "last":
                        weights = Enumerable.Range(0, n).Select(i => i == n - 1 ? 1.0 : 0.0).ToArray();
                        break;
                    case "time-decay":
                        var raw = Enumerable.Range(0, n)
                            .Select(i => Math.Pow(2.0, (i - (n - 1)) / 2.0))
                            .ToArray();
                        var totalWeight = raw.Sum();
                        weights = raw.Select(w => w / totalWeight).ToArray();
                        break;
                    default: // linear
                        weights = Enumerable.Repeat(1.0 / n, n).ToArray();
                        break;
                }

                for (var i = 0; i < n; i++)
                {
                    convByChannel[touches[i]] += weights[i];
                    valByChannel[touches[i]] += journey.Value * weights[i];
                }
            }
        }

        var totalConversions = convByChannel.Values.Sum();
        var totalValue = valByChannel.Values.Sum();

        var channels = Channels.Select(channel => new
        {
            channel,
            conversions = Math.Round(convByChannel[channel], 2),
            value = Math.Round(valByChannel[channel], 2),
            share = totalConversions > 0 ? Math.Round(convByChannel[channel] / totalConversions, 6) : 0.0,
        }).ToArray();

        var buckets = new[] { "1", "2", "3", "4", "5", "6+" };
        var bucketCounts = buckets.ToDictionary(b => b, _ => 0, StringComparer.Ordinal);
        foreach (var journey in attributed)
        {
            var key = journey.Touches.Count >= 6
                ? "6+"
                : Math.Max(1, journey.Touches.Count).ToString(CultureInfo.InvariantCulture);
            bucketCounts[key]++;
        }

        return new
        {
            model,
            totalConversions = Math.Round(totalConversions, 2),
            totalValue = Math.Round(totalValue, 2),
            unattributed,
            fallback = totalConversions == 0,
            channels,
            touchHistogram = buckets.Select(label => new { label, count = bucketCounts[label] }).ToArray(),
        };
    }

    /// <summary>Exact Shapley values across the five channels (5! = 120 orderings), as in main.py.</summary>
    private static (Dictionary<string, double> Conv, Dictionary<string, double> Val) ShapleyWeights(
        IReadOnlyList<AttributionJourney> journeys)
    {
        var comparer = HashSet<string>.CreateSetComparer();
        var convCoalitions = new Dictionary<HashSet<string>, double>(comparer);
        var valCoalitions = new Dictionary<HashSet<string>, double>(comparer);

        foreach (var journey in journeys)
        {
            var present = journey.Touches.Where(Channels.Contains).ToHashSet(StringComparer.Ordinal);
            if (present.Count == 0)
            {
                continue;
            }

            convCoalitions[present] = convCoalitions.GetValueOrDefault(present) + 1.0;
            valCoalitions[present] = valCoalitions.GetValueOrDefault(present) + journey.Value;
        }

        static double Worth(Dictionary<HashSet<string>, double> coalitions, HashSet<string> subset) =>
            coalitions.Where(entry => entry.Key.IsSubsetOf(subset)).Sum(entry => entry.Value);

        var convCredit = Channels.ToDictionary(c => c, _ => 0.0, StringComparer.Ordinal);
        var valCredit = Channels.ToDictionary(c => c, _ => 0.0, StringComparer.Ordinal);
        var permutations = Permutations(Channels);
        var permutationCount = (double)permutations.Count;

        foreach (var perm in permutations)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var previousConv = 0.0;
            var previousVal = 0.0;
            foreach (var channel in perm)
            {
                seen.Add(channel);
                var currentConv = Worth(convCoalitions, seen);
                var currentVal = Worth(valCoalitions, seen);
                convCredit[channel] += (currentConv - previousConv) / permutationCount;
                valCredit[channel] += (currentVal - previousVal) / permutationCount;
                previousConv = currentConv;
                previousVal = currentVal;
            }
        }

        return (convCredit, valCredit);
    }

    private static List<string[]> Permutations(IReadOnlyList<string> items)
    {
        var result = new List<string[]>();
        var current = new List<string>(items.Count);
        var used = new HashSet<string>(StringComparer.Ordinal);

        void Walk()
        {
            if (current.Count == items.Count)
            {
                result.Add(current.ToArray());
                return;
            }

            foreach (var item in items)
            {
                if (!used.Add(item))
                {
                    continue;
                }

                current.Add(item);
                Walk();
                current.RemoveAt(current.Count - 1);
                used.Remove(item);
            }
        }

        Walk();
        return result;
    }

    private HttpClient CreateAnalyticsClient()
    {
        var baseUrl = Environment.GetEnvironmentVariable("ANALYTICS_URL");
        if (string.IsNullOrWhiteSpace(baseUrl) || baseUrl.Contains("://analytics:", StringComparison.OrdinalIgnoreCase))
        {
            baseUrl = "http://127.0.0.1:8000";
        }
        var client = httpClientFactory.CreateClient("analytics");
        client.BaseAddress = new Uri(baseUrl.Trim().TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(3);
        client.DefaultRequestHeaders.Remove("X-Correlation-ID");
        client.DefaultRequestHeaders.Add("X-Correlation-ID", HttpContext.TraceIdentifier);
        return client;
    }

    private static object?[] BuildRow(string label, Metrics m, IReadOnlyList<string> metrics)
    {
        var row = new object?[metrics.Count + 1];
        row[0] = label;
        for (var i = 0; i < metrics.Count; i++)
        {
            row[i + 1] = metrics[i] switch
            {
                "impressions" => m.Impressions,
                "clicks" => m.Clicks,
                "spend" => m.Spend,
                "conversions" => m.Conversions,
                "revenue" => m.Revenue,
                "ctr" => m.Impressions == 0 ? null : Math.Round((decimal)m.Clicks / m.Impressions, 6),
                "cpc" => m.Clicks == 0 ? null : Math.Round(m.Spend / m.Clicks, 4),
                "cpa" => m.Conversions == 0 ? null : Math.Round(m.Spend / m.Conversions, 4),
                "roas" => m.Spend == 0 ? null : Math.Round(m.Revenue / m.Spend, 4),
                _ => null,
            };
        }

        return row;
    }

    public sealed record AssistantAnswer(
        string Status,
        string Interpretation,
        string? Summary,
        JsonElement? Spec,
        IReadOnlyList<string> Columns,
        IReadOnlyList<object?[]> Rows,
        AssistantChartSpec Chart,
        string? Sql,
        string Provider,
        int RowCount,
        long LatencyMs);

    public sealed record AssistantQueryRequest(string Question);
}

