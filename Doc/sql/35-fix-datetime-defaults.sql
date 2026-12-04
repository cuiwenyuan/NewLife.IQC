-- ============================================================================
-- 35 · 时间审计列 DEFAULT 修复守护脚本（幂等，可重复执行）
-- 背景：XCode 12.4.2026.1201 对 SQL Server 自动建表时，NOT NULL 且无 DefaultValue
--       的 DateTime 列生成 DEFAULT ('0001-01-01')——'0001-01-01' 是 datetime2 的
--       最小值，超出 datetime 的下限 1753-01-01，任何省略审计列的 INSERT（如
--       34 号基础数据脚本）在求值 DEFAULT 时报 Msg 242 varchar→datetime 转换超界。
--       （应用自身写数据不炸：AuditStamp 显式赋值 CreateTime 不走 DEFAULT。）
-- 行为：遍历全部 IQC_ 开头的表，把 CreateTime/UpdateTime 的 DEFAULT 约束统一
--       重建为 (getdate())；已经是 getdate() 的跳过（幂等）。
-- 执行顺序：18~33 号之后、34 号之前；以后每次部署基础数据/初始化脚本前先跑一遍。
-- 执行：sqlcmd -S <服务器> -E -d IQC -f 65001 -i Doc/sql/35-fix-datetime-defaults.sql
-- ============================================================================

SET XACT_ABORT ON;
SET NOCOUNT ON;
DECLARE @cnt INT = 0;

DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT dc.name AS ConstraintName,
           QUOTENAME(OBJECT_SCHEMA_NAME(dc.parent_object_id)) + '.' + QUOTENAME(OBJECT_NAME(dc.parent_object_id)) AS Tbl,
           c.name AS ColRaw,
           QUOTENAME(c.name) AS ColQuoted,
           REPLACE(OBJECT_NAME(dc.parent_object_id), ' ', '_') AS TblRaw
    FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE OBJECT_NAME(dc.parent_object_id) LIKE 'IQC[_]%'
      AND c.name IN ('CreateTime', 'UpdateTime')
      AND dc.definition NOT LIKE '%getdate()%';

DECLARE @cname sysname, @tbl nvarchar(300), @colraw sysname, @colq nvarchar(100), @tblraw sysname, @sql nvarchar(1000);
OPEN cur;
FETCH NEXT FROM cur INTO @cname, @tbl, @colraw, @colq, @tblraw;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'ALTER TABLE ' + @tbl + N' DROP CONSTRAINT ' + QUOTENAME(@cname)
             + N'; ALTER TABLE ' + @tbl + N' ADD CONSTRAINT [DF_' + @tblraw
             + N'_' + @colraw + N'] DEFAULT (getdate()) FOR ' + @colq + N';';
    EXEC sp_executesql @sql;
    SET @cnt += 1;
    PRINT N'已修复: ' + @tbl + N'.' + @colq + N' -> getdate()';
    FETCH NEXT FROM cur INTO @cname, @tbl, @colraw, @colq, @tblraw;
END
CLOSE cur; DEALLOCATE cur;

PRINT N'35 号完成：本次修复 ' + CAST(@cnt AS nvarchar(10)) + N' 处（0 = 全部已是 getdate，幂等跳过）';
GO
