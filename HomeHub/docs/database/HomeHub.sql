IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [Devices] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [DeviceType] tinyint NOT NULL,
        [Hostname] nvarchar(255) NULL,
        [IpAddress] varchar(45) NULL,
        [MacAddress] varchar(17) NULL,
        [Location] nvarchar(100) NULL,
        [IsEnabled] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Devices] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [MetricDefinitions] (
        [Id] int NOT NULL IDENTITY,
        [Key] nvarchar(100) NOT NULL,
        [DisplayName] nvarchar(100) NOT NULL,
        [Category] tinyint NOT NULL,
        [Unit] nvarchar(20) NULL,
        [ValueType] tinyint NOT NULL,
        [Description] nvarchar(500) NULL,
        CONSTRAINT [PK_MetricDefinitions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [Agents] (
        [Id] int NOT NULL IDENTITY,
        [DeviceId] int NOT NULL,
        [AgentIdentifier] uniqueidentifier NOT NULL,
        [ApiKeyHash] char(64) NOT NULL,
        [Version] nvarchar(50) NULL,
        [OperatingSystem] nvarchar(100) NULL,
        [Architecture] nvarchar(50) NULL,
        [LastHeartbeatAtUtc] datetime2 NULL,
        [RegisteredAtUtc] datetime2 NOT NULL,
        [IsEnabled] bit NOT NULL,
        CONSTRAINT [PK_Agents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Agents_Devices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [Devices] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [DeviceChecks] (
        [Id] bigint NOT NULL IDENTITY,
        [DeviceId] int NOT NULL,
        [IsOnline] bit NOT NULL,
        [ResponseTimeMs] int NULL,
        [CheckedAtUtc] datetime2 NOT NULL,
        [ErrorMessage] nvarchar(500) NULL,
        CONSTRAINT [PK_DeviceChecks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DeviceChecks_Devices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [Devices] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [DeviceComponents] (
        [Id] bigint NOT NULL IDENTITY,
        [DeviceId] int NOT NULL,
        [ParentComponentId] bigint NULL,
        [ComponentType] tinyint NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Identifier] nvarchar(255) NULL,
        [Manufacturer] nvarchar(100) NULL,
        [Model] nvarchar(100) NULL,
        CONSTRAINT [PK_DeviceComponents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DeviceComponents_DeviceComponents_ParentComponentId] FOREIGN KEY ([ParentComponentId]) REFERENCES [DeviceComponents] ([Id]),
        CONSTRAINT [FK_DeviceComponents_Devices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [Devices] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [Printers] (
        [Id] int NOT NULL IDENTITY,
        [DeviceId] int NOT NULL,
        [Model] nvarchar(100) NOT NULL,
        [Protocol] nvarchar(50) NOT NULL,
        [FirmwareVersion] nvarchar(50) NULL,
        CONSTRAINT [PK_Printers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Printers_Devices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [Devices] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [Services] (
        [Id] int NOT NULL IDENTITY,
        [DeviceId] int NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [CheckType] tinyint NOT NULL,
        [Target] nvarchar(500) NOT NULL,
        [CheckIntervalSeconds] int NOT NULL,
        [IsEnabled] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Services] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Services_CheckIntervalSeconds] CHECK ([CheckIntervalSeconds] > 0),
        CONSTRAINT [FK_Services_Devices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [Devices] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [PrintJobs] (
        [Id] bigint NOT NULL IDENTITY,
        [PrinterId] int NOT NULL,
        [ExternalJobId] nvarchar(100) NULL,
        [FileName] nvarchar(255) NULL,
        [Status] tinyint NOT NULL,
        [StartedAtUtc] datetime2 NULL,
        [FinishedAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [ErrorMessage] nvarchar(500) NULL,
        CONSTRAINT [PK_PrintJobs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PrintJobs_Printers_PrinterId] FOREIGN KEY ([PrinterId]) REFERENCES [Printers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [ServiceChecks] (
        [Id] bigint NOT NULL IDENTITY,
        [ServiceId] int NOT NULL,
        [IsAvailable] bit NOT NULL,
        [ResponseTimeMs] int NULL,
        [HttpStatusCode] smallint NULL,
        [CheckedAtUtc] datetime2 NOT NULL,
        [ErrorMessage] nvarchar(500) NULL,
        CONSTRAINT [PK_ServiceChecks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ServiceChecks_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE TABLE [DeviceMetricSamples] (
        [Id] bigint NOT NULL IDENTITY,
        [ComponentId] bigint NOT NULL,
        [MetricDefinitionId] int NOT NULL,
        [AgentId] int NULL,
        [PrintJobId] bigint NULL,
        [NumericValue] decimal(20,4) NULL,
        [BooleanValue] bit NULL,
        [TextValue] nvarchar(200) NULL,
        [RecordedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_DeviceMetricSamples] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DeviceMetricSamples_SingleValue] CHECK ((CASE WHEN [NumericValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [BooleanValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [TextValue] IS NULL THEN 0 ELSE 1 END) = 1),
        CONSTRAINT [FK_DeviceMetricSamples_Agents_AgentId] FOREIGN KEY ([AgentId]) REFERENCES [Agents] ([Id]),
        CONSTRAINT [FK_DeviceMetricSamples_DeviceComponents_ComponentId] FOREIGN KEY ([ComponentId]) REFERENCES [DeviceComponents] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_DeviceMetricSamples_MetricDefinitions_MetricDefinitionId] FOREIGN KEY ([MetricDefinitionId]) REFERENCES [MetricDefinitions] ([Id]),
        CONSTRAINT [FK_DeviceMetricSamples_PrintJobs_PrintJobId] FOREIGN KEY ([PrintJobId]) REFERENCES [PrintJobs] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Category', N'Description', N'DisplayName', N'Key', N'Unit', N'ValueType') AND [object_id] = OBJECT_ID(N'[MetricDefinitions]'))
        SET IDENTITY_INSERT [MetricDefinitions] ON;
    EXEC(N'INSERT INTO [MetricDefinitions] ([Id], [Category], [Description], [DisplayName], [Key], [Unit], [ValueType])
    VALUES (1, CAST(1 AS tinyint), NULL, N''CPU Usage'', N''cpu.usage'', N''%'', CAST(1 AS tinyint)),
    (2, CAST(2 AS tinyint), NULL, N''CPU Temperature'', N''cpu.temperature'', N''°C'', CAST(1 AS tinyint)),
    (3, CAST(3 AS tinyint), NULL, N''CPU Clock'', N''cpu.clock'', N''MHz'', CAST(1 AS tinyint)),
    (4, CAST(1 AS tinyint), NULL, N''GPU Usage'', N''gpu.usage'', N''%'', CAST(1 AS tinyint)),
    (5, CAST(2 AS tinyint), NULL, N''GPU Temperature'', N''gpu.temperature'', N''°C'', CAST(1 AS tinyint)),
    (6, CAST(4 AS tinyint), NULL, N''GPU VRAM Usage'', N''gpu.vram.used'', N''B'', CAST(1 AS tinyint)),
    (7, CAST(5 AS tinyint), NULL, N''GPU Fan Speed'', N''gpu.fan.speed'', N''RPM'', CAST(1 AS tinyint)),
    (8, CAST(7 AS tinyint), NULL, N''GPU Power Consumption'', N''gpu.power'', N''W'', CAST(1 AS tinyint)),
    (9, CAST(6 AS tinyint), NULL, N''Disk Read Speed'', N''disk.read.rate'', N''B/s'', CAST(1 AS tinyint)),
    (10, CAST(6 AS tinyint), NULL, N''Disk Write Speed'', N''disk.write.rate'', N''B/s'', CAST(1 AS tinyint)),
    (11, CAST(6 AS tinyint), NULL, N''Network Download'', N''network.receive.rate'', N''B/s'', CAST(1 AS tinyint)),
    (12, CAST(6 AS tinyint), NULL, N''Network Upload'', N''network.transmit.rate'', N''B/s'', CAST(1 AS tinyint)),
    (13, CAST(4 AS tinyint), NULL, N''Memory Usage'', N''memory.used'', N''B'', CAST(1 AS tinyint)),
    (14, CAST(5 AS tinyint), NULL, N''Fan Speed'', N''fan.speed'', N''RPM'', CAST(1 AS tinyint)),
    (15, CAST(4 AS tinyint), NULL, N''Memory Total'', N''memory.total'', N''B'', CAST(1 AS tinyint)),
    (16, CAST(4 AS tinyint), NULL, N''Disk Used'', N''disk.used'', N''B'', CAST(1 AS tinyint)),
    (17, CAST(4 AS tinyint), NULL, N''Disk Total'', N''disk.total'', N''B'', CAST(1 AS tinyint)),
    (18, CAST(4 AS tinyint), NULL, N''GPU VRAM Total'', N''gpu.vram.total'', N''B'', CAST(1 AS tinyint)),
    (19, CAST(10 AS tinyint), NULL, N''System Uptime'', N''system.uptime'', N''s'', CAST(1 AS tinyint))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Category', N'Description', N'DisplayName', N'Key', N'Unit', N'ValueType') AND [object_id] = OBJECT_ID(N'[MetricDefinitions]'))
        SET IDENTITY_INSERT [MetricDefinitions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Agents_AgentIdentifier] ON [Agents] ([AgentIdentifier]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Agents_ApiKeyHash] ON [Agents] ([ApiKeyHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Agents_DeviceId] ON [Agents] ([DeviceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeviceChecks_DeviceId_CheckedAtUtc] ON [DeviceChecks] ([DeviceId], [CheckedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeviceComponents_DeviceId_Identifier] ON [DeviceComponents] ([DeviceId], [Identifier]) WHERE [Identifier] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeviceComponents_DeviceId_ParentComponentId] ON [DeviceComponents] ([DeviceId], [ParentComponentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeviceComponents_ParentComponentId] ON [DeviceComponents] ([ParentComponentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeviceMetricSamples_AgentId_RecordedAtUtc] ON [DeviceMetricSamples] ([AgentId], [RecordedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeviceMetricSamples_ComponentId_MetricDefinitionId_RecordedAtUtc] ON [DeviceMetricSamples] ([ComponentId], [MetricDefinitionId], [RecordedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeviceMetricSamples_MetricDefinitionId] ON [DeviceMetricSamples] ([MetricDefinitionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeviceMetricSamples_PrintJobId] ON [DeviceMetricSamples] ([PrintJobId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Devices_MacAddress] ON [Devices] ([MacAddress]) WHERE [MacAddress] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MetricDefinitions_Key] ON [MetricDefinitions] ([Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Printers_DeviceId] ON [Printers] ([DeviceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PrintJobs_PrinterId_CreatedAtUtc] ON [PrintJobs] ([PrinterId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ServiceChecks_ServiceId_CheckedAtUtc] ON [ServiceChecks] ([ServiceId], [CheckedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Services_DeviceId] ON [Services] ([DeviceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206105055_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206105055_InitialCreate', N'10.0.15');
END;

COMMIT;
GO

