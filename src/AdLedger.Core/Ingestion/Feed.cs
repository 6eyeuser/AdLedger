namespace AdLedger.Core.Ingestion;

/// <summary>
/// One publisher report row, already normalised to the canonical model: money is
/// a decimal in rupees, device is 1 desktop / 2 mobile / 3 tablet.
/// </summary>
public sealed record FeedRow(
    string ExternalCampaignId,
    string ExternalAdId,
    string ExternalAdName,
    DateOnly StatDate,
    byte Device,
    long Impressions,
    long Clicks,
    decimal Spend,
    long Conversions,
    decimal Revenue,
    DateTime SourceUpdatedAt);

/// <summary>What one fetch returned. Rows that failed validation are counted, not dropped silently.</summary>
public sealed record FeedResult(IReadOnlyList<FeedRow> Rows, int Rejected, int Pages);

/// <summary>
/// The publisher adapters. The worker resolves this through HTTP; the specs
/// substitute a deterministic in-memory version so the merge itself is tested.
/// </summary>
public interface IPublisherFeed
{
    Task<FeedResult> FetchAsync(
        string publisher,
        string externalAccountId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);
}
