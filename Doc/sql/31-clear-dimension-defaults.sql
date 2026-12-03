-- =====================================================================
-- 31 · 测量（Dimension）检验项目基础数据：清旧 + 按新清单重建（2026-12-03）
-- 依据：用户拍板——「以前的清理掉，用这个新的替换掉，只要涉及到测量类的」；
--       重建模式沿用「项目名 × 检具」配对，检具按 2026-12-03 确认清单
--       （卡尺/内径千分尺/外径千分尺/高度尺/塞规/螺纹规/塞尺/电容表/电阻表/线圈仪/投影仪），
--       其中「投影仪」为新增检具，对应项目名暂定「投影检验」，可在系统内自行改名。
-- 内容：
--   1. IQC_InspectItem 软删全部 Category='Dimension' 旧检验项
--      （含 24 号预置 IT-DIM-10..20 共 11 条 + 开发库冒烟 IT-DIM-01/02）。
--   2. IQC_InspectPlanLine 软删全部方案的旧 Dimension 明细行。
--   3. 重建 12 条测量检验项（新编码段 IT-DIM-30..41）——
--      ⚠️ 不能复用 IT-DIM-10..20：IU_IQC_InspectItem_InspectItemCode 是
--      无过滤纯唯一索引，软删行仍占码，同码重建会撞唯一约束。
--   4. 把 12 条并入通用默认方案 PLAN-F152A1-DEFAULT（OrderNo 续排）。
-- 不动：
--   * 历史单据（IQC_InspectOrderItem / IQC_InspectRecord）中的 Dimension 行——
--     业务码快照弱关联，清字典不影响历史单据展示与追溯。
--   * IQC_ItemDimensionSpec（尺寸规格表）——按 ItemCode + InspectItemCode 独立维护，
--     旧规格若引用 IT-DIM-1x 编码需按新码重新导入。
--   * 公差 9 档（±0.01/±0.02/±0.03/±0.13/±0.15/±0.26/±10%/±5%/±1%）——
--     字典表无公差字段，维持前端下拉预设（utils/dimension.ts，与本清单一致）；
--     具体公差仍按料号在方案明细/尺寸规格里逐项填。
-- 检验项目重建清单（12 条，Category='Dimension'、ToleranceMode='Deviation'、抽检 3、接受标准「按图纸公差」）：
--   IT-DIM-30 长度/宽度-卡尺、31 高度-高度尺、32 厚度-卡尺、33 外径-外径千分尺、
--   34 内径-内径千分尺、35 孔径-塞规、36 螺纹-螺纹规、37 间隙/平面度-塞尺、
--   38 电阻-电阻表、39 容量-电容表、40 线圈/电感-线圈仪、41 投影检验-投影仪
-- 幂等：软删带 Deleted=0 守卫、重建 MERGE 已有编码不覆盖，可重复执行
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i 31-clear-dimension-defaults.sql
--   ⚠️ 必须带 -f 65001（无 BOM UTF-8，sqlcmd 15 默认按 GBK 读会让中文静默乱码且整批可能不执行）。
-- =====================================================================

SET XACT_ABORT ON;
BEGIN TRAN;

-- ============ 1. 软删测量检验项字典（全部 Category='Dimension'） ============
UPDATE IQC_InspectItem
   SET Deleted = 1,
       Enable = 0,
       UpdateTime = GETDATE(),
       UpdateUserName = N'migration-31'
 WHERE Category = N'Dimension' AND Deleted = 0;
PRINT '1) old dimension inspect items soft-deleted';

-- ============ 2. 软删所有方案中的旧 Dimension 明细行 ============
UPDATE i
   SET i.Deleted = 1,
       i.IsApplicable = 0,
       i.UpdateTime = GETDATE(),
       i.UpdateUserName = N'migration-31'
  FROM IQC_InspectPlanLine i
 WHERE i.Category = N'Dimension' AND i.Deleted = 0;
PRINT '2) old dimension plan lines soft-deleted';

-- ============ 3. 按新清单重建测量检验项（新编码段 IT-DIM-30..41，避开软删占码） ============
MERGE IQC_InspectItem AS t
USING (VALUES
    (N'IT-DIM-30', N'长度 / 宽度',   N'Dimension', N'卡尺',       N'Deviation', 3, N'按图纸公差', 200),
    (N'IT-DIM-31', N'高度',          N'Dimension', N'高度尺',     N'Deviation', 3, N'按图纸公差', 210),
    (N'IT-DIM-32', N'厚度',          N'Dimension', N'卡尺',       N'Deviation', 3, N'按图纸公差', 220),
    (N'IT-DIM-33', N'外径',          N'Dimension', N'外径千分尺', N'Deviation', 3, N'按图纸公差', 230),
    (N'IT-DIM-34', N'内径',          N'Dimension', N'内径千分尺', N'Deviation', 3, N'按图纸公差', 240),
    (N'IT-DIM-35', N'孔径',          N'Dimension', N'塞规',       N'Deviation', 3, N'按图纸公差', 250),
    (N'IT-DIM-36', N'螺纹',          N'Dimension', N'螺纹规',     N'Deviation', 3, N'按图纸公差', 260),
    (N'IT-DIM-37', N'间隙 / 平面度', N'Dimension', N'塞尺',       N'Deviation', 3, N'按图纸公差', 270),
    (N'IT-DIM-38', N'电阻',          N'Dimension', N'电阻表',     N'Deviation', 3, N'按图纸公差', 280),
    (N'IT-DIM-39', N'容量',          N'Dimension', N'电容表',     N'Deviation', 3, N'按图纸公差', 290),
    (N'IT-DIM-40', N'线圈 / 电感',   N'Dimension', N'线圈仪',     N'Deviation', 3, N'按图纸公差', 300),
    (N'IT-DIM-41', N'投影检验',      N'Dimension', N'投影仪',     N'Deviation', 3, N'按图纸公差', 310)
) AS s (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount, ReferenceValue, SortCode)
ON t.InspectItemCode = s.InspectItemCode
WHEN NOT MATCHED THEN
    INSERT (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
            ReferenceValue, Enable, SortCode)
    VALUES (s.InspectItemCode, s.ItemName, s.Category, s.Equipment, s.ToleranceMode, s.DefaultSampleCount,
            s.ReferenceValue, 1, s.SortCode);
PRINT '3) dimension inspect items rebuilt (IT-DIM-30..41)';

-- ============ 4. 并入通用默认方案（幂等：按「方案 + 项目编码」判重，仅计未删明细） ============
INSERT INTO IQC_InspectPlanLine
    (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
     UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
     Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment,
     ReferenceValue, OrderNo)
SELECT
    p.Id, d.InspectItemCode, d.Category, 0, 0, 0,
    0, 0, N'mm', 2, 1, 1,
    0, 0, 0, 1, d.DefaultSampleCount, d.Equipment,
    d.ReferenceValue,
    (SELECT ISNULL(MAX(i2.OrderNo), 22) FROM IQC_InspectPlanLine i2
      WHERE i2.PlanId = p.Id AND i2.Deleted = 0) + ROW_NUMBER() OVER (ORDER BY d.SortCode)
FROM IQC_InspectPlan p
CROSS JOIN IQC_InspectItem d
WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND p.Deleted = 0
  AND d.Deleted = 0 AND d.Category = N'Dimension'
  AND NOT EXISTS (
      SELECT 1 FROM IQC_InspectPlanLine i
      WHERE i.PlanId = p.Id AND i.InspectItemCode = d.InspectItemCode AND i.Deleted = 0
  );
PRINT '4) rebuilt items merged into PLAN-F152A1-DEFAULT';

COMMIT;
GO

-- ============ 5. 回查自检 ============
-- 预期：字典 Dimension 有效行 = 12（IT-DIM-30..41）；默认方案 Dimension 有效明细 = 12
SELECT InspectItemCode, ItemName, Equipment, Enable FROM IQC_InspectItem
 WHERE Category = N'Dimension' AND Deleted = 0 ORDER BY SortCode;
SELECT COUNT(*) AS DimItemsActive FROM IQC_InspectItem WHERE Category = N'Dimension' AND Deleted = 0;
SELECT COUNT(*) AS DimPlanLinesActive FROM IQC_InspectPlanLine WHERE Category = N'Dimension' AND Deleted = 0;
SELECT p.PlanCode, COUNT(*) AS ActiveLines
  FROM IQC_InspectPlanLine i
  JOIN IQC_InspectPlan p ON p.Id = i.PlanId
 WHERE i.Deleted = 0
 GROUP BY p.PlanCode;
GO
