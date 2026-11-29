using AdLedger.Data.Ingestion;

var builder = WebApplication.CreateBuilder(args);

// Deterministic publisher-shaped data for local development. The values are a
// pure function of (account, campaign, ad, date, device), so replaying a range
// produces byte-identical rows and the merge's idempotency is observable.
builder.Services.AddSingleton<ScenarioStore>();

var app = builder.Build();

const int PageSize = 500;

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "AdLedger.MockPublisher" }));

app.MapGet("/google/v1/accounts/{account}/report", (
    string account,
    DateOnly from,
    DateOnly to,
    string? pageToken,
    ScenarioStore scenarios) =>
{
    var page = int.TryParse(pageToken, out var parsed) ? parsed : 1;
    var rows = MockData
        .Rows(account, isGoogle: true, from, to, scenarios)
        .Skip((page - 1) * PageSize)
        .Take(PageSize)
        .Select(row => new
        {
            campaignId = row.CampaignId,
            adId = row.AdId,
            adName = row.AdName,
            date = row.Date.ToString("yyyy-MM-dd"),
            device = row.Device switch { 1 => "DESKTOP", 2 => "MOBILE", _ => "TABLET" },
            impressions = row.Impressions,
            clicks = row.Clicks,
            costMicros = (long)(row.Spend * 1_000_000m),
            conversions = row.Conversions,
            conversionsValue = row.Revenue,
        })
        .ToList();

    var total = MockData.Rows(account, isGoogle: true, from, to, scenarios).Count;
    var next = page * PageSize < total ? (page + 1).ToString() : null;
    return Results.Ok(new { results = rows, nextPageToken = next });
});

app.MapGet("/meta/v1/{account}/insights", (
    string account,
    DateOnly from,
    DateOnly to,
    string? after,
    ScenarioStore scenarios) =>
{
    var page = int.TryParse(after, out var parsed) ? parsed : 1;
    var all = MockData.Rows(account, isGoogle: false, from, to, scenarios);
    var rows = all
        .Skip((page - 1) * PageSize)
        .Take(PageSize)
        .Select(row => new
        {
            campaign_id = row.CampaignId,
            ad_id = row.AdId,
            ad_name = row.AdName,
            date_start = row.Date.ToString("yyyy-MM-dd"),
            device = row.Device switch { 1 => "desktop", 2 => "mobile", _ => "tablet" },
            // Meta returns every number as a string; the adapter must not assume otherwise.
            impressions = row.Impressions.ToString(System.Globalization.CultureInfo.InvariantCulture),
            clicks = row.Clicks.ToString(System.Globalization.CultureInfo.InvariantCulture),
            spend = row.Spend.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture),
            actions = new[] { new { action_type = "purchase", value = row.Conversions.ToString(System.Globalization.CultureInfo.InvariantCulture) } },
            action_values = new[] { new { action_type = "purchase", value = row.Revenue.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) } },
        })
        .ToList();

    var next = page * PageSize < all.Count ? (page + 1).ToString() : null;
    return Results.Ok(new { data = rows, paging = new { next } });
});

// Lets a demo force a restatement: the same key arrives with new spend.
app.MapPost("/admin/scenario", (ScenarioRequest request, ScenarioStore scenarios) =>
{
    scenarios.Set(request);
    return Results.Ok(new { request.AccountId, request.Date, request.SpendMultiplier });
});

app.Run();

public sealed record ScenarioRequest(string AccountId, DateOnly Date, decimal SpendMultiplier);

public sealed class ScenarioStore
{
    private readonly object _gate = new();
    private ScenarioRequest? _current;

    public void Set(ScenarioRequest request)
    {
        lock (_gate)
        {
            _current = request;
        }
    }

    public ScenarioRequest? Get(string accountId, DateOnly date)
    {
        lock (_gate)
        {
            return _current is not null
                   && string.Equals(_current.AccountId, accountId, StringComparison.Ordinal)
                   && _current.Date == date
                ? _current
                : null;
        }
    }
}

internal static class MockData
{
    internal sealed record Row(
        string CampaignId, string AdId, string AdName, DateOnly Date, byte Device,
        long Impressions, long Clicks, decimal Spend, long Conversions, decimal Revenue);

    private static readonly DateOnly Anchor = new(2026, 1, 1);

    internal static List<Row> Rows(string account, bool isGoogle, DateOnly from, DateOnly to, ScenarioStore scenarios)
    {
        var rows = new List<Row>();
        var firstCampaign = isGoogle ? 1 : 4;

        for (var c = firstCampaign; c < firstCampaign + 3; c++)
        {
            for (var a = 1; a <= 4; a++)
            {
                var campaignId = $"cmp-{c}";
                var adId = $"ad-{c}-{a}";
                for (var date = from; date <= to; date = date.AddDays(1))
                {
                    for (byte device = 1; device <= 3; device++)
                    {
                        var seed = Hash($"{account}|{campaignId}|{adId}|{date:yyyy-MM-dd}|{device}");
                        var impressions = 400L + seed % 9_600;
                        var clicks = impressions * (10 + seed % 80) / 1000;
                        var spend = Math.Round(impressions * (0.012m + (seed % 400) / 10_000m), 4);
                        var conversions = clicks * (20 + seed % 80) / 1000;
                        var revenue = Math.Round((decimal)conversions * (180 + seed % 720), 4);

                        var scenario = scenarios.Get(account, date);
                        if (scenario is not null)
                        {
                            spend = Math.Round(spend * scenario.SpendMultiplier, 4);
                        }

                        rows.Add(new Row(campaignId, adId, $"Ad {c}-{a}", date, device, impressions, clicks, spend, conversions, revenue));
                    }
                }
            }
        }

        return rows;
    }

    private static int Hash(string key)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var character in key)
            {
                hash ^= character;
                hash *= 16777619;
            }

            return (int)(hash & 0x7FFF_FFFF);
        }
    }
}
