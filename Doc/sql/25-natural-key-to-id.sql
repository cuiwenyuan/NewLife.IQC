/*
  25-natural-key-to-id.sql
  ----------------------------------------------------------------------------
  业务表主键规范统一：自然键主键 → 自增 Id 主键 + 业务码唯一索引（Doc/03 主键铁律）

  背景（2026-11-24）：业务表字段规范的铁律是「主键一律自增 Id，业务码做唯一键」
        （ItemMaster 的 Id+ItemCode 唯一索引是既有先例）。Supplier / InspectItemDict /
        DefectDict 三表最初用业务码当主键，违背规范——实测后果：Cube 后台列表页
        只为整数主键自动补排序（ReadOnlyEntityController.SearchData 里
        unique.Type.IsInt() 判断），字符串自然键翻页到第二页即报
        XCodeException: The paging algorithm requires a sort column!

  范围：3 张表（全部非自增主键业务表）
        IQC_Supplier        ：SupplierCode 主键 → Id + SupplierCode 唯一索引
        IQC_InspectItemDict ：InspectItemCode 主键 → Id + InspectItemCode 唯一索引
        IQC_DefectDict      ：DefectCode 主键 → Id + DefectCode 唯一索引

  特性：幂等（COL_LENGTH / sys.indexes 守卫，重复执行是空操作）；整体单事务。
        加 IDENTITY 列只增不改：现有行的 Id 按行序自动编号（1..n），业务码列数据不动，
        关联方（SupplierContact.SupplierCode / InspectPlanItem.InspectItemCode /
        检验单快照等）全部按业务码关联，不受影响。
        IDENTITY 种子自动接在现有行数之后，新插入不冲突。

  执行：sqlcmd -S <host> -E -d IQC -f 65001 -b -i "Doc/sql/25-natural-key-to-id.sql"
        （脚本为无 BOM UTF-8，必须 -f 65001，否则中文注释会让整批语句静默不执行）

  顺序：老库升级在 18~24 之后执行（业务码唯一索引不依赖前面脚本，但保持清单顺序）。
        全新库由 XCode 直接按 Model.xml 建表（Id 列在 Model.xml 列首），无需本脚本。

  执行后核对（三表各应返回 1 列 Id + 1 个唯一索引）：
        SELECT t.name, c.name FROM sys.columns c JOIN sys.tables t ON t.object_id=c.object_id
          WHERE c.name='Id' AND t.name IN ('IQC_Supplier','IQC_InspectItemDict','IQC_DefectDict');
        SELECT i.name FROM sys.indexes i WHERE i.is_unique_constraint=1 AND i.object_id IN
          (OBJECT_ID('IQC_Supplier'),OBJECT_ID('IQC_InspectItemDict'),OBJECT_ID('IQC_DefectDict'));
  ----------------------------------------------------------------------------
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

DECLARE @tbl sysname, @pk sysname, @sql nvarchar(400), @idx nvarchar(200);
DECLARE @cnt int = 0;

/* ---------- 通用：@tbl 删旧主键约束 → 加 Id IDENTITY → 建新主键 → 业务码唯一索引 ---------- */
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.name
    FROM sys.tables t
    WHERE t.name IN ('IQC_Supplier', 'IQC_InspectItemDict', 'IQC_DefectDict');

OPEN cur;
FETCH NEXT FROM cur INTO @tbl;
WHILE @@FETCH_STATUS = 0
BEGIN
    /* 1. 加 Id 列（守卫：已有 Id 列说明本表已迁移，整表跳过） */
    IF COL_LENGTH(@tbl, 'Id') IS NULL
    BEGIN
        -- 1a. 删旧主键约束（自然键主键，约束名按实际查询，不写死）
        SELECT @pk = kc.name
        FROM sys.key_constraints kc
        WHERE kc.parent_object_id = OBJECT_ID(@tbl) AND kc.type = 'PK';

        IF @pk IS NOT NULL
        BEGIN
            SET @sql = N'ALTER TABLE ' + QUOTENAME(@tbl) + N' DROP CONSTRAINT ' + QUOTENAME(@pk);
            EXEC (@sql);
            SET @cnt += 1;
        END;

        -- 1b. 加自增 Id 列（现有行自动按行序编号）
        SET @sql = N'ALTER TABLE ' + QUOTENAME(@tbl) + N' ADD Id INT IDENTITY(1,1) NOT NULL';
        EXEC (@sql);

        -- 1c. 建新主键
        SET @sql = N'ALTER TABLE ' + QUOTENAME(@tbl) + N' ADD CONSTRAINT PK_' + @tbl + N' PRIMARY KEY (Id)';
        EXEC (@sql);
        SET @cnt += 1;
    END;

    /* 2. 业务码唯一索引（守卫：同列唯一索引已存在则跳过；索引名遵循 IU_ 前缀约定） */
    IF @tbl = 'IQC_Supplier'        SET @idx = N'IU_IQC_Supplier_SupplierCode';
    IF @tbl = 'IQC_InspectItemDict' SET @idx = N'IU_IQC_InspectItemDict_InspectItemCode';
    IF @tbl = 'IQC_DefectDict'      SET @idx = N'IU_IQC_DefectDict_DefectCode';

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(@tbl) AND name = @idx)
    BEGIN
        SET @sql = N'CREATE UNIQUE INDEX ' + @idx + N' ON ' + QUOTENAME(@tbl) + N' ('
            + CASE @tbl
                  WHEN 'IQC_Supplier'        THEN N'SupplierCode'
                  WHEN 'IQC_InspectItemDict' THEN N'InspectItemCode'
                  WHEN 'IQC_DefectDict'      THEN N'DefectCode'
              END + N')';
        EXEC (@sql);
        SET @cnt += 1;
    END;

    FETCH NEXT FROM cur INTO @tbl;
END;
CLOSE cur;
DEALLOCATE cur;

PRINT N'migrated blocks = ' + CAST(@cnt AS nvarchar(10));

COMMIT TRAN;
