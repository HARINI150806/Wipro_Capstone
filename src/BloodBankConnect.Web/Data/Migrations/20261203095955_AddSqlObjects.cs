using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BloodBankConnect.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSqlObjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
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
");

            migrationBuilder.Sql(@"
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
");

            migrationBuilder.Sql(@"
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
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.trg_BloodUnit_AfterInsert_UpdateDonor;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.sp_FulfillBloodRequest;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_BloodGroupStockSummary;");
        }
    }
}
