/*
  22-rename-id-to-id.sql
  ----------------------------------------------------------------------------
  业务表 ID 字段命名统一：ID -> Id、XxxID -> XxxId（Doc/14 v1.16 配套脚本）

  背景：NewLife.Cube / XCode 已部分采纳《16 主键字段命名统一化建议》，
        主键与外键统一为 Id 后缀（主键 Id、外键 XxxId）。本项目业务表随之统一，
        避免 JSON 键出现 orderID 这类 CamelCase 变形，也与 Cube 新实体写法一致。

  范围：全部 IQC_ 业务表（21 张）中以大写 ID 结尾的列，共 35 列：
        - 主键 Id：18 张自增表（Supplier / InspectItemDict 为自然键，无此列）
        - 外键 OrderId ×8、ItemId ×3、PlanId ×3、ReceiptId ×1、ObjectId ×1、DefaultPlanId ×1
        另含 14 个索引名（IX_/IU_ 里的 OrderID/ItemID/PlanID 等片段）。

  特性：幂等。列改名用 COL_LENGTH 守卫、索引改名用 sys.indexes 守卫，
        重复执行是空操作。整体单事务，失败全部回滚。

  执行：sqlcmd -S <host> -E -d IQC -f 65001 -b -i "Doc/sql/22-rename-id-to-id.sql"
        （脚本为无 BOM UTF-8，必须 -f 65001，否则中文注释会让整批语句静默不执行）

  顺序：老库升级必须先跑 18/19/20/21，再跑本脚本 —— 那些脚本引用的是旧列名，
        本脚本执行后它们不再可用；全新库由 XCode 直接按 Model.xml 建表，无需本脚本。

  ⚠️ sp_rename 只改名不改数据：IDENTITY 种子、默认值、索引与约束的绑定关系全部保留，
     不需要搬迁数据，也不需要重建表。
  ----------------------------------------------------------------------------
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

/* ---------- 1. 列改名：ID -> Id、XxxID -> XxxId ---------- */
DECLARE @tbl sysname, @col sysname, @new sysname, @full nvarchar(400);
DECLARE @colCnt int = 0;

DECLARE curCol CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.name, c.name
    FROM sys.columns c
    JOIN sys.tables t ON t.object_id = c.object_id
    WHERE t.name LIKE 'IQC[_]%'
      AND c.name COLLATE Latin1_General_CS_AS LIKE '%ID'
    ORDER BY t.name, c.name;

OPEN curCol;
FETCH NEXT FROM curCol INTO @tbl, @col;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @new = LEFT(@col, LEN(@col) - 2) + 'Id';
    -- 守卫必须用大小写敏感比较：SQL Server 默认 CI 排序规则下 COL_LENGTH('X','Id') 会命中已有的 'ID' 列，
    -- 那样所有列都会被判成「目标已存在」而跳过（本项目首次执行就踩了这个坑）。
    IF NOT EXISTS (SELECT 1 FROM sys.columns
                   WHERE object_id = OBJECT_ID(@tbl) AND name = @new COLLATE Latin1_General_CS_AS)
    BEGIN
        SET @full = @tbl + '.' + @col;
        EXEC sp_rename @full, @new, 'COLUMN';
        SET @colCnt += 1;
        PRINT 'COLUMN  ' + @full + ' -> ' + @new;
    END
    ELSE
        PRINT 'SKIP    ' + @tbl + '.' + @col + '（目标列 ' + @new + ' 已存在，视为已执行）';

    FETCH NEXT FROM curCol INTO @tbl, @col;
END
CLOSE curCol;
DEALLOCATE curCol;

PRINT '列改名完成：' + CAST(@colCnt AS varchar(10)) + ' 列';

/* ---------- 2. 索引改名：IX_/IU_ 里的 ID 片段 ---------- */
DECLARE @idx sysname, @itbl sysname, @inew sysname;
DECLARE @idxCnt int = 0;

DECLARE curIdx CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.name, i.name
    FROM sys.indexes i
    JOIN sys.tables t ON t.object_id = i.object_id
    WHERE t.name LIKE 'IQC[_]%'
      AND i.name COLLATE Latin1_General_CS_AS LIKE '%ID%'
    ORDER BY t.name, i.name;

OPEN curIdx;
FETCH NEXT FROM curIdx INTO @itbl, @idx;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @inew = REPLACE(@idx, 'ID', 'Id');
    -- 同样要大小写敏感比较：CI 排序规则下 'IX_x_OrderID' = 'IX_x_OrderId' 为真，会导致整批跳过
    IF @inew COLLATE Latin1_General_CS_AS <> @idx COLLATE Latin1_General_CS_AS
       AND NOT EXISTS (SELECT 1 FROM sys.indexes
                       WHERE object_id = OBJECT_ID(@itbl) AND name = @inew COLLATE Latin1_General_CS_AS)
    BEGIN
        SET @full = @itbl + '.' + @idx;
        EXEC sp_rename @full, @inew, 'INDEX';
        SET @idxCnt += 1;
        PRINT 'INDEX   ' + @full + ' -> ' + @inew;
    END

    FETCH NEXT FROM curIdx INTO @itbl, @idx;
END
CLOSE curIdx;
DEALLOCATE curIdx;

PRINT '索引改名完成：' + CAST(@idxCnt AS varchar(10)) + ' 个';

COMMIT TRAN;

/* ---------- 3. 执行后核对（应为 0 行 / 0 个） ---------- */
PRINT '--- 残留大写 ID 列（应为 0 行） ---';
SELECT t.name + '.' + c.name AS RemainingColumn
FROM sys.columns c
JOIN sys.tables t ON t.object_id = c.object_id
WHERE t.name LIKE 'IQC[_]%'
  AND c.name COLLATE Latin1_General_CS_AS LIKE '%ID';

PRINT '--- 残留大写 ID 索引（应为 0 行） ---';
SELECT OBJECT_NAME(i.object_id) + '.' + i.name AS RemainingIndex
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id
WHERE t.name LIKE 'IQC[_]%'
  AND i.name COLLATE Latin1_General_CS_AS LIKE '%ID%';

PRINT '--- 关键列抽查（应各返回 1 行） ---';
SELECT t.name AS Tbl, c.name AS Col, TYPE_NAME(c.user_type_id) AS Type, c.is_identity AS IsIdentity
FROM sys.columns c
JOIN sys.tables t ON t.object_id = c.object_id
WHERE (t.name = 'IQC_InspectionOrder' AND c.name = 'Id')
   OR (t.name = 'IQC_InspectRecord'  AND c.name = 'OrderId')
   OR (t.name = 'IQC_InspectRecord'  AND c.name = 'ItemId')
   OR (t.name = 'IQC_ChangeLog'      AND c.name = 'ObjectId');
