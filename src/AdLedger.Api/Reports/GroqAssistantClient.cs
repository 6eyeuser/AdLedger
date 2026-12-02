using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AdLedger.Api.Reports;

public sealed record GroqSqlDraft(string? Intent, string? Sql, string? Explanation, AssistantChartSpec? Chart);

/// <summary>
/// OpenAI-compatible Groq client. The key arrives from configuration or the
/// GROQ_API_KEY environment variable; it is never logged or returned.
/// </summary>
public sealed class GroqAssistantClient
{
    private const string Endpoint = "https://api.groq.com/openai/v1/chat/completions";
    private const string DefaultModel = "llama-3.3-70b-versatile";
    private const string RateLimitFallbackModel = "llama-3.1-8b-instant";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GroqAssistantClient> _logger;
    private readonly string? _apiKey;
    private readonly string _model;

    public GroqAssistantClient(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<GroqAssistantClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _apiKey = configuration["GROQ_API_KEY"] ?? Environment.GetEnvironmentVariable("GROQ_API_KEY");
        var configuredModel = configuration["GROQ_MODEL"] ?? Environment.GetEnvironmentVariable("GROQ_MODEL");
        _model = string.IsNullOrWhiteSpace(configuredModel) ? DefaultModel : configuredModel.Trim();
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<GroqSqlDraft?> GenerateAsync(
        string question, DateOnly today, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return null;
        }

        var (draft, rateLimited) = await CompleteAsync(_model, question, today, cancellationToken);
        if (draft is not null || !rateLimited || string.Equals(_model, RateLimitFallbackModel, StringComparison.OrdinalIgnoreCase))
        {
            return draft;
        }

        _logger.LogWarning("groq_rate_limited model={Model}; retrying with fallback", _model);
        (draft, _) = await CompleteAsync(RateLimitFallbackModel, question, today, cancellationToken);
        return draft;
    }

    private async Task<(GroqSqlDraft? Draft, bool RateLimited)> CompleteAsync(
        string model, string question, DateOnly today, CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(12);

            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            request.Content = JsonContent.Create(new
            {
                model,
                temperature = 0.1,
                max_tokens = 900,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new { role = "system", content = SystemPrompt(today) },
                    new { role = "user", content = question },
                },
            });

            using var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return (null, true);
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("groq_http_error status={Status}", (int)response.StatusCode);
                return (null, false);
            }

            var payload = await response.Content.ReadFromJsonAsync<GroqCompletion>(JsonOptions, cancellationToken);
            var content = payload?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(content))
            {
                return (null, false);
            }

            var answer = JsonSerializer.Deserialize<GroqAnswerPayload>(StripFences(content), JsonOptions);
            if (answer is null || string.IsNullOrWhiteSpace(answer.Sql))
            {
                return (null, false);
            }

            var chart = answer.Chart is null
                ? null
                : new AssistantChartSpec(
                    answer.Chart.Type ?? "bar",
                    answer.Chart.Title ?? "Result",
                    answer.Chart.XKey ?? string.Empty,
                    answer.Chart.YKeys ?? [],
                    answer.Chart.Format ?? "number");

            return (new GroqSqlDraft(answer.Intent, answer.Sql, answer.Explanation, chart), false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "groq_request_failed model={Model}", model);
            return (null, false);
        }
    }

    private static string SystemPrompt(DateOnly today) =>
        PromptTemplate.Replace("__TODAY__", today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));

    private static string StripFences(string content)
    {
        var trimmed = content.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var firstLine = trimmed.IndexOf('\n');
        var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        if (firstLine < 0 || lastFence <= firstLine)
        {
            return trimmed;
        }

        return trimmed[(firstLine + 1)..lastFence].Trim();
    }

    private const string PromptTemplate = """
        You translate ad-analytics questions into ONE read-only Microsoft SQL Server query.

        Schema (every table already carries TenantId and is protected by row-level security;
        never add a TenantId filter yourself):
        - dbo.FactDimension d: d.StatDate (date), d.AdId, d.Device (tinyint 1 Desktop, 2 Mobile, 3 Tablet), d.MetricId
        - dbo.FactMetric m: m.MetricId, m.Impressions (bigint), m.Clicks (bigint), m.Spend (decimal), m.Conversions (bigint), m.Revenue (decimal)
        - dbo.Ad a: a.AdId, a.CampaignId, a.Name
        - dbo.Campaign c: c.CampaignId, c.Name
        - dbo.DataSource s: s.SourceId, s.Publisher ('google' or 'meta')

        Join exactly like this:
        FROM dbo.FactDimension d
        JOIN dbo.FactMetric m ON m.MetricId = d.MetricId
        JOIN dbo.Ad a ON a.TenantId = d.TenantId AND a.AdId = d.AdId
        JOIN dbo.Campaign c ON c.TenantId = a.TenantId AND c.CampaignId = a.CampaignId
        JOIN dbo.DataSource s ON s.TenantId = c.TenantId AND s.SourceId = c.SourceId

        Rules:
        - Today is __TODAY__. The default window is the last 30 days:
          d.StatDate >= DATEADD(day, -29, '__TODAY__') AND d.StatDate <= '__TODAY__'.
        - Start with SELECT and use TOP 50. One statement only: no semicolons, no comments,
          no INSERT, UPDATE, DELETE, DDL, EXEC, or anything that is not a read.
        - Always end with OPTION (LOOP JOIN, MAXDOP 1).
        - Use readable aliases: Publisher, Campaign, Ad, Date, Device, Spend, Revenue, ROAS,
          CTR, Clicks, Conversions, Impressions.
        - ROAS = CAST(SUM(m.Revenue) AS float) / NULLIF(SUM(m.Spend), 0);
          CTR = 100.0 * SUM(m.Clicks) / NULLIF(SUM(m.Impressions), 0).
        - For a daily trend GROUP BY d.StatDate, alias it Date, and order ascending.
        - Return one label column followed by at most three numeric columns.

        Respond with ONE JSON object only, no markdown:
        {"intent":"short_snake_case","sql":"SELECT TOP 50 ... OPTION (LOOP JOIN, MAXDOP 1)","explanation":"one or two sentences framing what this query answers, never invented numbers","chart":{"type":"bar|horizontal_bar|line|area|donut|kpi|table","title":"descriptive chart title","xKey":"exact alias of the label or date column","yKeys":["exact alias of one numeric column"],"format":"currency|percent|roas|number"}}
        """;

    private sealed record GroqCompletion(List<GroqChoice>? Choices);

    private sealed record GroqChoice(GroqMessage? Message);

    private sealed record GroqMessage(string? Content);

    private sealed record GroqAnswerPayload(
        string? Intent, string? Sql, string? Explanation, GroqChartPayload? Chart);

    private sealed record GroqChartPayload(
        string? Type, string? Title, string? XKey, List<string>? YKeys, string? Format);
}
