-- 2026-11-23 增量迁移：生产批号（C-9，跨 RC 追溯同一生产批）
-- 原则：只做 additive 变更，不删库、不改既有列，保留开发库数据。
-- 对应 Model.xml：ReceiptLine.ProductionBatchNo、InspectionOrder.ProductionBatchNo
--                + InspectionOrder 上非唯一索引 IX_IQC_InspectionOrder_ProductionBatchNo（追溯查询用）。
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i Doc/sql/20-production-batch-no.sql
--   ⚠️ 必须带 -f 65001（输入编码 UTF-8）。本文件是无 BOM 的 UTF-8，sqlcmd 15 默认按 ANSI(GBK)
--      读文件，中文注释/字面量会被错误解码，导致整批语句静默不执行（返回 0 但什么都没做）。
--   ⚠️ 在 Git Bash 下不要写 Windows 绝对路径（如 C:\tmp\x.sql），该版 sqlcmd 会报
--      "Error occurred while opening or operating on file C:"；用相对路径或先 cd 到目录。
--
-- 兼容性：两列都可空。ERP 侧 API-07 / API-00 未升级、不带该字段时照常建单，
--        只是这些单没有生产批号可追溯（人工录入页仍可手填）。

SET XACT_ABORT ON;
BEGIN TRAN;

-- 1. 收货单行：ERP 随行下发的生产批号
IF COL_LENGTH('IQC_ReceiptLine', 'ProductionBatchNo') IS NULL
    ALTER TABLE IQC_ReceiptLine ADD ProductionBatchNo nvarchar(50) NULL;

-- 2. 检验单抬头：建单时从收货行快照，或人工录入时手填
IF COL_LENGTH('IQC_InspectionOrder', 'ProductionBatchNo') IS NULL
    ALTER TABLE IQC_InspectionOrder ADD ProductionBatchNo nvarchar(50) NULL;

-- 3. 追溯索引：按生产批号查「同批到的所有 RC 行 / 检验单」
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_IQC_InspectionOrder_ProductionBatchNo'
                                             AND object_id = OBJECT_ID('IQC_InspectionOrder'))
    CREATE INDEX IX_IQC_InspectionOrder_ProductionBatchNo ON IQC_InspectionOrder (ProductionBatchNo);

COMMIT TRAN;

-- 校验（应输出两行，均含 ProductionBatchNo）
SELECT t.name AS TableName, c.name AS ColumnName, ty.name AS DataType, c.max_length, c.is_nullable
FROM sys.columns c
         JOIN sys.tables t ON t.object_id = c.object_id
         JOIN sys.types ty ON ty.user_type_id = c.user_type_id
WHERE c.name = 'ProductionBatchNo'
ORDER BY t.name;
