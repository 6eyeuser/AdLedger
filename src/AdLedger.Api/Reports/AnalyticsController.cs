using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AdLedger.Api.Auth;
using AdLedger.Data.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdLedger.Api.Reports;

[ApiController]
[Authorize]
public sealed class AnalyticsController(
    IHttpClientFactory httpClientFactory,
    ReportRepository reports,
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
        var totals = await reports.TotalsAsync(tenantId, range, null, cancellationToken);
        var journeyCount = (int)Math.Clamp(totals.Conversions, 0, 250);
        var avgValue = totals.Conversions > 0 ? (double)(totals.Revenue / totals.Conversions) : 1200.0;

        var rng = new Random(tenantId * 10007 + range.From.DayNumber);
        var journeys = new List<object>(journeyCount);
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

            journeys.Add(new { touches, converted = true, value = Math.Round(avgValue, 2) });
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
            logger.LogWarning(ex, "analytics_service_unavailable endpoint=attribution");
            return ServiceUnavailableProblem("Analytics service is temporarily unavailable.");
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

        var defaultToday = Environment.GetEnvironmentVariable("DEMO_TODAY")
            ?? DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        JsonElement parsed;
        try
        {
            var client = CreateAnalyticsClient();
            using var response = await client.PostAsJsonAsync(
                "/internal/assistant/parse",
                new { question = body.Question, today = defaultToday },
                cancellationToken);

            response.EnsureSuccessStatusCode();
            parsed = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "analytics_service_unavailable endpoint=assistant");
            return ServiceUnavailableProblem("Analytics service is temporarily unavailable.");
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

        var tenantId = User.TenantId();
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

        return Ok(new
        {
            status = "ok",
            interpretation = parsed.GetProperty("interpretation").GetString(),
            spec,
            columns,
            rows,
        });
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
        client.Timeout = TimeSpan.FromSeconds(10);
        client.DefaultRequestHeaders.Remove("X-Correlation-ID");
        client.DefaultRequestHeaders.Add("X-Correlation-ID", HttpContext.TraceIdentifier);
        return client;
    }

    private ObjectResult ServiceUnavailableProblem(string detail)
    {
        var problem = new ProblemDetails
        {
            Type = "https://httpstatuses.io/503",
            Title = "Service unavailable",
            Status = StatusCodes.Status503ServiceUnavailable,
            Detail = detail,
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
            ContentTypes = { "application/problem+json" },
        };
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

    public sealed record AssistantQueryRequest(string Question);
}

