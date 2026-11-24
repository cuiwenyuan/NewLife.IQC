-- 2026-11-24 增量迁移：尺寸 / 测量（Dimension）基础数据 + 并入通用默认方案
-- 原则：只做 additive 数据种子，不改表结构、不删数据；幂等，可重复执行。
-- 内容：
--   1. IQC_InspectItemDict 预置 11 条常用测量项（编码 IT-DIM-10..20），「项目名称 × 检具」
--      配对来自 F152A1 模板「Dimensions / other measure items」区的检具下拉清单
--      （卡尺 / 内径千分尺 / 外径千分尺 / 高度尺 / 塞规 / 螺纹规 / 塞尺 / 电容表 / 电阻表 / 线圈仪）。
--      抽检数按模板默认 3 件；公差模式 Deviation（上下偏差按图纸逐料号在方案里填）。
--      接受标准（ReferenceValue）统一「按图纸公差」——尺寸项的判定依据是上下限，不是文字标准。
--      注意：开发库既有冒烟数据占用了 IT-DIM-01/02（外径/内径尺寸、抽检 5），本脚本从 10 号起编避免冲突。
--   2. 把这 11 条补进通用默认方案 PLAN-F152A1-DEFAULT（明细 OrderNo 续排在 23 号脚本的 1..22 之后）。
--      仍只建不绑定：物料能否用这套方案由 ItemMaster.DefaultPlanId 决定（方案绑定页）。
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i Doc/sql/24-dimension-defaults.sql
--   ⚠️ 必须带 -f 65001（无 BOM UTF-8，sqlcmd 15 默认按 GBK 读会让整批静默不执行且返回 0）。

SET XACT_ABORT ON;
BEGIN TRAN;

-- ============ 1. 常用测量项字典预置（幂等：已有编码不覆盖） ============
MERGE IQC_InspectItemDict AS t
USING (VALUES
    (N'IT-DIM-10', N'长度 / 宽度',        N'Dimension', N'卡尺',       N'Deviation', 3, N'按图纸公差', 200),
    (N'IT-DIM-11', N'高度',               N'Dimension', N'高度尺',     N'Deviation', 3, N'按图纸公差', 210),
    (N'IT-DIM-12', N'厚度',               N'Dimension', N'卡尺',       N'Deviation', 3, N'按图纸公差', 220),
    (N'IT-DIM-13', N'外径',               N'Dimension', N'外径千分尺', N'Deviation', 3, N'按图纸公差', 230),
    (N'IT-DIM-14', N'内径',               N'Dimension', N'内径千分尺', N'Deviation', 3, N'按图纸公差', 240),
    (N'IT-DIM-15', N'孔径',               N'Dimension', N'塞规',       N'Deviation', 3, N'按图纸公差', 250),
    (N'IT-DIM-16', N'螺纹',               N'Dimension', N'螺纹规',     N'Deviation', 3, N'按图纸公差', 260),
    (N'IT-DIM-17', N'间隙 / 平面度',      N'Dimension', N'塞尺',       N'Deviation', 3, N'按图纸公差', 270),
    (N'IT-DIM-18', N'电阻',               N'Dimension', N'电阻表',     N'Deviation', 3, N'按图纸公差', 280),
    (N'IT-DIM-19', N'容量',               N'Dimension', N'电容表',     N'Deviation', 3, N'按图纸公差', 290),
    (N'IT-DIM-20', N'线圈 / 电感',        N'Dimension', N'线圈仪',     N'Deviation', 3, N'按图纸公差', 300)
) AS s (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount, ReferenceValue, SortCode)
ON t.InspectItemCode = s.InspectItemCode
WHEN NOT MATCHED THEN
    INSERT (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
            ReferenceValue, Enable, SortCode)
    VALUES (s.InspectItemCode, s.ItemName, s.Category, s.Equipment, s.ToleranceMode, s.DefaultSampleCount,
            s.ReferenceValue, 1, s.SortCode);

-- ============ 2. 补进通用默认方案（幂等：按「方案 + 项目编码」判重） ============
INSERT INTO IQC_InspectPlanItem
    (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
     UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
     Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment,
     ReferenceValue, OrderNo)
SELECT
    p.Id, d.InspectItemCode, d.Category, 0, 0, 0,
    0, 0, N'mm', 2, 1, 1,
    0, 0, 0, 1, d.DefaultSampleCount, d.Equipment,
    d.ReferenceValue,
    22 + ROW_NUMBER() OVER (ORDER BY d.SortCode)
FROM IQC_InspectPlan p
CROSS JOIN IQC_InspectItemDict d
WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND p.Deleted = 0
  AND d.Deleted = 0
  AND (d.InspectItemCode LIKE N'IT-DIM-1_' OR d.InspectItemCode = N'IT-DIM-20')
  AND NOT EXISTS (
      SELECT 1 FROM IQC_InspectPlanItem i
      WHERE i.PlanId = p.Id AND i.InspectItemCode = d.InspectItemCode AND i.Deleted = 0
  );

COMMIT;

-- ============ 3. 自检（预期：Dimension 新增 11 条；默认方案明细 22 → 33） ============
SELECT COUNT(*) AS NewDimDict FROM IQC_InspectItemDict
WHERE InspectItemCode IN (N'IT-DIM-10', N'IT-DIM-11', N'IT-DIM-12', N'IT-DIM-13', N'IT-DIM-14',
                          N'IT-DIM-15', N'IT-DIM-16', N'IT-DIM-17', N'IT-DIM-18', N'IT-DIM-19', N'IT-DIM-20');

SELECT COUNT(*) AS DefaultPlanItems FROM IQC_InspectPlanItem i
JOIN IQC_InspectPlan p ON p.Id = i.PlanId
WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
