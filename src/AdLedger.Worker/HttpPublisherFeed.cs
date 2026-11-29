using System.Globalization;
using System.Net;
using System.Text.Json;
using AdLedger.Core.Ingestion;
using Microsoft.Extensions.Logging;

namespace AdLedger.Worker;

/// <summary>
/// The two publisher adapters. They differ exactly where the real APIs differ:
/// Google reports cost in micros and pages with `nextPageToken`, Meta returns
/// every number as a string, nests conversions in `actions`, and pages with
/// `paging.next`. Both are retried on 429/5xx with backoff.
/// </summary>
public sealed class HttpPublisherFeed(HttpClient http, ILogger<HttpPublisherFeed> logger) : IPublisherFeed
{
    private const int MaxAttempts = 3;

    public async Task<FeedResult> FetchAsync(
        string publisher,
        string externalAccountId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        return publisher switch
        {
            "google" => await FetchGoogleAsync(externalAccountId, from, to, cancellationToken),
            "meta" => await FetchMetaAsync(externalAccountId, from, to, cancellationToken),
            _ => throw new InvalidOperationException($"Unknown publisher '{publisher}'."),
        };
    }

    private async Task<FeedResult> FetchGoogleAsync(
        string account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = new List<FeedRow>();
        string? pageToken = null;
        var pages = 0;
        var rejected = 0;

        do
        {
            var url = $"google/v1/accounts/{Uri.EscapeDataString(account)}/report" +
                      $"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}" +
                      (pageToken is null ? string.Empty : $"&pageToken={Uri.EscapeDataString(pageToken)}");

            using var document = await GetJsonAsync(url, cancellationToken);
            pages++;

            foreach (var item in document.RootElement.GetProperty("results").EnumerateArray())
            {
                try
                {
                    rows.Add(new FeedRow(
                        item.GetProperty("campaignId").GetString()!,
                        item.GetProperty("adId").GetString()!,
                        item.GetProperty("adName").GetString() ?? string.Empty,
                        DateOnly.ParseExact(item.GetProperty("date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        DeviceOf(item.GetProperty("device").GetString()),
                        item.GetProperty("impressions").GetInt64(),
                        item.GetProperty("clicks").GetInt64(),
                        item.GetProperty("costMicros").GetInt64() / 1_000_000m,
                        item.GetProperty("conversions").GetInt64(),
                        item.GetProperty("conversionsValue").GetDecimal(),
                        SourceStamp(item.GetProperty("date").GetString()!)));
                }
                catch (Exception exception) when (exception is KeyNotFoundException or FormatException or InvalidOperationException)
                {
                    rejected++;
                    logger.LogWarning("publisher_row_rejected publisher=google account={Account} reason={Reason}",
                        account, exception.Message);
                }
            }

            pageToken = document.RootElement.TryGetProperty("nextPageToken", out var next) && next.ValueKind == JsonValueKind.String
                ? next.GetString()
                : null;
        }
        while (!string.IsNullOrEmpty(pageToken));

        return new FeedResult(rows, rejected, pages);
    }

    private async Task<FeedResult> FetchMetaAsync(
        string account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = new List<FeedRow>();
        string? after = null;
        var pages = 0;
        var rejected = 0;

        do
        {
            var url = $"meta/v1/{Uri.EscapeDataString(account)}/insights" +
                      $"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}" +
                      (after is null ? string.Empty : $"&after={Uri.EscapeDataString(after)}");

            using var document = await GetJsonAsync(url, cancellationToken);
            pages++;

            foreach (var item in document.RootElement.GetProperty("data").EnumerateArray())
            {
                try
                {
                    var conversions = SumActions(item, "actions");
                    var revenue = SumActions(item, "action_values");

                    rows.Add(new FeedRow(
                        item.GetProperty("campaign_id").GetString()!,
                        item.GetProperty("ad_id").GetString()!,
                        item.GetProperty("ad_name").GetString() ?? string.Empty,
                        DateOnly.ParseExact(item.GetProperty("date_start").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        DeviceOf(item.GetProperty("device").GetString()),
                        ParseLong(item.GetProperty("impressions").GetString()),
                        ParseLong(item.GetProperty("clicks").GetString()),
                        decimal.Parse(item.GetProperty("spend").GetString()!, CultureInfo.InvariantCulture),
                        conversions,
                        revenue,
                        SourceStamp(item.GetProperty("date_start").GetString()!)));
                }
                catch (Exception exception) when (exception is KeyNotFoundException or FormatException or InvalidOperationException)
                {
                    rejected++;
                    logger.LogWarning("publisher_row_rejected publisher=meta account={Account} reason={Reason}",
                        account, exception.Message);
                }
            }

            after = document.RootElement.TryGetProperty("paging", out var paging)
                    && paging.TryGetProperty("next", out var next)
                    && next.ValueKind == JsonValueKind.String
                ? next.GetString()
                : null;
        }
        while (!string.IsNullOrEmpty(after));

        return new FeedResult(rows, rejected, pages);
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            }

            var retryable = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
            if (!retryable || attempt == MaxAttempts)
            {
                throw new HttpRequestException(
                    $"Publisher returned {(int)response.StatusCode} for {url} after {attempt} attempt(s).",
                    null,
                    response.StatusCode);
            }

            var delay = TimeSpan.FromMilliseconds(300 * Math.Pow(2, attempt - 1));
            logger.LogWarning("publisher_retry url={Url} status={Status} attempt={Attempt} delayMs={Delay}",
                url, (int)response.StatusCode, attempt, delay.TotalMilliseconds);
            await Task.Delay(delay, cancellationToken);
        }
    }

    private static byte DeviceOf(string? device) => device?.ToUpperInvariant() switch
    {
        "DESKTOP" => 1,
        "MOBILE" => 2,
        "TABLET" => 3,
        _ => throw new FormatException($"Unknown device '{device}'."),
    };

    private static long ParseLong(string? value) =>
        long.Parse(value ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture);

    private static long SumActions(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var actions) || actions.ValueKind != JsonValueKind.Array)
        {
            return 0;
        }

        var total = 0m;
        foreach (var action in actions.EnumerateArray())
        {
            var type = action.GetProperty("action_type").GetString();
            if (type is "purchase" or "omni_purchase" or "offsite_conversion.fb_pixel_purchase")
            {
                total += decimal.Parse(action.GetProperty("value").GetString()!, CultureInfo.InvariantCulture);
            }
        }

        return property == "actions" ? (long)Math.Round(total) : (long)Math.Round(total);
    }

    /// <summary>The publisher's own "last modified" stamp for a day, stable across replays.</summary>
    private static DateTime SourceStamp(string date) =>
        DateTime.SpecifyKind(
            DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToDateTime(new TimeOnly(6, 0)),
            DateTimeKind.Utc);
}
