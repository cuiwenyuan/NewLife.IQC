/*
  27-item-dimension-spec.sql
  ----------------------------------------------------------------------------
  料号尺寸规格长表（Doc/14）：一行 = 一料号一测量项；测量模板只定义槽位，
  标准值/公差/上下限由本表按料号提供，缺规格时建单报错中断（不按 0 判定）。

  ① 新建 IQC_ItemDimensionSpec；
  ② 唯一索引 (ItemCode, InspectItemCode) 保证一料号一测量项一行；
  ③ 普通索引 ItemCode 支撑 FindAllByItemCode 批量取数；
  ④ 全部审计列带 DB 级 DEFAULT + NOT NULL（Doc/09 规范）。

  特性：幂等（OBJECT_ID / sys.indexes 守卫）。
  执行：sqlcmd -S . -E -d IQC -f 65001 -b -i "Doc/sql/27-item-dimension-spec.sql"
        （无 BOM UTF-8 必须 -f 65001；Git Bash 用相对路径）
  顺序：在 18~26 全部执行之后运行。全新库由 XCode 按 Model.xml 建表，无需本脚本。
  ----------------------------------------------------------------------------
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

IF OBJECT_ID('IQC_ItemDimensionSpec', 'U') IS NULL
BEGIN
    CREATE TABLE IQC_ItemDimensionSpec
    (
        Id              int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_IQC_ItemDimensionSpec PRIMARY KEY,
        ItemCode        nvarchar(50)  NOT NULL,
        InspectItemCode nvarchar(50)  NOT NULL,
        StdValue        decimal(18,4) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_StdValue DEFAULT ((0)),
        UpperDeviation  decimal(18,4) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_UpperDev DEFAULT ((0)),
        LowerDeviation  decimal(18,4) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_LowerDev DEFAULT ((0)),
        UpperLimit      decimal(18,4) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_UpperLimit DEFAULT ((0)),
        LowerLimit      decimal(18,4) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_LowerLimit DEFAULT ((0)),
        Unit            nvarchar(10)  NULL,
        DecimalPlaces   int           NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_DecimalPlaces DEFAULT ((0)),
        IncludeUpper    bit           NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_IncludeUpper DEFAULT ((0)),
        IncludeLower    bit           NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_IncludeLower DEFAULT ((0)),
        Equipment       nvarchar(50)  NULL,
        ReferenceValue  nvarchar(100) NULL,
        Enable          bit           NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_Enable DEFAULT ((1)),
        SortCode        bigint        NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_SortCode DEFAULT ((0)),
        Deleted         tinyint       NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_Deleted DEFAULT ((0)),
        Enabled         tinyint       NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_Enabled DEFAULT ((1)),
        CreateUserId    int           NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_CreateUserId DEFAULT ((0)),
        CreateUserName  nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_CreateUserName DEFAULT (N'system'),
        CreateTime      datetime      NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_CreateTime DEFAULT (getdate()),
        CreateIP        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_CreateIP DEFAULT (N''),
        UpdateUserId    int           NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_UpdateUserId DEFAULT ((0)),
        UpdateUserName  nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_UpdateUserName DEFAULT (N'system'),
        UpdateTime      datetime      NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_UpdateTime DEFAULT (getdate()),
        UpdateIP        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_ItemDimensionSpec_UpdateIP DEFAULT (N'')
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IU_IQC_ItemDimensionSpec_ItemCode_InspectItemCode' AND object_id = OBJECT_ID('IQC_ItemDimensionSpec'))
    CREATE UNIQUE INDEX IU_IQC_ItemDimensionSpec_ItemCode_InspectItemCode ON IQC_ItemDimensionSpec (ItemCode, InspectItemCode);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_IQC_ItemDimensionSpec_ItemCode' AND object_id = OBJECT_ID('IQC_ItemDimensionSpec'))
    CREATE INDEX IX_IQC_ItemDimensionSpec_ItemCode ON IQC_ItemDimensionSpec (ItemCode);

COMMIT;
GO

IF OBJECT_ID('IQC_ItemDimensionSpec', 'U') IS NOT NULL
    PRINT N'27 号脚本完成：IQC_ItemDimensionSpec 已就绪（迁移脚本 18~27 全部执行）';
ELSE
    RAISERROR(N'27 号脚本失败：IQC_ItemDimensionSpec 不存在', 16, 1);
GO
