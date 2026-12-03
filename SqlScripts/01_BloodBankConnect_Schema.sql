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
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [BloodGroups] (
        [BloodGroupId] int NOT NULL IDENTITY,
        [GroupCode] nvarchar(5) NOT NULL,
        [Description] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_BloodGroups] PRIMARY KEY ([BloodGroupId])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [DonationCamps] (
        [CampId] int NOT NULL IDENTITY,
        [Title] nvarchar(150) NOT NULL,
        [City] nvarchar(80) NOT NULL,
        [Venue] nvarchar(200) NOT NULL,
        [CampDate] datetime2 NOT NULL,
        [TargetUnits] int NOT NULL,
        [Status] int NOT NULL,
        CONSTRAINT [PK_DonationCamps] PRIMARY KEY ([CampId])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [UserAccounts] (
        [UserAccountId] int NOT NULL IDENTITY,
        [Email] nvarchar(150) NOT NULL,
        [PasswordHash] nvarchar(256) NOT NULL,
        [FullName] nvarchar(120) NOT NULL,
        [Role] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_UserAccounts] PRIMARY KEY ([UserAccountId])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [Donors] (
        [DonorId] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Email] nvarchar(150) NOT NULL,
        [Phone] nvarchar(20) NOT NULL,
        [DateOfBirth] datetime2 NOT NULL,
        [LastDonationDate] datetime2 NULL,
        [City] nvarchar(80) NOT NULL,
        [IsEligible] bit NOT NULL,
        [BloodGroupId] int NOT NULL,
        [UserAccountId] int NULL,
        CONSTRAINT [PK_Donors] PRIMARY KEY ([DonorId]),
        CONSTRAINT [FK_Donors_BloodGroups_BloodGroupId] FOREIGN KEY ([BloodGroupId]) REFERENCES [BloodGroups] ([BloodGroupId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Donors_UserAccounts_UserAccountId] FOREIGN KEY ([UserAccountId]) REFERENCES [UserAccounts] ([UserAccountId]) ON DELETE SET NULL
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [Hospitals] (
        [HospitalId] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [LicenseNumber] nvarchar(50) NOT NULL,
        [City] nvarchar(80) NOT NULL,
        [Address] nvarchar(250) NOT NULL,
        [ContactPhone] nvarchar(20) NOT NULL,
        [UserAccountId] int NULL,
        CONSTRAINT [PK_Hospitals] PRIMARY KEY ([HospitalId]),
        CONSTRAINT [FK_Hospitals_UserAccounts_UserAccountId] FOREIGN KEY ([UserAccountId]) REFERENCES [UserAccounts] ([UserAccountId]) ON DELETE SET NULL
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [CampRegistrations] (
        [CampRegistrationId] int NOT NULL IDENTITY,
        [DonorId] int NOT NULL,
        [CampId] int NOT NULL,
        [RegisteredAt] datetime2 NOT NULL,
        [AttendanceStatus] int NOT NULL,
        CONSTRAINT [PK_CampRegistrations] PRIMARY KEY ([CampRegistrationId]),
        CONSTRAINT [FK_CampRegistrations_DonationCamps_CampId] FOREIGN KEY ([CampId]) REFERENCES [DonationCamps] ([CampId]) ON DELETE CASCADE,
        CONSTRAINT [FK_CampRegistrations_Donors_DonorId] FOREIGN KEY ([DonorId]) REFERENCES [Donors] ([DonorId]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [Requests] (
        [RequestId] int NOT NULL IDENTITY,
        [HospitalId] int NOT NULL,
        [BloodGroupId] int NOT NULL,
        [UnitsRequired] int NOT NULL,
        [UnitsFulfilled] int NOT NULL,
        [UrgencyLevel] int NOT NULL,
        [Status] int NOT NULL,
        [RequiredByDate] datetime2 NOT NULL,
        [Notes] nvarchar(300) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Requests] PRIMARY KEY ([RequestId]),
        CONSTRAINT [FK_Requests_BloodGroups_BloodGroupId] FOREIGN KEY ([BloodGroupId]) REFERENCES [BloodGroups] ([BloodGroupId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Requests_Hospitals_HospitalId] FOREIGN KEY ([HospitalId]) REFERENCES [Hospitals] ([HospitalId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE TABLE [BloodUnits] (
        [BloodUnitId] int NOT NULL IDENTITY,
        [UnitCode] nvarchar(30) NOT NULL,
        [BloodGroupId] int NOT NULL,
        [DonorId] int NOT NULL,
        [DonationCampId] int NULL,
        [AllocatedRequestId] int NULL,
        [VolumeMl] int NOT NULL,
        [CollectionDate] datetime2 NOT NULL,
        [ExpiryDate] datetime2 NOT NULL,
        [Status] int NOT NULL,
        CONSTRAINT [PK_BloodUnits] PRIMARY KEY ([BloodUnitId]),
        CONSTRAINT [FK_BloodUnits_BloodGroups_BloodGroupId] FOREIGN KEY ([BloodGroupId]) REFERENCES [BloodGroups] ([BloodGroupId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BloodUnits_DonationCamps_DonationCampId] FOREIGN KEY ([DonationCampId]) REFERENCES [DonationCamps] ([CampId]) ON DELETE SET NULL,
        CONSTRAINT [FK_BloodUnits_Donors_DonorId] FOREIGN KEY ([DonorId]) REFERENCES [Donors] ([DonorId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BloodUnits_Requests_AllocatedRequestId] FOREIGN KEY ([AllocatedRequestId]) REFERENCES [Requests] ([RequestId]) ON DELETE SET NULL
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'BloodGroupId', N'Description', N'GroupCode') AND [object_id] = OBJECT_ID(N'[BloodGroups]'))
        SET IDENTITY_INSERT [BloodGroups] ON;
    EXEC(N'INSERT INTO [BloodGroups] ([BloodGroupId], [Description], [GroupCode])
    VALUES (1, N''A Positive'', N''A+''),
    (2, N''A Negative'', N''A-''),
    (3, N''B Positive'', N''B+''),
    (4, N''B Negative'', N''B-''),
    (5, N''AB Positive'', N''AB+''),
    (6, N''AB Negative'', N''AB-''),
    (7, N''O Positive'', N''O+''),
    (8, N''O Negative'', N''O-'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'BloodGroupId', N'Description', N'GroupCode') AND [object_id] = OBJECT_ID(N'[BloodGroups]'))
        SET IDENTITY_INSERT [BloodGroups] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BloodGroups_GroupCode] ON [BloodGroups] ([GroupCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BloodUnits_AllocatedRequestId] ON [BloodUnits] ([AllocatedRequestId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BloodUnits_DonationCampId] ON [BloodUnits] ([DonationCampId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BloodUnits_DonorId] ON [BloodUnits] ([DonorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BloodUnits_Search_Group_Status_Expiry] ON [BloodUnits] ([BloodGroupId], [Status], [ExpiryDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BloodUnits_UnitCode] ON [BloodUnits] ([UnitCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CampRegistrations_CampId] ON [CampRegistrations] ([CampId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CampRegistrations_DonorId_CampId] ON [CampRegistrations] ([DonorId], [CampId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DonationCamps_Search_City_Date] ON [DonationCamps] ([City], [CampDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Donors_BloodGroupId] ON [Donors] ([BloodGroupId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Donors_Email] ON [Donors] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Donors_Search_City_Group_Eligible] ON [Donors] ([City], [BloodGroupId], [IsEligible]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Donors_UserAccountId] ON [Donors] ([UserAccountId]) WHERE [UserAccountId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Hospitals_City] ON [Hospitals] ([City]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Hospitals_LicenseNumber] ON [Hospitals] ([LicenseNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Hospitals_UserAccountId] ON [Hospitals] ([UserAccountId]) WHERE [UserAccountId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Requests_BloodGroupId] ON [Requests] ([BloodGroupId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Requests_HospitalId] ON [Requests] ([HospitalId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Requests_Search_Status_Urgency_Group] ON [Requests] ([Status], [UrgencyLevel], [BloodGroupId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UserAccounts_Email] ON [UserAccounts] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095915_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203095915_InitialCreate', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095955_AddSqlObjects'
)
BEGIN

    EXEC(N'
    CREATE OR ALTER VIEW dbo.vw_BloodGroupStockSummary
    AS
    SELECT
        bg.BloodGroupId,
        bg.GroupCode,
        bg.Description,
        COUNT(bu.BloodUnitId) AS TotalUnits,
        ISNULL(SUM(CASE WHEN bu.Status = 1 AND bu.ExpiryDate >= CAST(GETDATE() AS date) THEN 1 ELSE 0 END), 0) AS AvailableUnits,
        ISNULL(SUM(CASE WHEN bu.Status = 2 THEN 1 ELSE 0 END), 0) AS AllocatedUnits,
        ISNULL(SUM(CASE WHEN bu.Status = 1 AND bu.ExpiryDate >= CAST(GETDATE() AS date) AND bu.ExpiryDate <= DATEADD(DAY, 7, CAST(GETDATE() AS date)) THEN 1 ELSE 0 END), 0) AS ExpiringSoonUnits,
        ISNULL(SUM(CASE WHEN bu.Status = 3 OR (bu.Status = 1 AND bu.ExpiryDate < CAST(GETDATE() AS date)) THEN 1 ELSE 0 END), 0) AS ExpiredUnits
    FROM dbo.BloodGroups bg
    LEFT JOIN dbo.BloodUnits bu ON bu.BloodGroupId = bg.BloodGroupId
    GROUP BY bg.BloodGroupId, bg.GroupCode, bg.Description;
    ');

END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095955_AddSqlObjects'
)
BEGIN

    EXEC(N'
    CREATE OR ALTER PROCEDURE dbo.sp_FulfillBloodRequest
        @RequestId INT,
        @AllocatedCount INT OUTPUT
    AS
    BEGIN
        SET NOCOUNT ON;
        SET XACT_ABORT ON;

        SET @AllocatedCount = 0;

        BEGIN TRANSACTION;

        DECLARE @BloodGroupId INT;
        DECLARE @Remaining INT;
        DECLARE @CurrentStatus INT;

        SELECT
            @BloodGroupId = BloodGroupId,
            @Remaining = UnitsRequired - UnitsFulfilled,
            @CurrentStatus = Status
        FROM dbo.Requests WITH (UPDLOCK, HOLDLOCK)
        WHERE RequestId = @RequestId;

        IF @BloodGroupId IS NULL OR @CurrentStatus IN (3, 4) OR @Remaining <= 0
        BEGIN
            COMMIT TRANSACTION;
            RETURN;
        END

        ;WITH EligibleUnits AS (
            SELECT TOP (@Remaining) BloodUnitId
            FROM dbo.BloodUnits WITH (UPDLOCK, ROWLOCK)
            WHERE BloodGroupId = @BloodGroupId
              AND Status = 1
              AND ExpiryDate >= CAST(GETDATE() AS date)
            ORDER BY ExpiryDate ASC, BloodUnitId ASC
        )
        UPDATE bu
        SET bu.Status = 2,
            bu.AllocatedRequestId = @RequestId
        FROM dbo.BloodUnits bu
        INNER JOIN EligibleUnits eu ON bu.BloodUnitId = eu.BloodUnitId;

        SET @AllocatedCount = @@ROWCOUNT;

        IF @AllocatedCount > 0
        BEGIN
            UPDATE dbo.Requests
            SET UnitsFulfilled = UnitsFulfilled + @AllocatedCount,
                Status = CASE
                            WHEN (UnitsFulfilled + @AllocatedCount) >= UnitsRequired THEN 3
                            ELSE 2
                         END
            WHERE RequestId = @RequestId;
        END

        COMMIT TRANSACTION;
    END;
    ');

END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095955_AddSqlObjects'
)
BEGIN

    EXEC(N'
    CREATE OR ALTER TRIGGER dbo.trg_BloodUnit_AfterInsert_UpdateDonor
    ON dbo.BloodUnits
    AFTER INSERT
    AS
    BEGIN
        SET NOCOUNT ON;

        UPDATE d
        SET
            d.LastDonationDate = CASE
                WHEN d.LastDonationDate IS NULL OR ins.MaxCollectionDate > d.LastDonationDate
                    THEN ins.MaxCollectionDate
                ELSE d.LastDonationDate
            END,
            d.IsEligible = CASE
                WHEN DATEDIFF(DAY, ins.MaxCollectionDate, CAST(GETDATE() AS date)) < 90 THEN 0
                ELSE d.IsEligible
            END
        FROM dbo.Donors d
        INNER JOIN (
            SELECT DonorId, MAX(CollectionDate) AS MaxCollectionDate
            FROM inserted
            GROUP BY DonorId
        ) ins ON d.DonorId = ins.DonorId;
    END;
    ');

END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203095955_AddSqlObjects'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203095955_AddSqlObjects', N'8.0.11');
END;
GO

COMMIT;
GO

