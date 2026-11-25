/*
  26-category-plan-templates.sql
  ----------------------------------------------------------------------------
  分类模板改造（Doc/19）：外观 / 功能 / 测量三类模板独立，料号三槽位解析。

  ① 新建 IQC_ProductFamily（产品族：外观/功能默认）与 IQC_SpecFamily（规格族：测量默认）；
  ② IQC_InspectPlan 增 Category 列，原有方案按外观兼容；
  ③ 把 PLAN-F152A1-DEFAULT 的 33 条明细按类别拆成三份已发布模板（19 外观 / 11 测量 / 3 功能）；
  ④ 建默认族 FAM-DEFAULT / SPEC-DEFAULT，默认指针指向拆分出的三份模板；
  ⑤ IQC_ItemMaster 增 ProductFamilyId / SpecFamilyId + 三个模板例外指针，全部料号先归默认族；
  ⑥ 一次性 DROP 旧 DefaultPlanId 列及索引；
  ⑦ IQC_InspectionOrder 增三份模板版本快照列。

  特性：幂等（OBJECT_ID / COL_LENGTH / sys.indexes 守卫）；整体单事务。
        IDENTITY 种子从 1 开始；既有检验单快照列保持原值，历史单不受影响。

  执行：sqlcmd -S . -E -d IQC -f 65001 -b -i "Doc/sql/26-category-plan-templates.sql"
        （无 BOM UTF-8 必须 -f 65001；Git Bash 用相对路径）
  顺序：在 18~25 全部执行之后运行。全新库由 XCode 按 Model.xml 建表，无需本脚本。
  ----------------------------------------------------------------------------
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

/* ---------- ① 族表 ---------- */
IF OBJECT_ID('IQC_ProductFamily', 'U') IS NULL
BEGIN
    CREATE TABLE IQC_ProductFamily
    (
        Id                    int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_IQC_ProductFamily PRIMARY KEY,
        FamilyCode            nvarchar(50)  NOT NULL,
        FamilyName            nvarchar(100) NULL,
        DefaultVisualPlanId   int           NOT NULL CONSTRAINT DF_IQC_ProductFamily_Visual DEFAULT ((0)),
        DefaultFunctionPlanId int           NOT NULL CONSTRAINT DF_IQC_ProductFamily_Function DEFAULT ((0)),
        Remark                nvarchar(200) NULL,
        Enable                bit           NOT NULL CONSTRAINT DF_IQC_ProductFamily_Enable DEFAULT ((1)),
        SortCode              bigint        NOT NULL CONSTRAINT DF_IQC_ProductFamily_SortCode DEFAULT ((0)),
        Deleted               tinyint       NOT NULL CONSTRAINT DF_IQC_ProductFamily_Deleted DEFAULT ((0)),
        Enabled               tinyint       NOT NULL CONSTRAINT DF_IQC_ProductFamily_Enabled DEFAULT ((1)),
        CreateUserId          int           NOT NULL CONSTRAINT DF_IQC_ProductFamily_CreateUserId DEFAULT ((0)),
        CreateUserName        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ProductFamily_CreateUserName DEFAULT (N'system'),
        CreateTime            datetime      NOT NULL CONSTRAINT DF_IQC_ProductFamily_CreateTime DEFAULT (getdate()),
        CreateIP              nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ProductFamily_CreateIP DEFAULT (N''),
        UpdateUserId          int           NOT NULL CONSTRAINT DF_IQC_ProductFamily_UpdateUserId DEFAULT ((0)),
        UpdateUserName        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ProductFamily_UpdateUserName DEFAULT (N'system'),
        UpdateTime            datetime      NOT NULL CONSTRAINT DF_IQC_ProductFamily_UpdateTime DEFAULT (getdate()),
        UpdateIP              nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ProductFamily_UpdateIP DEFAULT (N'')
    );
    CREATE UNIQUE INDEX IU_IQC_ProductFamily_FamilyCode ON IQC_ProductFamily (FamilyCode);
END;

IF OBJECT_ID('IQC_SpecFamily', 'U') IS NULL
BEGIN
    CREATE TABLE IQC_SpecFamily
    (
        Id                      int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_IQC_SpecFamily PRIMARY KEY,
        FamilyCode              nvarchar(50)  NOT NULL,
        FamilyName              nvarchar(100) NULL,
        ProductFamilyId         int           NOT NULL CONSTRAINT DF_IQC_SpecFamily_ProductFamilyId DEFAULT ((0)),
        DefaultDimensionPlanId  int           NOT NULL CONSTRAINT DF_IQC_SpecFamily_Dimension DEFAULT ((0)),
        Remark                  nvarchar(200) NULL,
        Enable                  bit           NOT NULL CONSTRAINT DF_IQC_SpecFamily_Enable DEFAULT ((1)),
        SortCode                bigint        NOT NULL CONSTRAINT DF_IQC_SpecFamily_SortCode DEFAULT ((0)),
        Deleted                 tinyint       NOT NULL CONSTRAINT DF_IQC_SpecFamily_Deleted DEFAULT ((0)),
        Enabled                 tinyint       NOT NULL CONSTRAINT DF_IQC_SpecFamily_Enabled DEFAULT ((1)),
        CreateUserId            int           NOT NULL CONSTRAINT DF_IQC_SpecFamily_CreateUserId DEFAULT ((0)),
        CreateUserName          nvarchar(100) NOT NULL CONSTRAINT DF_IQC_SpecFamily_CreateUserName DEFAULT (N'system'),
        CreateTime              datetime      NOT NULL CONSTRAINT DF_IQC_SpecFamily_CreateTime DEFAULT (getdate()),
        CreateIP                nvarchar(100) NOT NULL CONSTRAINT DF_IQC_SpecFamily_CreateIP DEFAULT (N''),
        UpdateUserId            int           NOT NULL CONSTRAINT DF_IQC_SpecFamily_UpdateUserId DEFAULT ((0)),
        UpdateUserName          nvarchar(100) NOT NULL CONSTRAINT DF_IQC_SpecFamily_UpdateUserName DEFAULT (N'system'),
        UpdateTime              datetime      NOT NULL CONSTRAINT DF_IQC_SpecFamily_UpdateTime DEFAULT (getdate()),
        UpdateIP                nvarchar(100) NOT NULL CONSTRAINT DF_IQC_SpecFamily_UpdateIP DEFAULT (N'')
    );
    CREATE UNIQUE INDEX IU_IQC_SpecFamily_FamilyCode ON IQC_SpecFamily (FamilyCode);
    CREATE INDEX IX_IQC_SpecFamily_ProductFamilyId ON IQC_SpecFamily (ProductFamilyId);
END;

/* ---------- ② 方案类别列 ---------- */
IF COL_LENGTH('IQC_InspectPlan', 'Category') IS NULL
    ALTER TABLE IQC_InspectPlan ADD Category nvarchar(20) NULL;
GO   -- 新增列后必须分批：SQL Server 在同批次编译期看不到 ALTER 才加的列
UPDATE IQC_InspectPlan SET Category = N'Visual' WHERE Category IS NULL OR Category = N'';

/* ---------- ③ 拆分 F152A1 默认方案为三份分类模板 ---------- */
DECLARE @src int;
DECLARE @newId int;
DECLARE @cat nvarchar(20);
DECLARE @code nvarchar(50);

SELECT TOP 1 @src = Id FROM IQC_InspectPlan
WHERE PlanCode = 'PLAN-F152A1-DEFAULT' ORDER BY Id DESC;

IF @src IS NOT NULL AND NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE PlanCode = 'PLAN-F152A1-VISUAL')
BEGIN
    DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
        SELECT N'Visual', 'PLAN-F152A1-VISUAL'
        UNION ALL SELECT N'Dimension', 'PLAN-F152A1-DIMENSION'
        UNION ALL SELECT N'Function', 'PLAN-F152A1-FUNCTION';

    OPEN cur;
    FETCH NEXT FROM cur INTO @cat, @code;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        INSERT INTO IQC_InspectPlan
            (PlanCode, Category, ItemCode, Version, Status, IsDefault, Remark, Publisher,
             Enable, SortCode, Deleted, Enabled, CreateUserId, CreateUserName, CreateTime, CreateIP,
             UpdateUserId, UpdateUserName, UpdateTime, UpdateIP)
        SELECT @code, @cat, ItemCode, 1, 'Published', 0,
               N'由 26 号脚本从 PLAN-F152A1-DEFAULT 拆分', Publisher,
               Enable, SortCode, Deleted, Enabled, CreateUserId, CreateUserName, CreateTime, CreateIP,
               UpdateUserId, UpdateUserName, UpdateTime, UpdateIP
        FROM IQC_InspectPlan WHERE Id = @src;

        SET @newId = SCOPE_IDENTITY();

        INSERT INTO IQC_InspectPlanItem
            (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
             UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower, Ac,
             IsKeyItem, ForbidConcession, Basis, IsApplicable, DefaultSampleCount, Equipment,
             ReferenceValue, OrderNo, Enable, SortCode, Deleted, Enabled)
        SELECT @newId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
               UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower, Ac,
               IsKeyItem, ForbidConcession, Basis, IsApplicable, DefaultSampleCount, Equipment,
               ReferenceValue, OrderNo, Enable, SortCode, Deleted, Enabled
        FROM IQC_InspectPlanItem
        WHERE PlanId = @src AND Category = @cat AND IsApplicable = 1;

        FETCH NEXT FROM cur INTO @cat, @code;
    END;
    CLOSE cur;
    DEALLOCATE cur;

    -- 原混合方案只作为历史留存，不再被引用
    UPDATE IQC_InspectPlan SET Status = 'Freezed' WHERE Id = @src;
END;

/* ---------- ④ 默认族与默认指针 ---------- */
IF NOT EXISTS (SELECT 1 FROM IQC_ProductFamily WHERE FamilyCode = 'FAM-DEFAULT')
    INSERT INTO IQC_ProductFamily (FamilyCode, FamilyName, Remark)
    VALUES ('FAM-DEFAULT', N'默认产品族', N'迁移脚本 26 号建立，后续按实际产品分类调整');

IF NOT EXISTS (SELECT 1 FROM IQC_SpecFamily WHERE FamilyCode = 'SPEC-DEFAULT')
    INSERT INTO IQC_SpecFamily (FamilyCode, FamilyName, Remark)
    VALUES ('SPEC-DEFAULT', N'默认规格族', N'迁移脚本 26 号建立，后续按实际尺寸规格调整');

UPDATE IQC_ProductFamily SET
    DefaultVisualPlanId   = ISNULL((SELECT TOP 1 Id FROM IQC_InspectPlan WHERE PlanCode = 'PLAN-F152A1-VISUAL' ORDER BY Id), 0),
    DefaultFunctionPlanId = ISNULL((SELECT TOP 1 Id FROM IQC_InspectPlan WHERE PlanCode = 'PLAN-F152A1-FUNCTION' ORDER BY Id), 0)
WHERE FamilyCode = 'FAM-DEFAULT';

UPDATE IQC_SpecFamily SET
    DefaultDimensionPlanId = ISNULL((SELECT TOP 1 Id FROM IQC_InspectPlan WHERE PlanCode = 'PLAN-F152A1-DIMENSION' ORDER BY Id), 0)
WHERE FamilyCode = 'SPEC-DEFAULT';

/* ---------- ⑤ 料号新增族归属与三个例外指针 ---------- */
IF COL_LENGTH('IQC_ItemMaster', 'ProductFamilyId') IS NULL
    ALTER TABLE IQC_ItemMaster ADD ProductFamilyId int NOT NULL CONSTRAINT DF_IQC_ItemMaster_ProductFamilyId DEFAULT ((0));
IF COL_LENGTH('IQC_ItemMaster', 'SpecFamilyId') IS NULL
    ALTER TABLE IQC_ItemMaster ADD SpecFamilyId int NOT NULL CONSTRAINT DF_IQC_ItemMaster_SpecFamilyId DEFAULT ((0));
IF COL_LENGTH('IQC_ItemMaster', 'DefaultVisualPlanId') IS NULL
    ALTER TABLE IQC_ItemMaster ADD DefaultVisualPlanId int NOT NULL CONSTRAINT DF_IQC_ItemMaster_VisualPlanId DEFAULT ((0));
IF COL_LENGTH('IQC_ItemMaster', 'DefaultFunctionPlanId') IS NULL
    ALTER TABLE IQC_ItemMaster ADD DefaultFunctionPlanId int NOT NULL CONSTRAINT DF_IQC_ItemMaster_FunctionPlanId DEFAULT ((0));
IF COL_LENGTH('IQC_ItemMaster', 'DefaultDimensionPlanId') IS NULL
    ALTER TABLE IQC_ItemMaster ADD DefaultDimensionPlanId int NOT NULL CONSTRAINT DF_IQC_ItemMaster_DimensionPlanId DEFAULT ((0));
GO   -- 同上：ALTER 新增列与引用该列的 UPDATE 必须分批

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_ItemMaster') AND name = 'IX_IQC_ItemMaster_ProductFamilyId')
    CREATE INDEX IX_IQC_ItemMaster_ProductFamilyId ON IQC_ItemMaster (ProductFamilyId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_ItemMaster') AND name = 'IX_IQC_ItemMaster_SpecFamilyId')
    CREATE INDEX IX_IQC_ItemMaster_SpecFamilyId ON IQC_ItemMaster (SpecFamilyId);

UPDATE IQC_ItemMaster SET
    ProductFamilyId = ISNULL((SELECT TOP 1 Id FROM IQC_ProductFamily WHERE FamilyCode = 'FAM-DEFAULT'), 0),
    SpecFamilyId    = ISNULL((SELECT TOP 1 Id FROM IQC_SpecFamily WHERE FamilyCode = 'SPEC-DEFAULT'), 0)
WHERE ProductFamilyId = 0 OR SpecFamilyId = 0;

/* ---------- ⑥ 一次性切干净旧 DefaultPlanId ---------- */
IF COL_LENGTH('IQC_ItemMaster', 'DefaultPlanId') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_ItemMaster') AND name = 'IX_IQC_ItemMaster_DefaultPlanId')
        DROP INDEX IX_IQC_ItemMaster_DefaultPlanId ON IQC_ItemMaster;
    ALTER TABLE IQC_ItemMaster DROP COLUMN DefaultPlanId;
END;

/* ---------- ⑦ 检验单三模板版本快照 ---------- */
IF COL_LENGTH('IQC_InspectionOrder', 'VisualPlanId') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD VisualPlanId int NOT NULL CONSTRAINT DF_IQC_InspectionOrder_VisualPlanId DEFAULT ((0));
IF COL_LENGTH('IQC_InspectionOrder', 'FunctionPlanId') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD FunctionPlanId int NOT NULL CONSTRAINT DF_IQC_InspectionOrder_FunctionPlanId DEFAULT ((0));
IF COL_LENGTH('IQC_InspectionOrder', 'DimensionPlanId') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD DimensionPlanId int NOT NULL CONSTRAINT DF_IQC_InspectionOrder_DimensionPlanId DEFAULT ((0));

COMMIT;

/* 校验：三张分类模板 33 项总数、两族默认指针、旧列已消失 */
SELECT p.Category, COUNT(i.Id) AS ItemCount
FROM IQC_InspectPlan p LEFT JOIN IQC_InspectPlanItem i ON i.PlanId = p.Id
WHERE p.PlanCode LIKE 'PLAN-F152A1-%'
GROUP BY p.Category;

SELECT FamilyCode, DefaultVisualPlanId, DefaultFunctionPlanId FROM IQC_ProductFamily;
SELECT FamilyCode, DefaultDimensionPlanId FROM IQC_SpecFamily;
SELECT CASE WHEN COL_LENGTH('IQC_ItemMaster', 'DefaultPlanId') IS NULL THEN N'DefaultPlanId 已清除' ELSE N'DefaultPlanId 仍存在' END AS Result;
