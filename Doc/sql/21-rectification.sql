-- 2026-11-23 增量迁移：整改记录表（C-10，原因→临时措施→长期措施→下批验证）
-- 原则：只做 additive 变更，不删库、不改既有列，保留开发库数据。
-- 对应 Model.xml：Rectification（新表）+ 4 个索引（OrderID / RCNumber,RCLineNo / Status / SupplierCode）。
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i Doc/sql/21-rectification.sql
--   ⚠️ 必须带 -f 65001（输入编码 UTF-8）。本文件是无 BOM 的 UTF-8，sqlcmd 15 默认按 ANSI(GBK)
--      读文件，中文注释/字面量会被错误解码，导致整批语句静默不执行（返回 0 但什么都没做）。
--   ⚠️ 在 Git Bash 下不要写 Windows 绝对路径（如 C:\tmp\x.sql），该版 sqlcmd 会报
--      "Error occurred while opening or operating on file C:"；用相对路径或先 cd 到目录。
--
-- 与 DisposalRecord 的区别：DisposalRecord 是「这批货怎么处置」（退货/特采/挑选/返工/报废，二期预留），
-- Rectification 是「供应商为什么出问题、怎么改、下一批验没验」，两件事，不要合并。

SET XACT_ABORT ON;
BEGIN TRAN;

IF OBJECT_ID('IQC_Rectification', 'U') IS NULL
BEGIN
    CREATE TABLE IQC_Rectification
    (
        ID              int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_IQC_Rectification PRIMARY KEY,
        OrderID         int           NOT NULL,
        OrderNo         nvarchar(50)  NULL,
        RCNumber        nvarchar(50)  NULL,
        RCLineNo        int           NOT NULL CONSTRAINT DF_IQC_Rectification_RCLineNo DEFAULT ((0)),
        SupplierCode    nvarchar(50)  NULL,
        ItemCode        nvarchar(50)  NULL,
        Cause           nvarchar(500) NULL,
        InterimAction   nvarchar(500) NULL,
        LongTermAction  nvarchar(500) NULL,
        Owner           nvarchar(50)  NULL,
        DueDate         datetime      NULL,
        Status          nvarchar(20)  NULL,
        VerifyBatchNo   nvarchar(50)  NULL,
        VerifyResult    nvarchar(20)  NULL,
        VerifyDate      datetime      NULL,
        VerifyRemark    nvarchar(500) NULL,
        Enable          bit           NOT NULL CONSTRAINT DF_IQC_Rectification_Enable DEFAULT ((1)),
        SortCode        bigint        NOT NULL CONSTRAINT DF_IQC_Rectification_SortCode DEFAULT ((0)),
        Deleted         tinyint       NOT NULL CONSTRAINT DF_IQC_Rectification_Deleted DEFAULT ((0)),
        Enabled         tinyint       NOT NULL CONSTRAINT DF_IQC_Rectification_Enabled DEFAULT ((1)),
        CreateUserId    int           NOT NULL CONSTRAINT DF_IQC_Rectification_CreateUserId DEFAULT ((0)),
        CreateUserName  nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Rectification_CreateUserName DEFAULT (N'system'),
        CreateTime      datetime      NOT NULL CONSTRAINT DF_IQC_Rectification_CreateTime DEFAULT (getdate()),
        CreateIP        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Rectification_CreateIP DEFAULT (N''),
        UpdateUserId    int           NOT NULL CONSTRAINT DF_IQC_Rectification_UpdateUserId DEFAULT ((0)),
        UpdateUserName  nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Rectification_UpdateUserName DEFAULT (N'system'),
        UpdateTime      datetime      NOT NULL CONSTRAINT DF_IQC_Rectification_UpdateTime DEFAULT (getdate()),
        UpdateIP        nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Rectification_UpdateIP DEFAULT (N'')
    );

    CREATE INDEX IX_IQC_Rectification_OrderID ON IQC_Rectification (OrderID);
    CREATE INDEX IX_IQC_Rectification_RCNumber_RCLineNo ON IQC_Rectification (RCNumber, RCLineNo);
    CREATE INDEX IX_IQC_Rectification_Status ON IQC_Rectification (Status);
    CREATE INDEX IX_IQC_Rectification_SupplierCode ON IQC_Rectification (SupplierCode);
END

COMMIT;

-- 校验（应输出 1 行表 + 4 行索引）
SELECT 'table' AS Kind, name AS Name FROM sys.tables WHERE name = 'IQC_Rectification'
UNION ALL
SELECT 'index', name FROM sys.indexes WHERE object_id = OBJECT_ID('IQC_Rectification') AND name LIKE 'IX_%';
