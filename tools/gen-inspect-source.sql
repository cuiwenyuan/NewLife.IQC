-- 检验项目/方案初始化脚本生成源（被 tools/gen-inspect-init.sh 以 sqlcmd -i 调用，-o 输出 UTF-8）
-- 三个结果集依序输出：检验项 INSERT 文本 -> 方案 INSERT 文本 -> 明细 INSERT 文本。
-- 字符串转义用 REPLACE(X,'''','''''')；NULL 用 CASE 置换为字面量 NULL；BIT 转 1/0；数值 RTRIM(CAST)。

-- ===== 1. 检验项目字典 =====
SELECT
      'IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem WHERE InspectItemCode = N'''
    + REPLACE(InspectItemCode, '''', '''''')
    + ''')'
    + CHAR(13) + CHAR(10)
    + '    INSERT INTO IQC_InspectItem'
    + CHAR(13) + CHAR(10)
    + '        (InspectItemCode, ItemName, Category, Equipment, ToleranceMode, DefaultSampleCount,'
    + CHAR(13) + CHAR(10)
    + '         ReferenceValue, Enable, SortCode, Deleted, Enabled)'
    + CHAR(13) + CHAR(10)
    + '    VALUES'
    + CHAR(13) + CHAR(10)
    + '        (N''' + REPLACE(InspectItemCode, '''', '''''') + ''', '
    + CASE WHEN ItemName IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(ItemName, '''', '''''') + '''' END + ', '
    + CASE WHEN Category IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(Category, '''', '''''') + '''' END + ', '
    + CASE WHEN Equipment IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(Equipment, '''', '''''') + '''' END + ', '
    + CASE WHEN ToleranceMode IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(ToleranceMode, '''', '''''') + '''' END + ', '
    + CASE WHEN DefaultSampleCount IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(DefaultSampleCount AS varchar(20)))) END + ', '
    + CASE WHEN ReferenceValue IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(ReferenceValue, '''', '''''') + '''' END + ', '
    + '1, '
    + CASE WHEN SortCode IS NULL THEN '0' ELSE LTRIM(RTRIM(CAST(SortCode AS varchar(20)))) END + ', 0, 1);'
FROM IQC_InspectItem
WHERE Deleted = 0
  -- 排除冒烟测试残留项：仅被冒烟方案（PLAN-MSMOKE%）引用、未被任何正式方案引用（2026-12-04 用户定调）
  AND NOT EXISTS (
      SELECT 1 FROM IQC_InspectPlanLine sl
      JOIN IQC_InspectPlan sp ON sp.Id = sl.PlanId
      WHERE sl.InspectItemCode = IQC_InspectItem.InspectItemCode
        AND sl.Deleted = 0 AND sp.Deleted = 0
        AND sp.PlanCode LIKE 'PLAN-MSMOKE%')
  AND EXISTS (
      SELECT 1 FROM IQC_InspectPlanLine vl
      JOIN IQC_InspectPlan vp ON vp.Id = vl.PlanId
      WHERE vl.InspectItemCode = IQC_InspectItem.InspectItemCode
        AND vl.Deleted = 0 AND vp.Deleted = 0
        AND vp.PlanCode NOT LIKE 'PLAN-MSMOKE%')
ORDER BY Id;

-- ===== 2. 检验方案模板 =====
SELECT
      'IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE PlanCode = N'''
    + REPLACE(PlanCode, '''', '''''')
    + ''')'
    + CHAR(13) + CHAR(10)
    + '    INSERT INTO IQC_InspectPlan'
    + CHAR(13) + CHAR(10)
    + '        (PlanCode, ItemCode, Category, Version, Status, IsDefault, Publisher, Remark,'
    + CHAR(13) + CHAR(10)
    + '         Enable, SortCode, Deleted, Enabled)'
    + CHAR(13) + CHAR(10)
    + '    VALUES'
    + CHAR(13) + CHAR(10)
    + '        (N''' + REPLACE(PlanCode, '''', '''''') + ''', '
    + CASE WHEN ItemCode IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(ItemCode, '''', '''''') + '''' END + ', '
    + CASE WHEN Category IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(Category, '''', '''''') + '''' END + ', '
    + CASE WHEN Version IS NULL THEN '1' ELSE LTRIM(RTRIM(CAST(Version AS varchar(20)))) END + ', '
    + CASE WHEN Status IS NULL THEN 'N''Draft''' ELSE 'N''' + REPLACE(Status, '''', '''''') + '''' END + ', '
    + CASE WHEN IsDefault = 1 THEN '1' ELSE '0' END + ', '
    + CASE WHEN Publisher IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(Publisher, '''', '''''') + '''' END + ', '
    + CASE WHEN Remark IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(Remark, '''', '''''') + '''' END + ', '
    + '1, 0, 0, 1);'
FROM IQC_InspectPlan
WHERE Deleted = 0
  AND PlanCode NOT LIKE 'PLAN-MSMOKE%'  -- 排除冒烟测试方案（2026-12-04 用户定调）
ORDER BY Id;

-- ===== 3. 方案明细（PlanId 经 PlanCode 动态解析）=====
SELECT
      'IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine l'
    + CHAR(13) + CHAR(10)
    + '               JOIN IQC_InspectPlan p ON p.Id = l.PlanId'
    + CHAR(13) + CHAR(10)
    + '               WHERE p.PlanCode = N''' + REPLACE(p.PlanCode, '''', '''''')
    + ''' AND l.InspectItemCode = N''' + REPLACE(l.InspectItemCode, '''', '''''') + ''')'
    + CHAR(13) + CHAR(10)
    + '    INSERT INTO IQC_InspectPlanLine'
    + CHAR(13) + CHAR(10)
    + '        (PlanId, InspectItemCode, Category, StdValue, UpperDeviation, LowerDeviation,'
    + CHAR(13) + CHAR(10)
    + '         UpperLimit, LowerLimit, Unit, DecimalPlaces, IncludeUpper, IncludeLower,'
    + CHAR(13) + CHAR(10)
    + '         Ac, IsKeyItem, ForbidConcession, IsApplicable, DefaultSampleCount, Equipment, Basis,'
    + CHAR(13) + CHAR(10)
    + '         Enable, SortCode, Deleted, Enabled)'
    + CHAR(13) + CHAR(10)
    + '    SELECT p.Id, N''' + REPLACE(l.InspectItemCode, '''', '''''') + ''', '
    + CASE WHEN l.Category IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(l.Category, '''', '''''') + '''' END + ', '
    + CASE WHEN l.StdValue IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(l.StdValue AS varchar(30)))) END + ', '
    + CASE WHEN l.UpperDeviation IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(l.UpperDeviation AS varchar(30)))) END + ', '
    + CASE WHEN l.LowerDeviation IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(l.LowerDeviation AS varchar(30)))) END + ', '
    + CASE WHEN l.UpperLimit IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(l.UpperLimit AS varchar(30)))) END + ', '
    + CASE WHEN l.LowerLimit IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(l.LowerLimit AS varchar(30)))) END + ', '
    + CASE WHEN l.Unit IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(l.Unit, '''', '''''') + '''' END + ', '
    + CASE WHEN l.DecimalPlaces IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(l.DecimalPlaces AS varchar(10)))) END + ', '
    + CASE WHEN l.IncludeUpper = 1 THEN '1' ELSE '0' END + ', '
    + CASE WHEN l.IncludeLower = 1 THEN '1' ELSE '0' END + ', '
    + CASE WHEN l.Ac = 1 THEN '1' ELSE '0' END + ', '
    + CASE WHEN l.IsKeyItem = 1 THEN '1' ELSE '0' END + ', '
    + CASE WHEN l.ForbidConcession = 1 THEN '1' ELSE '0' END + ', '
    + CASE WHEN l.IsApplicable = 1 THEN '1' ELSE '0' END + ', '
    + CASE WHEN l.DefaultSampleCount IS NULL THEN 'NULL' ELSE LTRIM(RTRIM(CAST(l.DefaultSampleCount AS varchar(20)))) END + ', '
    + CASE WHEN l.Equipment IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(l.Equipment, '''', '''''') + '''' END + ', '
    + CASE WHEN l.Basis IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(l.Basis, '''', '''''') + '''' END + ', '
    + '1, 0, 0, 1'
    + CHAR(13) + CHAR(10)
    + '    FROM IQC_InspectPlan p WHERE p.PlanCode = N''' + REPLACE(p.PlanCode, '''', '''''') + ''';'
FROM IQC_InspectPlanLine l
JOIN IQC_InspectPlan p ON p.Id = l.PlanId
WHERE l.Deleted = 0
  AND p.PlanCode NOT LIKE 'PLAN-MSMOKE%'  -- 排除冒烟测试方案明细（2026-12-04 用户定调）
ORDER BY p.PlanCode, l.InspectItemCode;

-- ===== 4. 检具台账预置（来源：《IQC检验模板.xls》F152A1「Dimensions / other measure items」检具下拉，2026-12-04 用户定调灌入）=====
SELECT
      'IF NOT EXISTS (SELECT 1 FROM IQC_Gauge WHERE GaugeCode = N'''
    + REPLACE(v.GaugeCode, '''', '''''')
    + ''')'
    + CHAR(13) + CHAR(10)
    + '    INSERT INTO IQC_Gauge'
    + CHAR(13) + CHAR(10)
    + '        (GaugeCode, Name, Type, CalibrationCycleMonths, Status, Remark,'
    + CHAR(13) + CHAR(10)
    + '         Enable, SortCode, Deleted, Enabled)'
    + CHAR(13) + CHAR(10)
    + '    VALUES'
    + CHAR(13) + CHAR(10)
    + '        (N''' + REPLACE(v.GaugeCode, '''', '''''') + ''', '
    + 'N''' + REPLACE(v.Name, '''', '''''') + ''', '
    + 'N''' + REPLACE(v.Name, '''', '''''') + ''', '
    + '0, N''InUse'', N''IQC检验模板.xls F152A1 检具下拉预置（类型级台账，校准信息由 QE 使用时补录）'', 1, 0, 0, 1);'
FROM (VALUES
    (N'G-001', N'卡尺'),
    (N'G-002', N'内径千分尺'),
    (N'G-003', N'外径千分尺'),
    (N'G-004', N'高度尺'),
    (N'G-005', N'塞规'),
    (N'G-006', N'螺纹规'),
    (N'G-007', N'塞尺'),
    (N'G-008', N'电容表'),
    (N'G-009', N'电阻表'),
    (N'G-010', N'线圈仪'),
    (N'G-011', N'投影仪')
) v(GaugeCode, Name);

-- ===== 5. 缺陷类型字典（与 19 号脚本预置同源，幂等防重）=====
SELECT
      'IF NOT EXISTS (SELECT 1 FROM IQC_Defect WHERE DefectCode = N'''
    + REPLACE(d.DefectCode, '''', '''''')
    + ''')'
    + CHAR(13) + CHAR(10)
    + '    INSERT INTO IQC_Defect'
    + CHAR(13) + CHAR(10)
    + '        (DefectCode, DefectName, Category, Enable, SortCode, Deleted, Enabled)'
    + CHAR(13) + CHAR(10)
    + '    VALUES'
    + CHAR(13) + CHAR(10)
    + '        (N''' + REPLACE(d.DefectCode, '''', '''''') + ''', '
    + CASE WHEN d.DefectName IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(d.DefectName, '''', '''''') + '''' END + ', '
    + CASE WHEN d.Category IS NULL THEN 'NULL' ELSE 'N''' + REPLACE(d.Category, '''', '''''') + '''' END + ', '
    + '1, 0, 0, 1);'
FROM IQC_Defect d
WHERE d.Deleted = 0
ORDER BY d.DefectCode;
