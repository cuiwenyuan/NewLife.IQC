/* ============================================================================
 * 15-enable-column.sql
 * Doc/03 data-model standard section 1.2 - universal Enable flag.
 *
 * What it does, per table (19 tables):
 *   1) add [Enable] bit NULL when missing
 *   2) copy IsActive -> Enable when the legacy column exists (3 master-data tables)
 *   3) backfill remaining NULLs with 1 (enabled)
 *   4) add a named DEFAULT(1) constraint and switch the column to NOT NULL
 * Then the legacy IsActive column is dropped, together with its default constraint.
 *
 * Why the entity layer still needs a hook:
 *   DefaultValue="1" in Model.xml only reaches the database DDL. XCode writes every
 *   column in the INSERT, so a brand-new entity would carry the CLR default false.
 *   Entities/State/EnableStamp.cs fills true on insert when the caller never set it.
 *
 * Idempotent: safe to re-run; every step is guarded.
 *
 * Must stay pure ASCII: sqlcmd -i reads the file with the system ANSI code page and
 * a UTF-8 file with non-ASCII bytes fails silently (no output, no error, no work).
 *
 * Git Bash: cd into this folder and pass a RELATIVE path to -i. An absolute path
 * breaks argument parsing ("The -E and the -U/-P options are mutually exclusive").
 *
 * Usage:
 *   cd /c/Users/Troy/WorkBuddy/NewLife.IQC/Doc/sql
 *   sqlcmd -S . -E -d IQC -i 15-enable-column.sql -W -s "|"
 * ============================================================================ */

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

DECLARE @t sysname, @sql nvarchar(max), @df sysname;

/* Column comment text, built without non-ASCII bytes so the file stays pure ASCII. */
DECLARE @desc nvarchar(50) = NCHAR(26159) + NCHAR(21542) + NCHAR(21551) + NCHAR(29992);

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
    /* 1) add the column when the table does not have it yet */
    IF COL_LENGTH(@t, 'Enable') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD [Enable] bit NULL;';
        EXEC sp_executesql @sql;
    END

    /* 2) legacy data: IsActive and Enable mean the same thing on the three master-data tables */
    IF COL_LENGTH(@t, 'IsActive') IS NOT NULL
    BEGIN
        SET @sql = N'UPDATE [' + @t + N'] SET [Enable] = [IsActive] WHERE [Enable] IS NULL;';
        EXEC sp_executesql @sql;
    END

    /* 3) everything else defaults to enabled */
    SET @sql = N'UPDATE [' + @t + N'] SET [Enable] = 1 WHERE [Enable] IS NULL;';
    EXEC sp_executesql @sql;

    /* 4) named default + NOT NULL */
    IF OBJECT_ID('DF_' + @t + '_Enable') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] ADD CONSTRAINT [DF_' + @t + N'_Enable] DEFAULT(1) FOR [Enable];';
        EXEC sp_executesql @sql;
    END

    SET @sql = N'ALTER TABLE [' + @t + N'] ALTER COLUMN [Enable] bit NOT NULL;';
    EXEC sp_executesql @sql;

    /* 5) column comment, so XCode stops reporting the table as "modify by hand" at every start.
          The value is the Chinese for "enabled or not", spelled with NCHAR so this file stays ASCII:
          26159=shi 21542=fou 21551=qi 29992=yong.
          Note: EXEC proc @p = <expression> is a SYNTAX ERROR in T-SQL - the value must travel
          through a variable, which is why the batch below takes @v as a parameter. */
    IF EXISTS (
        SELECT 1
        FROM sys.extended_properties ep
        JOIN sys.columns c ON c.object_id = ep.major_id AND c.column_id = ep.minor_id
        WHERE ep.name = N'MS_Description' AND ep.class = 1
          AND c.object_id = OBJECT_ID('[' + @t + ']') AND c.name = N'Enable')
    BEGIN
        SET @sql = N'EXEC sys.sp_dropextendedproperty @name = N''MS_Description'', '
                 + N'@level0type = N''SCHEMA'', @level0name = N''dbo'', '
                 + N'@level1type = N''TABLE'', @level1name = N''' + @t + N''', '
                 + N'@level2type = N''COLUMN'', @level2name = N''Enable'';';
        EXEC sp_executesql @sql;
    END

    SET @sql = N'EXEC sys.sp_addextendedproperty @name = N''MS_Description'', @value = @v, '
             + N'@level0type = N''SCHEMA'', @level0name = N''dbo'', '
             + N'@level1type = N''TABLE'', @level1name = N''' + @t + N''', '
             + N'@level2type = N''COLUMN'', @level2name = N''Enable'';';
    EXEC sp_executesql @sql, N'@v nvarchar(50)', @v = @desc;

    FETCH NEXT FROM cur INTO @t;
END

CLOSE cur;
DEALLOCATE cur;

/* 6) drop the legacy column: default constraints block DROP COLUMN, so clear them first */
DECLARE cur2 CURSOR LOCAL FAST_FORWARD FOR
SELECT v.t FROM (VALUES ('Supplier'), ('Material'), ('InspectItemDict')) AS v(t)
WHERE COL_LENGTH(v.t, 'IsActive') IS NOT NULL;

OPEN cur2;
FETCH NEXT FROM cur2 INTO @t;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @df = NULL;
    SELECT TOP 1 @df = d.name
    FROM sys.default_constraints d
    WHERE d.parent_object_id = OBJECT_ID('[' + @t + ']')
      AND COL_NAME(d.parent_object_id, d.parent_column_id) = 'IsActive';

    IF @df IS NOT NULL
    BEGIN
        SET @sql = N'ALTER TABLE [' + @t + N'] DROP CONSTRAINT [' + @df + N'];';
        EXEC sp_executesql @sql;
    END

    SET @sql = N'ALTER TABLE [' + @t + N'] DROP COLUMN [IsActive];';
    EXEC sp_executesql @sql;

    FETCH NEXT FROM cur2 INTO @t;
END

CLOSE cur2;
DEALLOCATE cur2;

COMMIT;

/* ============================ Self check ============================ */

/* 1) Enable columns in place. Expected 19. */
SELECT 'EnableColumns' AS Item, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo' AND COLUMN_NAME = 'Enable'
  AND TABLE_NAME IN ('ApiLog','ChangeLog','DefectPhoto','DefectRecord','DisposalRecord','InspectItemDict','InspectOrderItem',
                     'InspectPlan','InspectPlanItem','InspectRecord','InspectReport','InspectionOrder','Material',
                     'Receipt','ReceiptLine','SendLog','Supplier','SupplierContact','SysParam');

/* 2) Enable columns still nullable. Expected 0. */
SELECT 'NullableEnable' AS Item, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo' AND COLUMN_NAME = 'Enable' AND IS_NULLABLE = 'YES';

/* 3) Enable columns without a DEFAULT. Expected 0. */
SELECT 'EnableWithoutDefault' AS Item, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo' AND COLUMN_NAME = 'Enable' AND COLUMN_DEFAULT IS NULL;

/* 4) Legacy column left behind. Expected 0. */
SELECT 'IsActiveLeft' AS Item, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo' AND COLUMN_NAME = 'IsActive';

/* 5) Rows with a NULL flag. Expected no rows. */
IF OBJECT_ID('tempdb..#en') IS NOT NULL DROP TABLE #en;
CREATE TABLE #en(t sysname, rows_ int, nullCnt int);

DECLARE @t3 sysname, @sql3 nvarchar(max);
DECLARE cur3 CURSOR LOCAL FAST_FORWARD FOR
SELECT v.t FROM (VALUES
    ('ApiLog'), ('ChangeLog'), ('DefectPhoto'), ('DefectRecord'), ('DisposalRecord'),
    ('InspectItemDict'), ('InspectOrderItem'), ('InspectPlan'), ('InspectPlanItem'),
    ('InspectRecord'), ('InspectReport'), ('InspectionOrder'), ('Material'),
    ('Receipt'), ('ReceiptLine'), ('SendLog'), ('Supplier'), ('SupplierContact'), ('SysParam')
) AS v(t)
WHERE EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = v.t)
ORDER BY v.t;

OPEN cur3;
FETCH NEXT FROM cur3 INTO @t3;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql3 = N'INSERT INTO #en SELECT ''' + @t3 + ''', COUNT(*), SUM(CASE WHEN [Enable] IS NULL THEN 1 ELSE 0 END) FROM [' + @t3 + N'];';
    EXEC sp_executesql @sql3;
    FETCH NEXT FROM cur3 INTO @t3;
END
CLOSE cur3;
DEALLOCATE cur3;

SELECT t, rows_, nullCnt FROM #en WHERE ISNULL(nullCnt, 0) > 0 ORDER BY t;
SELECT COUNT(*) AS TablesChecked, SUM(rows_) AS TotalRows, SUM(ISNULL(nullCnt, 0)) AS RowsWithNull FROM #en;

/* 6) Distribution: how many rows ended up enabled / disabled per table with rows. */
SELECT t, rows_, nullCnt FROM #en WHERE rows_ > 0 ORDER BY t;
