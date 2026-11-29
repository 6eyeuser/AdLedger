using System.Data;
using AdLedger.Core.Ingestion;
using AdLedger.Data.Sql;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AdLedger.Data.Ingestion;

public sealed record MergeCounts(
    int Received,
    int Inserted,
    int Changed,
    int Unchanged,
    int Stale,
    int Duplicate,
    int Rejected,
    long DataVersion);

public sealed record BatchWork(
    Guid BatchId,
    int TenantId,
    int SourceId,
    string Publisher,
    string ExternalAccountId,
    DateOnly DateFrom,
    DateOnly DateTo);

/// <summary>
/// One queued batch end to end: fetch from the publisher, stage every row in
/// StageAdFact with SqlBulkCopy, then let usp_MergeAdFacts decide what changed.
/// The pipeline never writes a fact directly, so a replayed batch cannot
/// double-count spend.
/// </summary>
public sealed class IngestionRunner(
    ITenantConnectionFactory tenantConnections,
    ISqlConnectionFactory connections,
    IPublisherFeed feed)
{
    public const int MaxRejectedSamples = 5;

    public async Task<MergeCounts> RunAsync(BatchWork work, CancellationToken cancellationToken = default)
    {
        await using var connection = await tenantConnections.OpenAsync(work.TenantId, cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.IngestBatch SET Status = 'running', StartedAt = SYSUTCDATETIME() WHERE BatchId = @BatchId;",
            new { work.BatchId },
            cancellationToken: cancellationToken));

        try
        {
            var result = await feed.FetchAsync(
                work.Publisher, work.ExternalAccountId, work.DateFrom, work.DateTo, cancellationToken);

            var ads = (await connection.QueryAsync<AdKey>(new CommandDefinition(
                """
                SELECT a.ExternalId, a.AdId, a.Name
                FROM dbo.Ad a
                JOIN dbo.Campaign c ON c.TenantId = a.TenantId AND c.CampaignId = a.CampaignId
                WHERE c.SourceId = @SourceId;
                """,
                new { work.SourceId },
                cancellationToken: cancellationToken)))
                .ToDictionary(row => row.ExternalId, StringComparer.Ordinal);

            var staged = new DataTable();
            staged.Columns.Add("BatchId", typeof(Guid));
            staged.Columns.Add("TenantId", typeof(int));
            staged.Columns.Add("RowNo", typeof(int));
            staged.Columns.Add("AdId", typeof(int));
            staged.Columns.Add("StatDate", typeof(DateTime));
            staged.Columns.Add("Device", typeof(byte));
            staged.Columns.Add("Impressions", typeof(long));
            staged.Columns.Add("Clicks", typeof(long));
            staged.Columns.Add("Spend", typeof(decimal));
            staged.Columns.Add("Conversions", typeof(long));
            staged.Columns.Add("Revenue", typeof(decimal));
            staged.Columns.Add("SourceUpdatedAt", typeof(DateTime));
            staged.Columns.Add("MetricHash", typeof(byte[]));
            staged.Columns.Add("Action", typeof(string));

            var unknown = result.Rejected;
            var rowNo = 0;
            foreach (var row in result.Rows)
            {
                if (!ads.TryGetValue(row.ExternalAdId, out var ad))
                {
                    unknown++;
                    continue;
                }

                rowNo++;
                staged.Rows.Add(
                    work.BatchId,
                    work.TenantId,
                    rowNo,
                    ad.AdId,
                    row.StatDate.ToDateTime(TimeOnly.MinValue),
                    row.Device,
                    row.Impressions,
                    row.Clicks,
                    row.Spend,
                    row.Conversions,
                    row.Revenue,
                    row.SourceUpdatedAt,
                    DBNull.Value,
                    DBNull.Value);
            }

            if (staged.Rows.Count > 0)
            {
                using var bulk = new SqlBulkCopy(connection)
                {
                    DestinationTableName = "dbo.StageAdFact",
                    BatchSize = 2000,
                    BulkCopyTimeout = 120,
                };

                foreach (DataColumn column in staged.Columns)
                {
                    bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
                }

                await bulk.WriteToServerAsync(staged, cancellationToken);
            }

            var counts = await connection.QuerySingleAsync<MergeRow>(new CommandDefinition(
                "dbo.usp_MergeAdFacts",
                new { work.BatchId, work.TenantId, Rejected = unknown },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));

            await using var owner = await connections.OpenAsync(cancellationToken);
            var dataVersion = await owner.QuerySingleAsync<long>(new CommandDefinition(
                "SELECT DataVersion FROM dbo.Tenant WHERE TenantId = @TenantId;",
                new { work.TenantId },
                cancellationToken: cancellationToken));

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.DataSource
                SET LastSyncAt = SYSUTCDATETIME(), LastSyncStatus = 'succeeded'
                WHERE SourceId = @SourceId;
                """,
                new { work.SourceId },
                cancellationToken: cancellationToken));

            return new MergeCounts(
                counts.Received, counts.Inserted, counts.Changed, counts.Unchanged,
                counts.Stale, counts.Duplicate, counts.Rejected, dataVersion);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Keep the batch and requeue it after the cooldown so a transient
            // publisher failure is retried instead of losing the request.
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.IngestBatch
                SET Status = 'queued', [Error] = @Error, FinishedAt = SYSUTCDATETIME()
                WHERE BatchId = @BatchId;
                """,
                new { work.BatchId, Error = Truncate(exception.Message) },
                cancellationToken: CancellationToken.None));

            throw;
        }
    }

    private static string Truncate(string message) =>
        message.Length <= 2000 ? message : message[..2000];

    private sealed record AdKey(string ExternalId, int AdId, string Name);

    private sealed record MergeRow(
        int Received, int Inserted, int Changed, int Unchanged,
        int Stale, int Duplicate, int Rejected);
}
