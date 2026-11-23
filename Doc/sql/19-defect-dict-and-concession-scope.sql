-- 2026-11-23 增量迁移：缺陷字典 + 照片类型 + 关键项依据 + 让步边界
-- 原则：只做 additive 变更，不删库、不改既有列，保留开发库数据。
-- 对应 Model.xml：DefectDict（新表）、DefectRecord.DefectCode、DefectPhoto.PhotoType、
--                InspectOrderItem.Basis、InspectPlanItem.Basis、InspectionOrder 四个让步字段。
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i Doc/sql/19-defect-dict-and-concession-scope.sql
--   ⚠️ 必须带 -f 65001（输入编码 UTF-8）。本文件是无 BOM 的 UTF-8，sqlcmd 15 默认按 ANSI(GBK)
--      读文件，中文注释/字面量会被错误解码，导致整批语句静默不执行（返回 0 但什么都没做）。
--   ⚠️ 在 Git Bash 下不要写 Windows 绝对路径（如 C:\tmp\x.sql），该版 sqlcmd 会报
--      "Error occurred while opening or operating on file C:"；用相对路径或先 cd 到目录。

SET XACT_ABORT ON;
BEGIN TRAN;

-- 1. 不合格描述：归类型别
IF COL_LENGTH('IQC_DefectRecord', 'DefectCode') IS NULL
    ALTER TABLE IQC_DefectRecord ADD DefectCode nvarchar(100) NULL;

-- 2. 缺陷照片：照片类型（Defect/Package/Label/Batch）
IF COL_LENGTH('IQC_DefectPhoto', 'PhotoType') IS NULL
    ALTER TABLE IQC_DefectPhoto ADD PhotoType nvarchar(40) NOT NULL
        CONSTRAINT DF_IQC_DefectPhoto_PhotoType DEFAULT (N'Defect');

-- 3. 检验项依据（单据快照 + 方案项维护）
IF COL_LENGTH('IQC_InspectOrderItem', 'Basis') IS NULL
    ALTER TABLE IQC_InspectOrderItem ADD Basis nvarchar(400) NULL;

IF COL_LENGTH('IQC_InspectPlanItem', 'Basis') IS NULL
    ALTER TABLE IQC_InspectPlanItem ADD Basis nvarchar(400) NULL;

-- 4. 让步接收边界
IF COL_LENGTH('IQC_InspectionOrder', 'ConcessionScope') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD ConcessionScope nvarchar(400) NULL;

IF COL_LENGTH('IQC_InspectionOrder', 'IsolationRequired') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD IsolationRequired bit NOT NULL
        CONSTRAINT DF_IQC_InspectionOrder_IsolationRequired DEFAULT ((0));

IF COL_LENGTH('IQC_InspectionOrder', 'ExtraVerification') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD ExtraVerification nvarchar(400) NULL;

IF COL_LENGTH('IQC_InspectionOrder', 'SupplierActionRequired') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD SupplierActionRequired bit NOT NULL
        CONSTRAINT DF_IQC_InspectionOrder_SupplierActionRequired DEFAULT ((0));

-- 5. 缺陷类型字典（自然键 DefectCode）
IF OBJECT_ID('IQC_DefectDict', 'U') IS NULL
BEGIN
    CREATE TABLE IQC_DefectDict
    (
        DefectCode     nvarchar(100) NOT NULL CONSTRAINT PK_IQC_DefectDict PRIMARY KEY,
        DefectName     nvarchar(200) NOT NULL CONSTRAINT DF_IQC_DefectDict_DefectName DEFAULT (N''),
        Category       nvarchar(40)  NULL,
        Enable         bit           NOT NULL CONSTRAINT DF_IQC_DefectDict_Enable DEFAULT ((1)),
        SortCode       bigint        NOT NULL CONSTRAINT DF_IQC_DefectDict_SortCode DEFAULT ((0)),
        Deleted        tinyint       NOT NULL CONSTRAINT DF_IQC_DefectDict_Deleted DEFAULT ((0)),
        Enabled        tinyint       NOT NULL CONSTRAINT DF_IQC_DefectDict_Enabled DEFAULT ((1)),
        CreateUserId   int           NOT NULL CONSTRAINT DF_IQC_DefectDict_CreateUserId DEFAULT ((0)),
        CreateUserName nvarchar(100) NOT NULL CONSTRAINT DF_IQC_DefectDict_CreateUserName DEFAULT (N'system'),
        CreateTime     datetime      NOT NULL CONSTRAINT DF_IQC_DefectDict_CreateTime DEFAULT (getdate()),
        CreateIP       nvarchar(100) NOT NULL CONSTRAINT DF_IQC_DefectDict_CreateIP DEFAULT (N''),
        UpdateUserId   int           NOT NULL CONSTRAINT DF_IQC_DefectDict_UpdateUserId DEFAULT ((0)),
        UpdateUserName nvarchar(100) NOT NULL CONSTRAINT DF_IQC_DefectDict_UpdateUserName DEFAULT (N'system'),
        UpdateTime     datetime      NOT NULL CONSTRAINT DF_IQC_DefectDict_UpdateTime DEFAULT (getdate()),
        UpdateIP       nvarchar(100) NOT NULL CONSTRAINT DF_IQC_DefectDict_UpdateIP DEFAULT (N'')
    );
    CREATE INDEX IX_IQC_DefectDict_Category ON IQC_DefectDict (Category);
END

COMMIT;

-- 6. 预置常见缺陷类型（幂等：已存在则不覆盖名称）
MERGE IQC_DefectDict AS t
USING (VALUES
    (N'BRK',   N'破损/开裂',      N'Visual'),
    (N'DEF',   N'变形',           N'Visual'),
    (N'DIRT',  N'脏污',           N'Visual'),
    (N'RUST',  N'锈蚀',           N'Visual'),
    (N'SCR',   N'划伤',           N'Visual'),
    (N'DENT',  N'压痕',           N'Visual'),
    (N'BURR',  N'毛刺',           N'Visual'),
    (N'CHIP',  N'缺角/崩边',      N'Visual'),
    (N'COLOR', N'色差',           N'Visual'),
    (N'PRINT', N'漏印/印刷错误',  N'Visual'),
    (N'DAMP',  N'受潮/防潮失效',  N'Visual'),
    (N'PACK',  N'包装破损/封箱异常', N'Visual'),
    (N'MIX',   N'混料/错料',      N'Visual'),
    (N'DIM',   N'尺寸超差',       N'Dimension'),
    (N'FUNC',  N'性能不达标',     N'Function'),
    (N'DOC',   N'资料/标识不符',  N'Material')
) AS s (DefectCode, DefectName, Category)
ON t.DefectCode = s.DefectCode
WHEN NOT MATCHED THEN
    INSERT (DefectCode, DefectName, Category) VALUES (s.DefectCode, s.DefectName, s.Category);
