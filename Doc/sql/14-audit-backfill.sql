/* =============================================================
   14 · Business-table audit fields - backfill existing rows
   Target : SQL Server, database IQC (Data Source=. / integrated auth)
   Run    : sqlcmd -S . -d IQC -E -b -i Doc/sql/14-audit-backfill.sql

   IMPORTANT - this file is deliberately pure ASCII.
   sqlcmd reads -i scripts with the system ANSI code page; a UTF-8
   script with Chinese comments is silently truncated and executes
   nothing at all (zero output, zero errors). Keep it ASCII, or save
   it as GBK if you must use Chinese.

   Covers all 19 business/log tables (ApiLog and SendLog included).

   Two steps in one transaction, idempotent:
     1) old columns -> new columns (only when the target column is empty,
        never overwrite an existing value)
     2) NULL guard on the new columns: id -> 0, time -> sane value,
        user name -> 'system'
   No column is dropped here. DROP lives in 14-audit-drop-old-columns.sql
   and must be run only after reviewing this script's result.
   ============================================================= */
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

/* ---------- 1. old columns -> new columns ---------- */

-- InspectionOrder: Creator -> CreateUserName / UpdateUserName
IF COL_LENGTH('dbo.InspectionOrder', 'Creator') IS NOT NULL
    EXEC(N'UPDATE dbo.InspectionOrder SET CreateUserName = Creator, UpdateUserName = Creator WHERE ISNULL(CreateUserName, '''') = '''' AND ISNULL(Creator, '''') <> ''''');

-- Receipt: Creator -> CreateUserName / UpdateUserName
IF COL_LENGTH('dbo.Receipt', 'Creator') IS NOT NULL
    EXEC(N'UPDATE dbo.Receipt SET CreateUserName = Creator, UpdateUserName = Creator WHERE ISNULL(CreateUserName, '''') = '''' AND ISNULL(Creator, '''') <> ''''');

-- DefectPhoto: Uploader / UploadTime -> CreateUserName / CreateTime
IF COL_LENGTH('dbo.DefectPhoto', 'Uploader') IS NOT NULL
    EXEC(N'UPDATE dbo.DefectPhoto SET CreateUserName = Uploader WHERE ISNULL(CreateUserName, '''') = '''' AND ISNULL(Uploader, '''') <> ''''');

IF COL_LENGTH('dbo.DefectPhoto', 'UploadTime') IS NOT NULL
    EXEC(N'UPDATE dbo.DefectPhoto SET CreateTime = ISNULL(CreateTime, UploadTime) WHERE CreateTime IS NULL AND UploadTime IS NOT NULL');

-- InspectReport: Generator / GenerateTime -> CreateUserName / CreateTime
IF COL_LENGTH('dbo.InspectReport', 'Generator') IS NOT NULL
    EXEC(N'UPDATE dbo.InspectReport SET CreateUserName = Generator WHERE ISNULL(CreateUserName, '''') = '''' AND ISNULL(Generator, '''') <> ''''');

IF COL_LENGTH('dbo.InspectReport', 'GenerateTime') IS NOT NULL
    EXEC(N'UPDATE dbo.InspectReport SET CreateTime = ISNULL(CreateTime, GenerateTime) WHERE CreateTime IS NULL AND GenerateTime IS NOT NULL');

-- DisposalRecord: Handler / HandleTime -> CreateUserName / CreateTime
IF COL_LENGTH('dbo.DisposalRecord', 'Handler') IS NOT NULL
    EXEC(N'UPDATE dbo.DisposalRecord SET CreateUserName = Handler WHERE ISNULL(CreateUserName, '''') = '''' AND ISNULL(Handler, '''') <> ''''');

IF COL_LENGTH('dbo.DisposalRecord', 'HandleTime') IS NOT NULL
    EXEC(N'UPDATE dbo.DisposalRecord SET CreateTime = ISNULL(CreateTime, HandleTime) WHERE CreateTime IS NULL AND HandleTime IS NOT NULL');

/* ---------- 2. NULL guard on the new columns ---------- */
/* Explicit whitelist on purpose: do NOT select tables by "has column
   CreateUserId" - Cube(Membership) tables such as AccessRule / Menu /
   AppModule also carry CreateUserId but have no CreateUserName, which
   raises Msg 207 and (with XACT_ABORT) rolls the whole batch back.     */
DECLARE @t sysname, @sql nvarchar(max);

DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT TABLE_NAME
      FROM INFORMATION_SCHEMA.TABLES
     WHERE TABLE_SCHEMA = 'dbo'
       AND TABLE_NAME IN ('Supplier','SupplierContact','Material','InspectItemDict','InspectPlan','InspectPlanItem','Receipt','ReceiptLine','InspectionOrder','InspectOrderItem','InspectRecord','DefectRecord','DefectPhoto','InspectReport','SysParam','ChangeLog','DisposalRecord','ApiLog','SendLog')
     ORDER BY TABLE_NAME;

OPEN cur;
FETCH NEXT FROM cur INTO @t;
WHILE @@FETCH_STATUS = 0
BEGIN
    -- 2.1 ids and create time: NULL -> default
    SET @sql = N'UPDATE ' + QUOTENAME(@t) + N' SET CreateUserId = ISNULL(CreateUserId, 0), UpdateUserId = ISNULL(UpdateUserId, 0), CreateTime = ISNULL(CreateTime, GETDATE()) WHERE CreateUserId IS NULL OR UpdateUserId IS NULL OR CreateTime IS NULL';
    EXEC sp_executesql @sql;

    -- 2.2 create user name: NULL -> system
    SET @sql = N'UPDATE ' + QUOTENAME(@t) + N' SET CreateUserName = ISNULL(CreateUserName, N''system''), UpdateTime = ISNULL(UpdateTime, CreateTime) WHERE CreateUserName IS NULL OR UpdateTime IS NULL';
    EXEC sp_executesql @sql;

    -- 2.3 update side follows create side. Must be a separate statement:
    --     inside one UPDATE the right-hand side reads the OLD values.
    SET @sql = N'UPDATE ' + QUOTENAME(@t) + N' SET UpdateUserName = ISNULL(UpdateUserName, CreateUserName), UpdateIP = ISNULL(UpdateIP, CreateIP) WHERE UpdateUserName IS NULL OR UpdateIP IS NULL';
    EXEC sp_executesql @sql;

    FETCH NEXT FROM cur INTO @t;
END
CLOSE cur;
DEALLOCATE cur;

COMMIT;

/* ---------- 3. self check: all four rows must be 0 ---------- */
SELECT 'InspectionOrder.EmptyCreateUser' AS chk, COUNT(*) AS n FROM dbo.InspectionOrder WHERE ISNULL(CreateUserName, '') = ''
UNION ALL SELECT 'InspectionOrder.EmptyCreateTime', COUNT(*) FROM dbo.InspectionOrder WHERE CreateTime IS NULL
UNION ALL SELECT 'InspectionOrder.EmptyUpdateTime', COUNT(*) FROM dbo.InspectionOrder WHERE UpdateTime IS NULL
UNION ALL SELECT 'InspectionOrder.EmptyUpdateUser', COUNT(*) FROM dbo.InspectionOrder WHERE ISNULL(UpdateUserName, '') = ''
UNION ALL SELECT 'ApiLog.EmptyCreateUser', COUNT(*) FROM dbo.ApiLog WHERE ISNULL(CreateUserName, '') = ''
UNION ALL SELECT 'SendLog.EmptyCreateUser', COUNT(*) FROM dbo.SendLog WHERE ISNULL(CreateUserName, '') = '';
