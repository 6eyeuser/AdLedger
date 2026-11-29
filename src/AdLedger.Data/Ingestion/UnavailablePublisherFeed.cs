namespace AdLedger.Data.Ingestion;

/// <summary>
/// The API only queues batches, so a feed is not wired there. The worker
/// replaces this with the HTTP publisher adapters.
/// </summary>
public sealed class UnavailablePublisherFeed : AdLedger.Core.Ingestion.IPublisherFeed
{
    public Task<AdLedger.Core.Ingestion.FeedResult> FetchAsync(
        string publisher,
        string externalAccountId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(
            "No publisher feed is configured in this process; run AdLedger.Worker to ingest batches.");
}
