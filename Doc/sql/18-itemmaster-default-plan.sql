/*
  Migration 18: InspectPlan becomes a reusable template library.

  Before: one plan per item. IQC_InspectPlan.ItemCode was NOT NULL and unique with Version,
          so every item had to carry its own copy of the plan.
  After : plans are templates. The binding lives on IQC_ItemMaster.DefaultPlanID and pins
          an exact plan version. Many items may point to the same plan row.

  Order matters:
    1. add column + index on ItemMaster
    2. backfill from the legacy ItemCode/IsDefault relationship
    3. drop the default constraint and indexes that block ALTER COLUMN on ItemCode
    4. make ItemCode nullable (it is now only "source item", not a key)
    5. recreate the plain index on ItemCode, add one on PlanCode

  All statements are idempotent. Pure ASCII on purpose: sqlcmd reads this file with the
  system ANSI code page, so non-ASCII comments would be garbled.
*/

SET NOCOUNT ON;
GO

PRINT '--- 1. IQC_ItemMaster.DefaultPlanID ---';
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('IQC_ItemMaster') AND name = 'DefaultPlanID')
BEGIN
    ALTER TABLE IQC_ItemMaster ADD DefaultPlanID INT NULL;
    PRINT 'added column IQC_ItemMaster.DefaultPlanID';
END
ELSE
    PRINT 'column already exists, skipped';
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_ItemMaster') AND name = 'IX_IQC_ItemMaster_DefaultPlanID')
BEGIN
    CREATE INDEX IX_IQC_ItemMaster_DefaultPlanID ON IQC_ItemMaster(DefaultPlanID);
    PRINT 'created IX_IQC_ItemMaster_DefaultPlanID';
END
ELSE
    PRINT 'index already exists, skipped';
GO

PRINT '--- 2. Backfill from legacy per-item default plan ---';
UPDATE m
SET m.DefaultPlanID = x.PlanID
FROM IQC_ItemMaster m
CROSS APPLY (
    SELECT TOP 1 p.ID AS PlanID
    FROM IQC_InspectPlan p
    WHERE p.ItemCode = m.ItemCode
      AND p.IsDefault = 1
      AND p.Status = 'Published'
    ORDER BY p.Version DESC, p.ID DESC
) x
WHERE m.DefaultPlanID IS NULL;
PRINT 'backfilled items: ' + CAST(@@ROWCOUNT AS VARCHAR(10));
GO

PRINT '--- 3. Drop objects that block ALTER COLUMN(ItemCode) ---';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_InspectPlan') AND name = 'IU_IQC_InspectPlan_ItemCode_Version')
BEGIN
    DROP INDEX IU_IQC_InspectPlan_ItemCode_Version ON IQC_InspectPlan;
    PRINT 'dropped unique index IU_IQC_InspectPlan_ItemCode_Version (multiple NULLs would violate it)';
END
ELSE
    PRINT 'unique index not present, skipped';
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_InspectPlan') AND name = 'IX_IQC_InspectPlan_ItemCode')
BEGIN
    DROP INDEX IX_IQC_InspectPlan_ItemCode ON IQC_InspectPlan;
    PRINT 'dropped IX_IQC_InspectPlan_ItemCode (will be recreated)';
END
GO

DECLARE @df SYSNAME;
SELECT @df = dc.name
FROM sys.default_constraints dc
INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID('IQC_InspectPlan') AND c.name = 'ItemCode';

IF @df IS NOT NULL
BEGIN
    EXEC('ALTER TABLE IQC_InspectPlan DROP CONSTRAINT ' + @df);
    PRINT 'dropped default constraint on ItemCode: ' + @df;
END
ELSE
    PRINT 'no default constraint on ItemCode, skipped';
GO

PRINT '--- 4. Make ItemCode nullable ---';
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('IQC_InspectPlan') AND name = 'ItemCode' AND is_nullable = 0)
BEGIN
    ALTER TABLE IQC_InspectPlan ALTER COLUMN ItemCode NVARCHAR(50) NULL;
    PRINT 'IQC_InspectPlan.ItemCode is now NULL-able';
END
ELSE
    PRINT 'ItemCode already nullable, skipped';
GO

PRINT '--- 5. Recreate indexes ---';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_InspectPlan') AND name = 'IX_IQC_InspectPlan_ItemCode')
BEGIN
    CREATE INDEX IX_IQC_InspectPlan_ItemCode ON IQC_InspectPlan(ItemCode);
    PRINT 'recreated IX_IQC_InspectPlan_ItemCode';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_InspectPlan') AND name = 'IX_IQC_InspectPlan_PlanCode')
BEGIN
    CREATE INDEX IX_IQC_InspectPlan_PlanCode ON IQC_InspectPlan(PlanCode);
    PRINT 'created IX_IQC_InspectPlan_PlanCode';
END
GO

PRINT '--- 6. Verification ---';
SELECT COUNT(*) AS TotalItems FROM IQC_ItemMaster;
SELECT COUNT(*) AS ItemsWithPlan FROM IQC_ItemMaster WHERE DefaultPlanID IS NOT NULL;
SELECT COUNT(*) AS TotalPlans FROM IQC_InspectPlan;
SELECT m.ItemCode, m.DefaultPlanID, p.PlanCode, p.Version, p.Status
FROM IQC_ItemMaster m
LEFT JOIN IQC_InspectPlan p ON p.ID = m.DefaultPlanID
ORDER BY m.ItemCode;
GO
