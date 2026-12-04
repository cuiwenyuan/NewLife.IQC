-- ============================================================================
-- 34 · 基础数据初始化脚本（从开发库与《IQC检验模板.xls》抽离生成）
-- 生成器：tools/gen-inspect-init.sh（tools/gen-inspect-source.sql 在 SQL 端拼 INSERT 文本）
-- 数据截至 2026-12-04；范围：检验项目 34 条、方案模板 4 条、方案明细 56 行、检具台账 11 条、缺陷字典 16 条
-- 幂等：按自然键防重——检验项 InspectItemCode、方案 PlanCode、明细 (PlanCode, InspectItemCode)、
--       检具 GaugeCode、缺陷 DefectCode；重复执行全部跳过，只补缺失行。
--       明细的 PlanId 经 PlanCode 动态解析，Id 漂移无影响。冒烟测试数据（PLAN-MSMOKE%）
--       与历史软删数据已排除。
-- 审计列：INSERT 省略 Create*/Update* 8 列，落库走列 DEFAULT（Doc/09 §9.7）；
--       兼容列显式给值（Enable=1、Enabled=1、Deleted=0），见 Doc/09 §11。
-- 执行：sqlcmd -S <服务器> -E -d IQC -f 65001 -i Doc/sql/34-inspect-item-and-plan-init.sql
--   ⚠️ 必须带 -f 65001（本文件为无 BOM UTF-8，sqlcmd 15 默认 ANSI(GBK) 会静默不执行）。
--   ⚠️ Git Bash 下用相对路径（含 -o 输出路径），不要写 C:\ 开头的 Windows 绝对路径。
--   ⚠️ 先执行 35 号修复时间列 DEFAULT：若目标库由 XCode 12.4.2026.1201 自动建表，
--      CreateTime/UpdateTime 的 DEFAULT 是 ('0001-01-01')（datetime 越界毒值），本脚本
--      省略审计列走 DEFAULT 时会报 Msg 242 varchar→datetime out-of-range——
--      先跑 35-fix-datetime-defaults.sql 重建为 getdate() 再跑本脚本。
-- ============================================================================

SET XACT_ABORT ON;
BEGIN TRAN;


-- ---------------------------------------------------------------------------
-- 1. 检验项目字典 IQC_InspectItem（34 条）
-- ---------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-FUN-01')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-FUN-01', N'实装', N'Function', N'实际组装', N'None', 1, N'组装无异常', 1, 910, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-FUN-02')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-FUN-02', N'高压测试', N'Function', N'高压测试仪', N'None', 3, N'高压测试通过', 1, 920, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-FUN-03')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-FUN-03', N'扭力测试', N'Function', N'扭力计', N'None', 3, N'扭力合格', 1, 930, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-01')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-01', N'包装外观', N'Visual', N'目测', N'None', 5, N'无破损、标识清楚、正确', 1, 10, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-02')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-02', N'外形结构', N'Visual', N'目测', N'None', 5, N'与样品比较无差异', 1, 20, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-03')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-03', N'毛边，毛刺', N'Visual', N'目测', N'None', 5, N'不接受', 1, 30, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-04')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-04', N'划伤，擦伤，压伤', N'Visual', N'目测', N'None', 5, N'轻微划伤可接受', 1, 40, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-05')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-05', N'不平整，变形，翘，凹坑', N'Visual', N'目测', N'None', 5, N'不接受', 1, 50, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-06')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-06', N'霉点，发霉', N'Visual', N'目测', N'None', 5, N'不接受', 1, 60, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-07')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-07', N'脏污，油污', N'Visual', N'目测', N'None', 5, N'轻微脏污可接受', 1, 70, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-08')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-08', N'破损，开裂，断裂，缺料，多料', N'Visual', N'目测', N'None', 5, N'不接受', 1, 80, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-09')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-09', N'氧化，生锈', N'Visual', N'目测', N'None', 5, N'不接受', 1, 90, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-10')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-10', N'色差大', N'Visual', N'目测', N'None', 5, N'无明显色差', 1, 100, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-11')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-11', N'混料，错料', N'Visual', N'目测', N'None', 5, N'不接受', 1, 110, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-12')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-12', N'漏加工，少件，漏件', N'Visual', N'目测', N'None', 5, N'不接受', 1, 120, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-13')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-13', N'镀层不良', N'Visual', N'目测', N'None', 5, N'不接受', 1, 130, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-14')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-14', N'组装不到位（歪，松等）', N'Visual', N'目测', N'None', 5, N'不接受', 1, 140, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-15')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-15', N'掉漆，少漆，多漆，喷漆不良', N'Visual', N'目测', N'None', 5, N'不接受', 1, 150, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-16')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-16', N'漏电极片，端子包料', N'Visual', N'目测', N'None', 5, N'不接受', 1, 160, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-17')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-17', N'螺牙不良，漏螺牙', N'Visual', N'目测', N'None', 5, N'不接受', 1, 170, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-18')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-18', N'印字不良', N'Visual', N'目测', N'None', 5, N'不接受', 1, 180, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-VIS-19')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-VIS-19', N'与系统代码不对', N'Visual', N'目测', N'None', 5, N'不接受', 1, 190, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-30')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-30', N'长度 / 宽度', N'Dimension', N'卡尺', N'Deviation', 3, N'按图纸公差', 1, 200, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-31')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-31', N'高度', N'Dimension', N'高度尺', N'Deviation', 3, N'按图纸公差', 1, 210, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-32')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-32', N'厚度', N'Dimension', N'卡尺', N'Deviation', 3, N'按图纸公差', 1, 220, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-33')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-33', N'外径', N'Dimension', N'外径千分尺', N'Deviation', 3, N'按图纸公差', 1, 230, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-34')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-34', N'内径', N'Dimension', N'内径千分尺', N'Deviation', 3, N'按图纸公差', 1, 240, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-35')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-35', N'孔径', N'Dimension', N'塞规', N'Deviation', 3, N'按图纸公差', 1, 250, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-36')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-36', N'螺纹', N'Dimension', N'螺纹规', N'Deviation', 3, N'按图纸公差', 1, 260, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-37')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-37', N'间隙 / 平面度', N'Dimension', N'塞尺', N'Deviation', 3, N'按图纸公差', 1, 270, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-38')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-38', N'电阻', N'Dimension', N'电阻表', N'Deviation', 3, N'按图纸公差', 1, 280, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-39')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-39', N'容量', N'Dimension', N'电容表', N'Deviation', 3, N'按图纸公差', 1, 290, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-40')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-40', N'线圈 / 电感', N'Dimension', N'线圈仪', N'Deviation', 3, N'按图纸公差', 1, 300, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'IT-DIM-41')
    INSERT INTO IQC_InspectItem
        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,
         ReferenceValue, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'IT-DIM-41', N'投影检验', N'Dimension', N'投影仪', N'Deviation', 3, N'按图纸公差', 1, 310, 0, 1);

-- ---------------------------------------------------------------------------
-- 2. 检验方案模板 IQC_InspectPlan（4 条）
-- ---------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE PlanCode = N'PLAN-F152A1-DEFAULT')
    INSERT INTO IQC_InspectPlan
        (PlanCode, ItemCode, Category, Version, Status, IsDefault, Publisher, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'PLAN-F152A1-DEFAULT', NULL, N'Visual', 1, N'Freezed', 1, N'system', N'通用默认方案（来源 F152A1 进货检验模板：外观 19 项 + 性能测试 3 项；尺寸项按料号图纸另行添加）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE PlanCode = N'PLAN-F152A1-VISUAL')
    INSERT INTO IQC_InspectPlan
        (PlanCode, ItemCode, Category, Version, Status, IsDefault, Publisher, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'PLAN-F152A1-VISUAL', NULL, N'Visual', 1, N'Published', 0, N'system', N'由 26 号脚本从 PLAN-F152A1-DEFAULT 拆分', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE PlanCode = N'PLAN-F152A1-DIMENSION')
    INSERT INTO IQC_InspectPlan
        (PlanCode, ItemCode, Category, Version, Status, IsDefault, Publisher, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'PLAN-F152A1-DIMENSION', NULL, N'Dimension', 1, N'Published', 0, N'system', N'由 26 号脚本从 PLAN-F152A1-DEFAULT 拆分', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE PlanCode = N'PLAN-F152A1-FUNCTION')
    INSERT INTO IQC_InspectPlan
        (PlanCode, ItemCode, Category, Version, Status, IsDefault, Publisher, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'PLAN-F152A1-FUNCTION', NULL, N'Function', 1, N'Published', 0, N'system', N'由 26 号脚本从 PLAN-F152A1-DEFAULT 拆分', 1, 0, 0, 1);

-- ---------------------------------------------------------------------------
-- 3. 方案明细 IQC_InspectPlanLine（56 行；PlanId 按 PlanCode 动态解析）
-- ---------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-30')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-30', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'卡尺', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-31')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-31', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'高度尺', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-32')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-32', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'卡尺', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-33')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-33', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'外径千分尺', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-34')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-34', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'内径千分尺', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-35')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-35', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'塞规', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-36')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-36', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'螺纹规', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-37')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-37', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'塞尺', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-38')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-38', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'电阻表', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-39')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-39', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'电容表', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-40')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-40', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'线圈仪', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-DIM-41')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-DIM-41', N'Dimension', 0.00, 0.00, 0.00, 0.00, 0.00, N'mm', 2, 1, 1, 0, 0, 0, 1, 3, N'投影仪', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-FUN-01')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-FUN-01', N'Function', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 1, N'实际组装', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-FUN-02')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-FUN-02', N'Function', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 3, N'高压测试仪', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-FUN-03')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-FUN-03', N'Function', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 3, N'扭力计', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-01')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-01', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-02')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-02', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-03')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-03', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-04')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-04', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-05')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-05', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-06')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-06', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-07')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-07', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-08')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-08', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-09')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-09', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-10')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-10', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-11')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-11', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-12')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-12', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-13')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-13', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-14')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-14', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-15')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-15', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-16')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-16', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-17')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-17', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-18')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-18', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT' AND l.InspectItemCode = N'IT-VIS-19')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-19', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-DEFAULT';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-FUNCTION' AND l.InspectItemCode = N'IT-FUN-01')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-FUN-01', N'Function', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 1, N'实际组装', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-FUNCTION';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-FUNCTION' AND l.InspectItemCode = N'IT-FUN-02')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-FUN-02', N'Function', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 3, N'高压测试仪', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-FUNCTION';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-FUNCTION' AND l.InspectItemCode = N'IT-FUN-03')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-FUN-03', N'Function', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 3, N'扭力计', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-FUNCTION';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-01')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-01', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-02')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-02', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-03')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-03', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-04')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-04', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-05')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-05', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-06')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-06', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-07')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-07', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-08')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-08', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-09')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-09', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-10')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-10', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-11')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-11', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-12')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-12', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-13')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-13', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-14')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-14', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-15')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-15', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-16')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-16', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-17')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-17', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-18')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-18', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';
IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l
               JOIN IQC_InspectPlan p ON p.Id = l.PlanId
               WHERE p.PlanCode = N'PLAN-F152A1-VISUAL' AND l.InspectItemCode = N'IT-VIS-19')
    INSERT INTO IQC_InspectPlanLine
        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,
         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,
         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,
         Enable, SortCode, Deleted, Enabled)
    SELECT p.Id, N'IT-VIS-19', N'Visual', 0.00, 0.00, 0.00, 0.00, 0.00, NULL, 0, 1, 1, 0, 0, 0, 1, 5, N'目测', NULL, 1, 0, 0, 1
    FROM IQC_InspectPlan p WHERE p.PlanCode = N'PLAN-F152A1-VISUAL';

-- ---------------------------------------------------------------------------
-- 4. 检具台账预置 IQC_Gauge（11 条；来源《IQC检验模板.xls》F152A1 检具下拉，类型级台账）
-- ---------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-001')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-001', N'卡尺', N'卡尺', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-002')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-002', N'内径千分尺', N'内径千分尺', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-003')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-003', N'外径千分尺', N'外径千分尺', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-004')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-004', N'高度尺', N'高度尺', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-005')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-005', N'塞规', N'塞规', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-006')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-006', N'螺纹规', N'螺纹规', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-007')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-007', N'塞尺', N'塞尺', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-008')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-008', N'电容表', N'电容表', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-009')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-009', N'电阻表', N'电阻表', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-010')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-010', N'线圈仪', N'线圈仪', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'G-011')
    INSERT INTO IQC_Gauge
        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,
         Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'G-011', N'投影仪', N'投影仪', 0, N'InUse', N'IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）', 1, 0, 0, 1);

-- ---------------------------------------------------------------------------
-- 5. 缺陷类型字典 IQC_Defect（16 条；与 19 号脚本预置同源）
-- ---------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'BRK')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'BRK', N'破损/开裂', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'BURR')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'BURR', N'毛刺', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'CHIP')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'CHIP', N'缺角/崩边', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'COLOR')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'COLOR', N'色差', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'DAMP')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'DAMP', N'受潮/防潮失效', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'DEF')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'DEF', N'变形', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'DENT')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'DENT', N'压痕', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'DIM')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'DIM', N'尺寸超差', N'Dimension', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'DIRT')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'DIRT', N'脏污', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'DOC')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'DOC', N'资料/标识不符', N'Material', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'FUNC')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'FUNC', N'性能不达标', N'Function', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'MIX')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'MIX', N'混料/错料', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'PACK')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'PACK', N'包装破损/封箱异常', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'PRINT')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'PRINT', N'漏印/印刷错误', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'RUST')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'RUST', N'锈蚀', N'Visual', 1, 0, 0, 1);
IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'SCR')
    INSERT INTO IQC_Defect
        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)
    VALUES
        (N'SCR', N'划伤', N'Visual', 1, 0, 0, 1);

COMMIT TRAN;
PRINT N'34 号脚本执行完成：检验项 34 / 方案 4 / 明细 56 / 检具 11 / 缺陷 16（幂等防重，重复执行只补缺失）。';
