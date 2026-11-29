-- Idempotent merge of one staged batch into the fact tables (spec section 4.3).
--
-- Every row is classified exactly once:
--   I insert      a new (ad, date, device) key
--   C change      a newer metric version for an existing key: a new immutable
--                 FactMetric row is inserted and FactDimension repointed to it
--   U unchanged   identical metrics with a newer source timestamp: metadata only
--   D duplicate   identical metrics and identical source timestamp (a re-ingest),
--                 or a repeated key inside the same batch
--   S stale       an older or same-timestamp row that would overwrite newer data
--   R rejected    negative metrics or an unknown ad
--
-- The tenant's DataVersion only moves when a metric actually changed, which is
-- what invalidates the report cache.

CREATE OR ALTER PROCEDURE dbo.usp_MergeAdFacts
    @BatchId  uniqueidentifier,
    @TenantId int,
    @Rejected int = 0
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @now datetime2(3) = SYSUTCDATETIME();
    DECLARE @affected TABLE (StatDate date PRIMARY KEY);

    BEGIN TRANSACTION;

    -- 1. The exact metric fingerprint of every staged row.
    UPDATE dbo.StageAdFact
    SET MetricHash = HASHBYTES('SHA2_256', CONCAT(
            CONVERT(varchar(30), Impressions), '|',
            CONVERT(varchar(30), Clicks), '|',
            CONVERT(varchar(40), CAST(Spend AS decimal(18,4))), '|',
            CONVERT(varchar(30), Conversions), '|',
            CONVERT(varchar(40), CAST(Revenue AS decimal(18,4)))))
    WHERE BatchId = @BatchId AND TenantId = @TenantId;

    -- 2. Rows that cannot be stored at all.
    UPDATE dbo.StageAdFact
    SET Action = 'R'
    WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action IS NULL
      AND (Impressions < 0 OR Clicks < 0 OR Spend < 0 OR Conversions < 0 OR Revenue < 0
           OR Device NOT IN (1, 2, 3)
           OR NOT EXISTS (SELECT 1 FROM dbo.Ad a WHERE a.TenantId = @TenantId AND a.AdId = dbo.StageAdFact.AdId));

    -- 3. A key repeated inside one batch: only the newest row may win.
    ;WITH ranked AS (
        SELECT RowNo,
               ROW_NUMBER() OVER (PARTITION BY AdId, StatDate, Device ORDER BY SourceUpdatedAt DESC, RowNo DESC) AS rn
        FROM dbo.StageAdFact
        WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action IS NULL
    )
    UPDATE s
    SET Action = 'D'
    FROM dbo.StageAdFact s
    JOIN ranked r ON r.RowNo = s.RowNo
    WHERE s.BatchId = @BatchId AND s.TenantId = @TenantId AND r.rn > 1;

    -- 4. Compare with the version the dimension currently points at.
    UPDATE s
    SET Action = CASE
            WHEN d.DimId IS NULL THEN 'I'
            WHEN d.MetricHash = s.MetricHash AND d.SourceUpdatedAt = s.SourceUpdatedAt THEN 'D'
            WHEN d.MetricHash = s.MetricHash THEN 'U'
            WHEN s.SourceUpdatedAt > d.SourceUpdatedAt THEN 'C'
            ELSE 'S'
        END
    FROM dbo.StageAdFact s
    LEFT JOIN dbo.FactDimension d
        ON d.TenantId = s.TenantId
       AND d.AdId = s.AdId
       AND d.StatDate = s.StatDate
       AND d.Device = s.Device
    WHERE s.BatchId = @BatchId AND s.TenantId = @TenantId AND s.Action IS NULL;

    -- 5. Apply insert and change rows one at a time so each gets its own
    --    MetricId. The row count per batch is bounded by ads * days * devices.
    DECLARE @work TABLE (RowNo int PRIMARY KEY);
    INSERT INTO @work (RowNo)
    SELECT RowNo FROM dbo.StageAdFact
    WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action IN ('I', 'C');

    DECLARE @rowNo int;
    DECLARE @metricId bigint;
    DECLARE @metrics TABLE (MetricId bigint);
    DECLARE apply_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT RowNo FROM @work ORDER BY RowNo;

    OPEN apply_cursor;
    FETCH NEXT FROM apply_cursor INTO @rowNo;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        DELETE FROM @metrics;

        INSERT INTO dbo.FactMetric (TenantId, Impressions, Clicks, Spend, Conversions, Revenue)
        OUTPUT inserted.MetricId INTO @metrics (MetricId)
        SELECT TenantId, Impressions, Clicks, Spend, Conversions, Revenue
        FROM dbo.StageAdFact
        WHERE BatchId = @BatchId AND RowNo = @rowNo;

        SELECT @metricId = MetricId FROM @metrics;

        UPDATE d
        SET d.MetricId = @metricId,
            d.MetricHash = s.MetricHash,
            d.SourceUpdatedAt = s.SourceUpdatedAt
        FROM dbo.FactDimension d
        JOIN dbo.StageAdFact s ON s.BatchId = @BatchId AND s.RowNo = @rowNo
        WHERE d.TenantId = s.TenantId AND d.AdId = s.AdId AND d.StatDate = s.StatDate AND d.Device = s.Device
          AND s.Action = 'C';

        INSERT INTO dbo.FactDimension (TenantId, StatDate, AdId, Device, MetricHash, MetricId, SourceUpdatedAt)
        SELECT s.TenantId, s.StatDate, s.AdId, s.Device, s.MetricHash, @metricId, s.SourceUpdatedAt
        FROM dbo.StageAdFact s
        WHERE s.BatchId = @BatchId AND s.RowNo = @rowNo AND s.Action = 'I';

        INSERT INTO @affected (StatDate)
        SELECT s.StatDate FROM dbo.StageAdFact s
        WHERE s.BatchId = @BatchId AND s.RowNo = @rowNo AND s.Action IN ('I', 'C')
        EXCEPT
        SELECT StatDate FROM @affected;

        FETCH NEXT FROM apply_cursor INTO @rowNo;
    END
    CLOSE apply_cursor;
    DEALLOCATE apply_cursor;

    -- Identical metrics, newer source timestamp: refresh metadata only.
    UPDATE d
    SET d.SourceUpdatedAt = s.SourceUpdatedAt
    FROM dbo.FactDimension d
    JOIN dbo.StageAdFact s
        ON s.TenantId = d.TenantId AND s.AdId = d.AdId AND s.StatDate = d.StatDate AND s.Device = d.Device
    WHERE s.BatchId = @BatchId AND s.TenantId = @TenantId AND s.Action = 'U';

    DECLARE @received int  = (SELECT COUNT(*) FROM dbo.StageAdFact WHERE BatchId = @BatchId AND TenantId = @TenantId);
    DECLARE @inserted int  = (SELECT COUNT(*) FROM dbo.StageAdFact WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action = 'I');
    DECLARE @changed int   = (SELECT COUNT(*) FROM dbo.StageAdFact WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action = 'C');
    DECLARE @unchanged int = (SELECT COUNT(*) FROM dbo.StageAdFact WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action = 'U');
    DECLARE @stale int     = (SELECT COUNT(*) FROM dbo.StageAdFact WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action = 'S');
    DECLARE @duplicate int = (SELECT COUNT(*) FROM dbo.StageAdFact WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action = 'D');
    DECLARE @invalid int   = (SELECT COUNT(*) FROM dbo.StageAdFact WHERE BatchId = @BatchId AND TenantId = @TenantId AND Action = 'R');

    -- 6. A new metric version is what makes cached reports stale.
    IF (@inserted + @changed) > 0
    BEGIN
        UPDATE dbo.Tenant SET DataVersion = DataVersion + 1 WHERE TenantId = @TenantId;
    END

    -- 7. Roll the affected days up for the campaign list and histogram.
    DELETE cd
    FROM dbo.CampaignDaily cd
    JOIN @affected a ON a.StatDate = cd.StatDate
    WHERE cd.TenantId = @TenantId;

    INSERT INTO dbo.CampaignDaily (TenantId, CampaignId, StatDate, Impressions, Clicks, Spend, Conversions, Revenue)
    SELECT d.TenantId, ad.CampaignId, d.StatDate,
           SUM(m.Impressions), SUM(m.Clicks), SUM(m.Spend), SUM(m.Conversions), SUM(m.Revenue)
    FROM dbo.FactDimension d
    JOIN dbo.FactMetric m ON m.MetricId = d.MetricId
    JOIN dbo.Ad ad ON ad.TenantId = d.TenantId AND ad.AdId = d.AdId
    JOIN @affected a ON a.StatDate = d.StatDate
    WHERE d.TenantId = @TenantId
    GROUP BY d.TenantId, ad.CampaignId, d.StatDate;

    -- 8. Record the outcome on the batch itself.
    UPDATE dbo.IngestBatch
    SET Status = 'succeeded',
        Received = @received,
        Inserted = @inserted,
        Changed = @changed,
        Unchanged = @unchanged,
        Stale = @stale,
        Duplicate = @duplicate,
        Rejected = @invalid + @Rejected,
        [Error] = NULL,
        FinishedAt = @now
    WHERE BatchId = @BatchId AND TenantId = @TenantId;

    COMMIT TRANSACTION;

    SELECT @received  AS Received,
           @inserted  AS Inserted,
           @changed   AS Changed,
           @unchanged AS Unchanged,
           @stale     AS Stale,
           @duplicate AS Duplicate,
           @invalid + @Rejected AS Rejected;
END;
GO
