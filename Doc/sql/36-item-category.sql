/*
================================================================================
36 号迁移：产品分类（ItemCategory）取代产品族 / 规格族 / 物料组映射
================================================================================
依据：Doc/13 v2.0（2026-12-08 用户拍板）
变更：
  1) 新建 IQC_ItemCategory（产品分类，含三个默认模板指针）
  2) IQC_ItemMaster 新增 CategoryId / CategoryName，删除 ProductFamilyId / SpecFamilyId
  3) 删除 IQC_ProductFamily / IQC_SpecFamily / IQC_ItemGroupMap
  4) 删除对应后台菜单（含归族重算页 /Basics/FamilyRecalc）
  5) 旧族数据不迁移（用户确认），执行后全部料号为「未分类」，由检验员重配

特性：
  - 全脚本幂等（OBJECT_ID / COL_LENGTH / sys.indexes 守卫），可重复执行
  - 三张旧表先整表备份到 IQC_BAK_*_20261208，出问题可直接还原
  - 菜单按 Url 匹配删除，不硬编码 Id（开发库/生产库 Id 不一致）

执行方式：
  sqlcmd -S <服务器> -d IQC -E -f 65001 -i Doc/sql/36-item-category.sql
  执行前先停 IQC 宿主（避免 XCode 连接占用与 DDL 冲突）

部署序列：18~31 → 32/33/35 → 34 → 36
================================================================================
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

PRINT N'=== 36 号迁移开始 ===';
GO

/*------------------------------------------------------------------
  0. 备份三张旧表（幂等；只备份一次，重复执行不会覆盖首份快照）
------------------------------------------------------------------*/
IF OBJECT_ID(N'IQC_ProductFamily', N'U') IS NOT NULL
   AND OBJECT_ID(N'IQC_BAK_ProductFamily_20261208', N'U') IS NULL
BEGIN
    SELECT * INTO IQC_BAK_ProductFamily_20261208 FROM IQC_ProductFamily;
    PRINT N'已备份 IQC_ProductFamily';
END
GO

IF OBJECT_ID(N'IQC_SpecFamily', N'U') IS NOT NULL
   AND OBJECT_ID(N'IQC_BAK_SpecFamily_20261208', N'U') IS NULL
BEGIN
    SELECT * INTO IQC_BAK_SpecFamily_20261208 FROM IQC_SpecFamily;
    PRINT N'已备份 IQC_SpecFamily';
END
GO

IF OBJECT_ID(N'IQC_ItemGroupMap', N'U') IS NOT NULL
   AND OBJECT_ID(N'IQC_BAK_ItemGroupMap_20261208', N'U') IS NULL
BEGIN
    SELECT * INTO IQC_BAK_ItemGroupMap_20261208 FROM IQC_ItemGroupMap;
    PRINT N'已备份 IQC_ItemGroupMap';
END
GO

/*------------------------------------------------------------------
  1. 新建产品分类表
     列类型对齐 XCode 现有生成物：nvarchar(100) 审计、datetime 时间、
     tinyint 兼容标志、bigint 排序
------------------------------------------------------------------*/
IF OBJECT_ID(N'IQC_ItemCategory', N'U') IS NULL
BEGIN
    CREATE TABLE IQC_ItemCategory
    (
        Id                      INT             IDENTITY(1,1) NOT NULL,
        Name                    NVARCHAR(50)    NOT NULL,
        DefaultVisualPlanId     INT             NOT NULL CONSTRAINT DF_IQC_ItemCategory_VisualPlan    DEFAULT (0),
        DefaultDimensionPlanId  INT             NOT NULL CONSTRAINT DF_IQC_ItemCategory_DimensionPlan DEFAULT (0),
        DefaultFunctionPlanId   INT             NOT NULL CONSTRAINT DF_IQC_ItemCategory_FunctionPlan  DEFAULT (0),
        Remark                  NVARCHAR(200)   NULL,
        Enable                  BIT             NOT NULL CONSTRAINT DF_IQC_ItemCategory_Enable        DEFAULT (1),
        SortCode                BIGINT          NOT NULL CONSTRAINT DF_IQC_ItemCategory_SortCode      DEFAULT (0),
        Deleted                 TINYINT         NOT NULL CONSTRAINT DF_IQC_ItemCategory_Deleted       DEFAULT (0),
        Enabled                 TINYINT         NOT NULL CONSTRAINT DF_IQC_ItemCategory_Enabled       DEFAULT (0),
        CreateUserId            INT             NOT NULL CONSTRAINT DF_IQC_ItemCategory_CreateUserId  DEFAULT (0),
        CreateUserName          NVARCHAR(100)   NOT NULL CONSTRAINT DF_IQC_ItemCategory_CreateUserName DEFAULT (''),
        CreateTime              DATETIME        NOT NULL CONSTRAINT DF_IQC_ItemCategory_CreateTime    DEFAULT (getdate()),
        CreateIP                NVARCHAR(100)   NOT NULL CONSTRAINT DF_IQC_ItemCategory_CreateIP      DEFAULT (''),
        UpdateUserId            INT             NOT NULL CONSTRAINT DF_IQC_ItemCategory_UpdateUserId  DEFAULT (0),
        UpdateUserName          NVARCHAR(100)   NOT NULL CONSTRAINT DF_IQC_ItemCategory_UpdateUserName DEFAULT (''),
        UpdateTime              DATETIME        NOT NULL CONSTRAINT DF_IQC_ItemCategory_UpdateTime    DEFAULT (getdate()),
        UpdateIP                NVARCHAR(100)   NOT NULL CONSTRAINT DF_IQC_ItemCategory_UpdateIP      DEFAULT (''),
        CONSTRAINT PK_IQC_ItemCategory PRIMARY KEY CLUSTERED (Id)
    );
    PRINT N'已创建 IQC_ItemCategory';
END
GO

-- 名称即业务码：唯一索引（决策 6：不要独立编码）
IF OBJECT_ID(N'IQC_ItemCategory', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IU_IQC_ItemCategory_Name'
                     AND object_id = OBJECT_ID(N'IQC_ItemCategory'))
BEGIN
    CREATE UNIQUE INDEX IU_IQC_ItemCategory_Name ON IQC_ItemCategory (Name);
    PRINT N'已创建唯一索引 IU_IQC_ItemCategory_Name';
END
GO

/*------------------------------------------------------------------
  2. ItemMaster 新增两列
     不加 NOT NULL 约束以外的业务校验：分类允许 0 = 未分类（决策 1/8）
------------------------------------------------------------------*/
IF COL_LENGTH(N'IQC_ItemMaster', N'CategoryId') IS NULL
BEGIN
    ALTER TABLE IQC_ItemMaster
        ADD CategoryId INT NOT NULL
            CONSTRAINT DF_IQC_ItemMaster_CategoryId DEFAULT (0);
    PRINT N'已加列 IQC_ItemMaster.CategoryId';
END
GO

IF COL_LENGTH(N'IQC_ItemMaster', N'CategoryName') IS NULL
BEGIN
    ALTER TABLE IQC_ItemMaster
        ADD CategoryName NVARCHAR(50) NOT NULL
            CONSTRAINT DF_IQC_ItemMaster_CategoryName DEFAULT ('');
    PRINT N'已加列 IQC_ItemMaster.CategoryName';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_IQC_ItemMaster_CategoryId'
                 AND object_id = OBJECT_ID(N'IQC_ItemMaster'))
BEGIN
    CREATE INDEX IX_IQC_ItemMaster_CategoryId ON IQC_ItemMaster (CategoryId);
    PRINT N'已创建索引 IX_IQC_ItemMaster_CategoryId';
END
GO

/*------------------------------------------------------------------
  3. 删除 ItemMaster 的族外键列（先拆掉引用它们的索引）
------------------------------------------------------------------*/
IF COL_LENGTH(N'IQC_ItemMaster', N'ProductFamilyId') IS NOT NULL
   OR COL_LENGTH(N'IQC_ItemMaster', N'SpecFamilyId') IS NOT NULL
BEGIN
    DECLARE @dropIndex NVARCHAR(MAX) = N'';
    SELECT @dropIndex = @dropIndex + N'DROP INDEX [' + i.name + N'] ON IQC_ItemMaster;'
    FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID(N'IQC_ItemMaster')
      AND i.is_primary_key = 0
      AND c.name IN (N'ProductFamilyId', N'SpecFamilyId')
    GROUP BY i.name;

    IF @dropIndex <> N''
    BEGIN
        PRINT N'删除族列相关索引：' + @dropIndex;
        EXEC sp_executesql @dropIndex;
    END
END
GO

IF COL_LENGTH(N'IQC_ItemMaster', N'ProductFamilyId') IS NOT NULL
BEGIN
    -- 默认约束名按系统视图反查，不硬编码（XCode 命名虽稳定，但不同环境可能有历史遗留）
    DECLARE @dfProduct NVARCHAR(256) = NULL;
    SELECT @dfProduct = dc.name
    FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'IQC_ItemMaster') AND c.name = N'ProductFamilyId';

    IF @dfProduct IS NOT NULL
        EXEC(N'ALTER TABLE IQC_ItemMaster DROP CONSTRAINT [' + @dfProduct + N']');

    ALTER TABLE IQC_ItemMaster DROP COLUMN ProductFamilyId;
    PRINT N'已删除列 IQC_ItemMaster.ProductFamilyId';
END
GO

IF COL_LENGTH(N'IQC_ItemMaster', N'SpecFamilyId') IS NOT NULL
BEGIN
    DECLARE @dfSpec NVARCHAR(256) = NULL;
    SELECT @dfSpec = dc.name
    FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'IQC_ItemMaster') AND c.name = N'SpecFamilyId';

    IF @dfSpec IS NOT NULL
        EXEC(N'ALTER TABLE IQC_ItemMaster DROP CONSTRAINT [' + @dfSpec + N']');

    ALTER TABLE IQC_ItemMaster DROP COLUMN SpecFamilyId;
    PRINT N'已删除列 IQC_ItemMaster.SpecFamilyId';
END
GO

/*------------------------------------------------------------------
  4. 删除三张旧表（XCode 不建外键，可直接 DROP）
------------------------------------------------------------------*/
IF OBJECT_ID(N'IQC_ItemGroupMap', N'U') IS NOT NULL
BEGIN
    DROP TABLE IQC_ItemGroupMap;
    PRINT N'已删除表 IQC_ItemGroupMap';
END
GO

IF OBJECT_ID(N'IQC_SpecFamily', N'U') IS NOT NULL
BEGIN
    DROP TABLE IQC_SpecFamily;
    PRINT N'已删除表 IQC_SpecFamily';
END
GO

IF OBJECT_ID(N'IQC_ProductFamily', N'U') IS NOT NULL
BEGIN
    DROP TABLE IQC_ProductFamily;
    PRINT N'已删除表 IQC_ProductFamily';
END
GO

/*------------------------------------------------------------------
  5. 删除后台菜单：三个族维护页 + 归族重算页
     按 Url 匹配（不硬编码 Id）；先删子节点再删父节点，避免悬挂
------------------------------------------------------------------*/
DELETE FROM Menu
WHERE Url IN (N'/Basics/ProductFamily', N'/Basics/SpecFamily',
              N'/Basics/ItemGroupMap', N'/Basics/FamilyRecalc');
PRINT N'已删除族相关菜单，影响行数：' + CAST(@@ROWCOUNT AS NVARCHAR(10));
GO

/*------------------------------------------------------------------
  6. 校验
------------------------------------------------------------------*/
PRINT N'--- 校验 ---';
-- 期望值 = 24（原 26 张实体表 - 产品族/规格族/物料组映射 + 产品分类）
-- 排除 IQC_BAK_* 备份表，否则会多算 3 张造成误判
SELECT N'IQC 实体表总数' AS Metric, COUNT(*) AS Value
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_NAME LIKE N'IQC[_]%' AND TABLE_TYPE = 'BASE TABLE'
  AND TABLE_NAME NOT LIKE N'IQC[_]BAK[_]%';

SELECT CASE WHEN COL_LENGTH(N'IQC_ItemMaster', N'CategoryId') IS NOT NULL THEN N'OK' ELSE N'缺失' END AS CategoryId,
       CASE WHEN COL_LENGTH(N'IQC_ItemMaster', N'CategoryName') IS NOT NULL THEN N'OK' ELSE N'缺失' END AS CategoryName,
       CASE WHEN COL_LENGTH(N'IQC_ItemMaster', N'ProductFamilyId') IS NULL THEN N'已删' ELSE N'仍存在' END AS ProductFamilyId,
       CASE WHEN COL_LENGTH(N'IQC_ItemMaster', N'SpecFamilyId') IS NULL THEN N'已删' ELSE N'仍存在' END AS SpecFamilyId;

SELECT N'未分类料号数' AS Metric, COUNT(*) AS Value FROM IQC_ItemMaster WHERE CategoryId = 0;
SELECT N'残留族菜单数' AS Metric, COUNT(*) AS Value FROM Menu
WHERE Url IN (N'/Basics/ProductFamily', N'/Basics/SpecFamily',
              N'/Basics/ItemGroupMap', N'/Basics/FamilyRecalc');

PRINT N'=== 36 号迁移完成 ===';
GO
