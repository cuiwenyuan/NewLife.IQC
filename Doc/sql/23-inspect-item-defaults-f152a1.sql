-- 2026-11-24 增量迁移：检验项目基础默认设置（来源《IQC检验模板.xls》F152A1 进货检验记录报告）
-- 原则：只做 additive 数据种子，不改表结构、不删数据；幂等，可重复执行。
-- 内容：
--   1. IQC_InspectItemDict 预置 19 条外观（Visual）+ 3 条性能测试（Function）检验项目；
--      「其它（可输入…）」两类占位行不预置——录入页本就支持手工添加自定义项。
--   2. 新建一张「通用默认方案」PLAN-F152A1-DEFAULT（Published、IsDefault=1）并带入以上全部项目，
--      抽检数按模板：外观 5 件、实装 1 件、高压/扭力各 3 件。
--      ★ 方案只建不绑定：IQC_ItemMaster.DefaultPlanId 仍由管理员在「方案绑定」页按料号勾选
--        （FindDefaultPublished 只认物料绑定，未绑定的物料不受影响）。
--   3. 尺寸（Dimension）类不预置：模板中该区为空行，公差/检具须按料号图纸逐项填写。
-- 字段约定：定性项（外观/性能）的「接受标准」存 ReferenceValue（与前端把 referenceValue
--           显示为参考标准/接受标准的既有用法一致）；数值判定相关列（StdValue/上下限）留空。
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i Doc/sql/23-inspect-item-defaults-f152a1.sql
--   ⚠️ 必须带 -f 65001（本文件是无 BOM 的 UTF-8，sqlcmd 15 默认按 GBK 读，中文会被错误解码
--      导致整批静默不执行且返回 0）。Git Bash 下 -i 不要传 Windows 绝对路径，先 cd 用相对路径。

SET XACT_ABORT ON;
BEGIN TRAN;

-- ============ 1. 检验项目字典预置（幂等：已存在的编码不覆盖，管理员手工改过的不回滚） ============
MERGE IQC_InspectItemDict AS t
USING (VALUES
    -- ---------------- 外观（Visual，默认抽检 5 件，检具=目测） ----------------
    (N'IT-VIS-01', N'包装外观',                       N'Visual',   N'目测', N'None', 5, N'无破损、标识清楚、正确',                     10),
    (N'IT-VIS-02', N'外形结构',                       N'Visual',   N'目测', N'None', 5, N'与样品比较无差异',                           20),
    (N'IT-VIS-03', N'毛边，毛刺',                     N'Visual',   N'目测', N'None', 5, N'不接受',                                     30),
    (N'IT-VIS-04', N'划伤，擦伤，压伤',               N'Visual',   N'目测', N'None', 5, N'轻微划伤可接受',                             40),
    (N'IT-VIS-05', N'不平整，变形，翘，凹坑',         N'Visual',   N'目测', N'None', 5, N'不接受',                                     50),
    (N'IT-VIS-06', N'霉点，发霉',                     N'Visual',   N'目测', N'None', 5, N'不接受',                                     60),
    (N'IT-VIS-07', N'脏污，油污',                     N'Visual',   N'目测', N'None', 5, N'轻微脏污可接受',                             70),
    (N'IT-VIS-08', N'破损，开裂，断裂，缺料，多料',   N'Visual',   N'目测', N'None', 5, N'不接受',                                     80),
    (N'IT-VIS-09', N'氧化，生锈',                     N'Visual',   N'目测', N'None', 5, N'不接受',                                     90),
    (N'IT-VIS-10', N'色差大',                         N'Visual',   N'目测', N'None', 5, N'无明显色差',                                100),
    (N'IT-VIS-11', N'混料，错料',                     N'Visual',   N'目测', N'None', 5, N'不接受',                                    110),
    (N'IT-VIS-12', N'漏加工，少件，漏件',             N'Visual',   N'目测', N'None', 5, N'不接受',                                    120),
    (N'IT-VIS-13', N'镀层不良',                       N'Visual',   N'目测', N'None', 5, N'不接受',                                    130),
    (N'IT-VIS-14', N'组装不到位（歪，松等）',         N'Visual',   N'目测', N'None', 5, N'不接受',                                    140),
    (N'IT-VIS-15', N'掉漆，少漆，多漆，喷漆不良',     N'Visual',   N'目测', N'None', 5, N'不接受',                                    150),
    (N'IT-VIS-16', N'漏电极片，端子包料',             N'Visual',   N'目测', N'None', 5, N'不接受',                                    160),
    (N'IT-VIS-17', N'螺牙不良，漏螺牙',               N'Visual',   N'目测', N'None', 5, N'不接受',                                    170),
    (N'IT-VIS-18', N'印字不良',                       N'Visual',   N'目测', N'None', 5, N'不接受',                                    180),
    (N'IT-VIS-19', N'与系统代码不对',                 N'Visual',   N'目测', N'None', 5, N'不接受',                                    190),
    -- ---------------- 性能测试（Function，抽检数按模板：实装 1 件、高压/扭力各 3 件） ----------------
    (N'IT-FUN-01', N'实装',                           N'Function', N'实际组装', N'None', 1, N'组装无异常',     910),
    (N'IT-FUN-02', N'高压测试',                       N'Function', N'高压测试仪', N'None', 3, N'高压测试通过', 920),
    (N'IT-FUN-03', N'扭力测试',                       N'Function', N'扭力计',   N'None', 3, N'扭力合格',      930)
) AS s (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount, ReferenceValue, SortCode)
ON t.InspectItemCode = s.InspectItemCode
WHEN NOT MATCHED THEN
    INSERT (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
            ReferenceValue, Enable, SortCode)
    VALUES (s.InspectItemCode, s.ItemName, s.Category, s.Equipment, s.ToleranceMode, s.DefaultSampleCount,
            s.ReferenceValue, 1, s.SortCode);

-- ============ 2. 通用默认方案（只建不绑定物料；幂等：按方案编码判重） ============
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE PlanCode = N'PLAN-F152A1-DEFAULT' AND Deleted = 0)
BEGIN
    INSERT INTO IQC_InspectPlan (PlanCode, ItemCode, Version, Status, IsDefault, Remark, Publisher)
    VALUES (N'PLAN-F152A1-DEFAULT', NULL, 1, N'Published', 1,
            N'通用默认方案（来源 F152A1 进货检验模板：外观 19 项 + 性能测试 3 项；尺寸项按料号图纸另行添加）',
            N'system');

    INSERT INTO IQC_InspectPlanItem
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment,
         ReferenceValue, OrderNo)
    SELECT
        p.Id, d.InspectItemCode, d.Category, 0, 0, 0,
        0, 0, NULL, 0, 1, 1,
        0, 0, 0, 1, d.DefaultSampleCount, d.Equipment,
        d.ReferenceValue, ROW_NUMBER() OVER (ORDER BY d.SortCode)
    FROM IQC_InspectPlan p
    CROSS JOIN IQC_InspectItemDict d
    WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND p.Deleted = 0
      AND (d.InspectItemCode LIKE N'IT-VIS-%' OR d.InspectItemCode LIKE N'IT-FUN-%')
      AND d.Deleted = 0;
END

COMMIT;

-- ============ 3. 自检（预期：Visual 19 / Function 3 / 方案明细 22） ============
SELECT Category, COUNT(*) AS Items FROM IQC_InspectItemDict
WHERE InspectItemCode LIKE N'IT-VIS-%' OR InspectItemCode LIKE N'IT-FUN-%'
GROUP BY Category;

SELECT COUNT(*) AS PlanItems FROM IQC_InspectPlanItem i
JOIN IQC_InspectPlan p ON p.Id = i.PlanId
WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
