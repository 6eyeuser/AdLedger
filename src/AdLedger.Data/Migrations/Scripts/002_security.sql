-- Tenant isolation: a filter predicate hides other tenants' rows, a block
-- predicate rejects writes that do not belong to the session tenant.
-- With no TenantId in SESSION_CONTEXT the function returns no rows, so the
-- query returns nothing instead of everything (fail closed).

CREATE SCHEMA sec;
GO

CREATE FUNCTION sec.fn_tenant(@TenantId int)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT 1 AS allowed
    WHERE @TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS int);
GO

CREATE SECURITY POLICY sec.TenantPolicy
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.DataSource,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.DataSource,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.Campaign,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.Campaign,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.Ad,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.Ad,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.IngestBatch,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.IngestBatch,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.StageAdFact,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.StageAdFact,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.FactDimension,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.FactDimension,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.FactMetric,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.FactMetric,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.CampaignDaily,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.CampaignDaily,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.Anomaly,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.Anomaly,
    ADD FILTER PREDICATE sec.fn_tenant(TenantId) ON dbo.JourneyEvent,
    ADD BLOCK PREDICATE sec.fn_tenant(TenantId) ON dbo.JourneyEvent
    WITH (STATE = ON);
GO
