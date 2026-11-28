-- AdLedger core schema (spec section 4).
-- Every table except Tenant and AppUser carries TenantId.

CREATE TABLE dbo.Tenant (
    TenantId     int           NOT NULL CONSTRAINT PK_Tenant PRIMARY KEY,
    Name         nvarchar(200) NOT NULL,
    DataVersion  bigint        NOT NULL CONSTRAINT DF_Tenant_DataVersion DEFAULT (0)
);

CREATE TABLE dbo.AppUser (
    UserId       int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_AppUser PRIMARY KEY,
    TenantId     int           NOT NULL,
    Email        nvarchar(256) NOT NULL,
    PasswordHash nvarchar(512) NOT NULL,
    Role         varchar(20)   NOT NULL,
    CONSTRAINT UQ_AppUser_Email UNIQUE (Email),
    CONSTRAINT CK_AppUser_Role CHECK (Role IN ('Admin', 'Analyst', 'Viewer')),
    CONSTRAINT FK_AppUser_Tenant FOREIGN KEY (TenantId) REFERENCES dbo.Tenant (TenantId)
);

CREATE TABLE dbo.DataSource (
    SourceId          int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_DataSource PRIMARY KEY,
    TenantId          int          NOT NULL,
    Publisher         varchar(10)  NOT NULL,
    ExternalAccountId varchar(50)  NOT NULL,
    LastSyncAt        datetime2(3) NULL,
    LastSyncStatus    varchar(20)  NULL,
    CONSTRAINT UQ_DataSource_Tenant UNIQUE (TenantId, SourceId),
    CONSTRAINT UQ_DataSource_Account UNIQUE (TenantId, Publisher, ExternalAccountId),
    CONSTRAINT CK_DataSource_Publisher CHECK (Publisher IN ('google', 'meta')),
    CONSTRAINT FK_DataSource_Tenant FOREIGN KEY (TenantId) REFERENCES dbo.Tenant (TenantId)
);

CREATE TABLE dbo.Campaign (
    CampaignId int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_Campaign PRIMARY KEY,
    TenantId   int           NOT NULL,
    SourceId   int           NOT NULL,
    ExternalId varchar(50)   NOT NULL,
    Name       nvarchar(200) NOT NULL,
    CONSTRAINT UQ_Campaign_External UNIQUE (TenantId, SourceId, ExternalId),
    CONSTRAINT UQ_Campaign_Tenant UNIQUE (TenantId, CampaignId),
    CONSTRAINT FK_Campaign_Source FOREIGN KEY (TenantId, SourceId) REFERENCES dbo.DataSource (TenantId, SourceId)
);

CREATE TABLE dbo.Ad (
    AdId       int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_Ad PRIMARY KEY,
    TenantId   int           NOT NULL,
    CampaignId int           NOT NULL,
    ExternalId varchar(50)   NOT NULL,
    Name       nvarchar(200) NOT NULL,
    CONSTRAINT UQ_Ad_External UNIQUE (TenantId, CampaignId, ExternalId),
    CONSTRAINT UQ_Ad_Tenant UNIQUE (TenantId, AdId),
    CONSTRAINT FK_Ad_Campaign FOREIGN KEY (TenantId, CampaignId) REFERENCES dbo.Campaign (TenantId, CampaignId)
);

CREATE TABLE dbo.IngestBatch (
    BatchId       uniqueidentifier NOT NULL CONSTRAINT PK_IngestBatch PRIMARY KEY,
    TenantId      int              NOT NULL,
    SourceId      int              NOT NULL,
    DateFrom      date             NOT NULL,
    DateTo        date             NOT NULL,
    Status        varchar(10)      NOT NULL,
    Received      int              NOT NULL CONSTRAINT DF_IngestBatch_Received DEFAULT (0),
    Inserted      int              NOT NULL CONSTRAINT DF_IngestBatch_Inserted DEFAULT (0),
    Changed       int              NOT NULL CONSTRAINT DF_IngestBatch_Changed DEFAULT (0),
    Unchanged     int              NOT NULL CONSTRAINT DF_IngestBatch_Unchanged DEFAULT (0),
    Stale         int              NOT NULL CONSTRAINT DF_IngestBatch_Stale DEFAULT (0),
    Duplicate     int              NOT NULL CONSTRAINT DF_IngestBatch_Duplicate DEFAULT (0),
    Rejected      int              NOT NULL CONSTRAINT DF_IngestBatch_Rejected DEFAULT (0),
    [Error]       nvarchar(2000)   NULL,
    CorrelationId varchar(64)      NULL,
    StartedAt     datetime2(3)     NULL,
    FinishedAt    datetime2(3)     NULL,
    ReceivedAt    datetime2(3)     NOT NULL CONSTRAINT DF_IngestBatch_ReceivedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT CK_IngestBatch_Status CHECK (Status IN ('queued', 'running', 'succeeded', 'failed')),
    CONSTRAINT FK_IngestBatch_Source FOREIGN KEY (TenantId, SourceId) REFERENCES dbo.DataSource (TenantId, SourceId)
);

CREATE SEQUENCE dbo.seq_FactMetric AS bigint START WITH 1 INCREMENT BY 1;

-- Immutable metric versions. A correction inserts a new row; the dimension pointer moves.
CREATE TABLE dbo.FactMetric (
    MetricId     bigint        NOT NULL CONSTRAINT DF_FactMetric_MetricId DEFAULT (NEXT VALUE FOR dbo.seq_FactMetric),
    TenantId     int           NOT NULL,
    Impressions  bigint        NOT NULL,
    Clicks       bigint        NOT NULL,
    Spend        decimal(18,4) NOT NULL,
    Conversions  bigint        NOT NULL,
    Revenue      decimal(18,4) NOT NULL,
    CONSTRAINT CK_FactMetric_NonNegative CHECK (
        Impressions >= 0 AND Clicks >= 0 AND Spend >= 0 AND Conversions >= 0 AND Revenue >= 0)
);

CREATE TABLE dbo.FactDimension (
    DimId           bigint        NOT NULL IDENTITY(1, 1) CONSTRAINT PK_FactDimension PRIMARY KEY,
    TenantId        int           NOT NULL,
    StatDate        date          NOT NULL,
    AdId            int           NOT NULL,
    Device          tinyint       NOT NULL,
    MetricHash      binary(32)    NOT NULL,
    MetricId        bigint        NOT NULL,
    SourceUpdatedAt datetime2(3)  NOT NULL,
    CONSTRAINT UQ_FactDimension_Key UNIQUE (TenantId, AdId, StatDate, Device),
    CONSTRAINT CK_FactDimension_Device CHECK (Device IN (1, 2, 3)),
    CONSTRAINT FK_FactDimension_Ad FOREIGN KEY (TenantId, AdId) REFERENCES dbo.Ad (TenantId, AdId)
);

CREATE INDEX IX_FactDimension_Date ON dbo.FactDimension (TenantId, StatDate) INCLUDE (AdId, MetricId);
CREATE INDEX IX_FactDimension_Metric ON dbo.FactDimension (TenantId, MetricId);

CREATE TABLE dbo.StageAdFact (
    BatchId         uniqueidentifier NOT NULL,
    TenantId        int              NOT NULL,
    RowNo           int              NOT NULL,
    AdId            int              NOT NULL,
    StatDate        date             NOT NULL,
    Device          tinyint          NOT NULL,
    Impressions     bigint           NOT NULL,
    Clicks          bigint           NOT NULL,
    Spend           decimal(18,4)    NOT NULL,
    Conversions     bigint           NOT NULL,
    Revenue         decimal(18,4)    NOT NULL,
    SourceUpdatedAt datetime2(3)     NOT NULL,
    MetricHash      binary(32)       NULL,
    Action          char(1)          NULL,
    CONSTRAINT PK_StageAdFact PRIMARY KEY (BatchId, RowNo)
);

CREATE TABLE dbo.CampaignDaily (
    TenantId    int           NOT NULL,
    CampaignId  int           NOT NULL,
    StatDate    date          NOT NULL,
    Impressions bigint        NOT NULL,
    Clicks      bigint        NOT NULL,
    Spend       decimal(18,4) NOT NULL,
    Conversions bigint        NOT NULL,
    Revenue     decimal(18,4) NOT NULL,
    CONSTRAINT PK_CampaignDaily PRIMARY KEY (TenantId, CampaignId, StatDate),
    CONSTRAINT FK_CampaignDaily_Campaign FOREIGN KEY (TenantId, CampaignId) REFERENCES dbo.Campaign (TenantId, CampaignId)
);

CREATE TABLE dbo.Anomaly (
    TenantId   int           NOT NULL,
    CampaignId int           NOT NULL,
    StatDate   date          NOT NULL,
    Spend      decimal(18,4) NOT NULL,
    Median     decimal(18,4) NOT NULL,
    Mad        decimal(18,4) NOT NULL,
    Score      decimal(18,4) NOT NULL,
    DetectedAt datetime2(3)  NOT NULL,
    CONSTRAINT UQ_Anomaly_Key UNIQUE (TenantId, CampaignId, StatDate),
    CONSTRAINT FK_Anomaly_Campaign FOREIGN KEY (TenantId, CampaignId) REFERENCES dbo.Campaign (TenantId, CampaignId)
);

CREATE TABLE dbo.JourneyEvent (
    TenantId   int           NOT NULL,
    EventId    uniqueidentifier NOT NULL,
    VisitorId  varchar(64)   NOT NULL,
    EventType  varchar(12)   NOT NULL,
    Channel    varchar(32)   NOT NULL,
    OccurredAt datetime2(3)  NOT NULL,
    Value      decimal(18,4) NULL,
    CONSTRAINT PK_JourneyEvent PRIMARY KEY (TenantId, EventId),
    CONSTRAINT CK_JourneyEvent_Type CHECK (EventType IN ('touch', 'conversion'))
);

CREATE INDEX IX_JourneyEvent_Visitor ON dbo.JourneyEvent (TenantId, VisitorId, OccurredAt);
