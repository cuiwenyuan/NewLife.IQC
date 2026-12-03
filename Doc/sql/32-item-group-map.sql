/*
  32-item-group-map.sql
  ----------------------------------------------------------------------------
  物料组自动归族（Doc/26 P1）：把「几千料号 × 检验项目」的外观/功能维护自动化。

  ① IQC_ItemMaster 加列 ItemGroup（LN 物料组编码，ERP tcibd001.t_citg 下发）；
  ② 新建 IQC_ItemGroupMap（物料组 → 产品族映射，一组一行）；
  ③ 唯一索引 ItemGroup；普通索引 ProductFamilyId；
  ④ 审计列带 DB 级 DEFAULT + NOT NULL（Doc/14 规范）。

  注意：主键铁律（Doc/14）——自增 Int Id 主键，ItemGroup 是业务码做唯一索引，不做主键。

  特性：幂等（OBJECT_ID / sys.indexes / sys.columns 守卫）。
  执行：sqlcmd -S . -E -d IQC -f 65001 -b -i "Doc/sql/32-item-group-map.sql"
        （无 BOM UTF-8 必须 -f 65001；Git Bash 用相对路径）
  顺序：在 18~31 全部执行之后运行。全新库由 XCode 按 Model.xml 建表，无需本脚本。
  归属动作不在本脚本做：存量料号归族走「ERP 重推物料（带 ItemGroup）+ 物料页重算归族按钮」。
  ----------------------------------------------------------------------------
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

-- ① ItemMaster 加列（幂等：sys.columns 守卫）
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('IQC_ItemMaster') AND name = 'ItemGroup')
    ALTER TABLE IQC_ItemMaster ADD ItemGroup nvarchar(50) NULL;

-- ② 新建映射表
IF OBJECT_ID('IQC_ItemGroupMap', 'U') IS NULL
BEGIN
    CREATE TABLE IQC_ItemGroupMap
    (
        Id              int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_IQC_ItemGroupMap PRIMARY KEY,
        ItemGroup       nvarchar(50)  NOT NULL,
        ProductFamilyId int           NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_ProductFamilyId DEFAULT ((0)),
        Remark          nvarchar(200) NULL,
        Enable          bit           NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_Enable DEFAULT ((1)),
        SortCode        bigint        NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_SortCode DEFAULT ((0)),
        Deleted         tinyint       NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_Deleted DEFAULT ((0)),
        Enabled         tinyint       NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_Enabled DEFAULT ((1)),
        CreateUserId    int           NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_CreateUserId DEFAULT ((0)),
        CreateUserName  nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_CreateUserName DEFAULT (N'system'),
        CreateTime      datetime      NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_CreateTime DEFAULT (getdate()),
        CreateIP        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_CreateIP DEFAULT (N''),
        UpdateUserId    int           NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_UpdateUserId DEFAULT ((0)),
        UpdateUserName  nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_UpdateUserName DEFAULT (N'system'),
        UpdateTime      datetime      NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_UpdateTime DEFAULT (getdate()),
        UpdateIP        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemGroupMap_UpdateIP DEFAULT (N'')
    );
END;

-- ③ 索引
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IU_IQC_ItemGroupMap_ItemGroup' AND object_id = OBJECT_ID('IQC_ItemGroupMap'))
    CREATE UNIQUE INDEX IU_IQC_ItemGroupMap_ItemGroup ON IQC_ItemGroupMap (ItemGroup);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_IQC_ItemGroupMap_ProductFamilyId' AND object_id = OBJECT_ID('IQC_ItemGroupMap'))
    CREATE INDEX IX_IQC_ItemGroupMap_ProductFamilyId ON IQC_ItemGroupMap (ProductFamilyId);

COMMIT;
GO

IF OBJECT_ID('IQC_ItemGroupMap', 'U') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('IQC_ItemMaster') AND name = 'ItemGroup')
    PRINT N'32 号脚本完成：IQC_ItemMaster.ItemGroup 与 IQC_ItemGroupMap 已就绪（存量归族：ERP 重推物料 + 物料页重算归族）';
ELSE
    RAISERROR(N'32 号脚本失败：列或表未就绪', 16, 1);
GO
