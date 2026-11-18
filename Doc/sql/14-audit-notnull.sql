/* ============================================================================
 * 14-audit-notnull.sql
 * Doc/14 audit-column standard - Step C.
 * Adds a DEFAULT constraint to each of the 8 audit columns on 19 tables
 * and switches them to NOT NULL.
 *
 * Why:
 *   The audit columns were previously guaranteed only by the C# AuditStamp
 *   filler. The columns themselves were nullable and had no default, so any
 *   write that bypasses the entity layer (manual SQL, ETL, third-party tools)
 *   left NULL behind and the UI showed a blank creator. This script pushes the
 *   rule down into the database as a second line of defence.
 *
 * Idempotent: safe to re-run. Existing constraints are skipped; the ALTER
 * COLUMN statements are no-ops when the column is already NOT NULL.
 *
 * Constraints on how this script must be kept:
 *   1) Pure ASCII only. "sqlcmd -i" reads the file with the system ANSI code
 *      page; a UTF-8 file with non-ASCII bytes fails silently (no output, no
 *      error, nothing executed).
 *   2) Run 14-audit-backfill.sql first, otherwise ALTER COLUMN NOT NULL fails
 *      on the rows that still hold NULL.
 *   3) Order inside each table matters: backfill -> DEFAULT -> NOT NULL.
 *   4) In Git Bash, passing an absolute path to -i breaks argument parsing
 *      ("The -E and the -U/-P options are mutually exclusive"). cd to the
 *      script folder and use a relative path.
 *   5) One UPDATE statement per column. The right-hand side of a single UPDATE
 *      reads the OLD value, so "SET a = X, b = ISNULL(b, a)" leaves b NULL.
 *
 * Usage:
 *   cd /c/Users/Troy/WorkBuddy/NewLife.IQC/Doc/sql
 *   sqlcmd -S . -E -d IQC -i 14-audit-notnull.sql -W -s "|"
 * ============================================================================ */

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

DECLARE @t sysname, @sql nvarchar(max);

DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
SELECT v.t FROM (VALUES
    ('ApiLog'), ('ChangeLog'), ('DefectPhoto'), ('DefectRecord'), ('DisposalRecord'),
    ('InspectItemDict'), ('InspectOrderItem'), ('InspectPlan'), ('InspectPlanItem'),
    ('InspectRecord'), ('InspectReport'), ('InspectionOrder'), ('Material'),
    ('Receipt'), ('ReceiptLine'), ('SendLog'), ('Supplier'), ('SupplierContact'), ('SysParam')
) AS v(t)
WHERE EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = v.t)
ORDER BY v.t;

OPEN cur;
FETCH NEXT FROM cur INTO @t;

WHILE @@FETCH_STATUS = 0
BEGIN
    /* --- 1) Backfill remaining NULLs. Must happen before ALTER COLUMN NOT NULL.
           One statement per column: a single UPDATE reads the old values. --- */
    SET @sql = N'UPDATE [' + @t + N'] SET CreateUserId = 0 WHERE CreateUserId IS NULL;';
    EXEC sp_executesql @sql;

    SET @sql = N'UPDATE [' + @t + N'] SET CreateUserName = N''system'' WHERE CreateUserName IS NULL OR CreateUserName = N'''';';
    EXEC sp_executesql @sql;

    SET @sql = N'UPDATE [' + @t + N'] SET CreateTime = GETDATE() WHERE CreateTime IS NULL;';
    EXEC sp_executesql @sql;

    SET @sql = N'UPDATE [' + @t + N'] SET CreateIP = N'''' WHERE CreateIP IS NULL;';
    EXEC sp_executesql @sql;

    /* Update side follows the create side when it can, otherwise the system defaults. */
    SET @sql = N'UPDATE [' + @t + N'] SET UpdateUserId = CreateUserId WHERE UpdateUserId IS NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'UPDATE [' + @t + N'] SET UpdateUserId = 0 WHERE UpdateUserId IS NULL;';
    EXEC sp_executesql @sql;

    SET @sql = N'UPDATE [' + @t + N'] SET UpdateUserName = CreateUserName WHERE UpdateUserName IS NULL OR UpdateUserName = N'''';';
    EXEC sp_executesql @sql;
    SET @sql = N'UPDATE [' + @t + N'] SET UpdateUserName = N''system'' WHERE UpdateUserName IS NULL OR UpdateUserName = N'''';';
    EXEC sp_executesql @sql;

    SET @sql = N'UPDATE [' + @t + N'] SET UpdateTime = CreateTime WHERE UpdateTime IS NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'UPDATE [' + @t + N'] SET UpdateTime = GETDATE() WHERE UpdateTime IS NULL;';
    EXEC sp_executesql @sql;

    SET @sql = N'UPDATE [' + @t + N'] SET UpdateIP = CreateIP WHERE UpdateIP IS NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'UPDATE [' + @t + N'] SET UpdateIP = N'''' WHERE UpdateIP IS NULL;';
    EXEC sp_executesql @sql;

    /* --- 2) DEFAULT constraints: the safety net for writes that skip the entity layer --- */
    IF OBJECT_ID('DF_' + @t + '_CreateUserId') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_CreateUserId] DEFAULT(0) FOR CreateUserId;';
        EXEC sp_executesql @sql;
    END

    IF OBJECT_ID('DF_' + @t + '_CreateUserName') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_CreateUserName] DEFAULT(N''system'') FOR CreateUserName;';
        EXEC sp_executesql @sql;
    END

    IF OBJECT_ID('DF_' + @t + '_CreateTime') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_CreateTime] DEFAULT(GETDATE()) FOR CreateTime;';
        EXEC sp_executesql @sql;
    END

    IF OBJECT_ID('DF_' + @t + '_CreateIP') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_CreateIP] DEFAULT(N'''') FOR CreateIP;';
        EXEC sp_executesql @sql;
    END

    IF OBJECT_ID('DF_' + @t + '_UpdateUserId') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_UpdateUserId] DEFAULT(0) FOR UpdateUserId;';
        EXEC sp_executesql @sql;
    END

    IF OBJECT_ID('DF_' + @t + '_UpdateUserName') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_UpdateUserName] DEFAULT(N''system'') FOR UpdateUserName;';
        EXEC sp_executesql @sql;
    END

    IF OBJECT_ID('DF_' + @t + '_UpdateTime') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_UpdateTime] DEFAULT(GETDATE()) FOR UpdateTime;';
        EXEC sp_executesql @sql;
    END

    IF OBJECT_ID('DF_' + @t + '_UpdateIP') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_UpdateIP] DEFAULT(N'''') FOR UpdateIP;';
        EXEC sp_executesql @sql;
    END

    /* --- 3) NOT NULL. Types verified identical on all 19 tables: int / nvarchar(50) / datetime --- */
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN CreateUserId int NOT NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN CreateUserName nvarchar(50) NOT NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN CreateTime datetime NOT NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN CreateIP nvarchar(50) NOT NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN UpdateUserId int NOT NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN UpdateUserName nvarchar(50) NOT NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN UpdateTime datetime NOT NULL;';
    EXEC sp_executesql @sql;
    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN UpdateIP nvarchar(50) NOT NULL;';
    EXEC sp_executesql @sql;

    FETCH NEXT FROM cur INTO @t;
END

CLOSE cur;
DEALLOCATE cur;

COMMIT;

/* ============================ Self check ============================ */

/* 1) Audit columns still nullable. Expected 0. */
SELECT 'NullableAuditColumns' AS Item, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME IN ('ApiLog','ChangeLog','DefectPhoto','DefectRecord','DisposalRecord','InspectItemDict','InspectOrderItem',
                     'InspectPlan','InspectPlanItem','InspectRecord','InspectReport','InspectionOrder','Material',
                     'Receipt','ReceiptLine','SendLog','Supplier','SupplierContact','SysParam')
  AND COLUMN_NAME IN ('CreateUserId','CreateUserName','CreateTime','CreateIP','UpdateUserId','UpdateUserName','UpdateTime','UpdateIP')
  AND IS_NULLABLE = 'YES';

/* 2) Audit columns without a DEFAULT. Expected 0. */
SELECT 'AuditColumnsWithoutDefault' AS Item, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME IN ('ApiLog','ChangeLog','DefectPhoto','DefectRecord','DisposalRecord','InspectItemDict','InspectOrderItem',
                     'InspectPlan','InspectPlanItem','InspectRecord','InspectReport','InspectionOrder','Material',
                     'Receipt','ReceiptLine','SendLog','Supplier','SupplierContact','SysParam')
  AND COLUMN_NAME IN ('CreateUserId','CreateUserName','CreateTime','CreateIP','UpdateUserId','UpdateUserName','UpdateTime','UpdateIP')
  AND COLUMN_DEFAULT IS NULL;

/* 3) Total audit columns in place. Expected 19 x 8 = 152. */
SELECT 'AuditColumnsTotal' AS Item, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME IN ('ApiLog','ChangeLog','DefectPhoto','DefectRecord','DisposalRecord','InspectItemDict','InspectOrderItem',
                     'InspectPlan','InspectPlanItem','InspectRecord','InspectReport','InspectionOrder','Material',
                     'Receipt','ReceiptLine','SendLog','Supplier','SupplierContact','SysParam')
  AND COLUMN_NAME IN ('CreateUserId','CreateUserName','CreateTime','CreateIP','UpdateUserId','UpdateUserName','UpdateTime','UpdateIP');

/* 4) Per-table NULL counts across all 8 columns. Expected no rows. */
IF OBJECT_ID('tempdb..#audit') IS NOT NULL DROP TABLE #audit;
CREATE TABLE #audit(t sysname, rows_ int, nullCnt int);

DECLARE @t2 sysname, @sql2 nvarchar(max);
DECLARE cur2 CURSOR LOCAL FAST_FORWARD FOR
SELECT v.t FROM (VALUES
    ('ApiLog'), ('ChangeLog'), ('DefectPhoto'), ('DefectRecord'), ('DisposalRecord'),
    ('InspectItemDict'), ('InspectOrderItem'), ('InspectPlan'), ('InspectPlanItem'),
    ('InspectRecord'), ('InspectReport'), ('InspectionOrder'), ('Material'),
    ('Receipt'), ('ReceiptLine'), ('SendLog'), ('Supplier'), ('SupplierContact'), ('SysParam')
) AS v(t)
WHERE EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = v.t)
ORDER BY v.t;

OPEN cur2;
FETCH NEXT FROM cur2 INTO @t2;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql2 = N'INSERT INTO #audit SELECT ''' + @t2 + ''', COUNT(*), SUM(CASE WHEN CreateUserId IS NULL OR CreateUserName IS NULL'
             + N' OR CreateTime IS NULL OR CreateIP IS NULL OR UpdateUserId IS NULL OR UpdateUserName IS NULL'
             + N' OR UpdateTime IS NULL OR UpdateIP IS NULL THEN 1 ELSE 0 END) FROM [' + @t2 + N'];';
    EXEC sp_executesql @sql2;
    FETCH NEXT FROM cur2 INTO @t2;
END
CLOSE cur2;
DEALLOCATE cur2;

SELECT t, rows_, nullCnt FROM #audit WHERE ISNULL(nullCnt, 0) > 0 ORDER BY t;
SELECT COUNT(*) AS TablesChecked, SUM(rows_) AS TotalRows, SUM(ISNULL(nullCnt, 0)) AS RowsWithNull FROM #audit;
