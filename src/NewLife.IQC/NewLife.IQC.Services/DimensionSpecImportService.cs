using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using NewLife;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>
/// Excel 长表导入的一行原始单元格值。Web 层只负责把单元格读成字符串，
/// 所有格式化与校验都留在本服务，便于脱离 ClosedXML 单测。
/// </summary>
public class DimensionSpecRow
{
    /// <summary>Excel 中的物理行号（含表头，从 1 开始），报错时回指给用户。</summary>
    public Int32 RowNo { get; set; }

    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>检验项目编码（必须为 Dimension 类别）。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>标准值原文。</summary>
    public String StdValue { get; set; }

    /// <summary>公差原文，如 ±0.02 或 ±5%；与「上限/下限」二选一。</summary>
    public String Tolerance { get; set; }

    /// <summary>直接给定的上限原文（非对称公差时用）。</summary>
    public String UpperLimit { get; set; }

    /// <summary>直接给定的下限原文。</summary>
    public String LowerLimit { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>小数位数原文。</summary>
    public String DecimalPlaces { get; set; }

    /// <summary>是否含上边界原文（空 = 是）。</summary>
    public String IncludeUpper { get; set; }

    /// <summary>是否含下边界原文（空 = 是）。</summary>
    public String IncludeLower { get; set; }

    /// <summary>检具（空 = 取模板）。</summary>
    public String Equipment { get; set; }

    /// <summary>接受标准/参考值（空 = 取模板）。</summary>
    public String ReferenceValue { get; set; }

    /// <summary>是否启用原文（空 = 是）。</summary>
    public String Enable { get; set; }
}

/// <summary>导入时被拒绝的一行及原因。</summary>
public class DimensionSpecImportError
{
    /// <summary>Excel 物理行号。</summary>
    public Int32 RowNo { get; set; }

    /// <summary>料号（可能为空）。</summary>
    public String ItemCode { get; set; }

    /// <summary>检验项目编码（可能为空）。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>可直接展示的拒绝原因。</summary>
    public String Message { get; set; }
}

/// <summary>导入结果：错误行非空表示整批未落库。</summary>
public class DimensionSpecImportResult
{
    /// <summary>Excel 中的数据行数（空行不计）。</summary>
    public Int32 TotalRows { get; set; }

    /// <summary>新建规格行数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>覆盖更新规格行数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>被拒绝的行；非空时整批回滚。</summary>
    public IList<DimensionSpecImportError> Errors { get; set; } = [];

    /// <summary>是否成功落库。</summary>
    public Boolean Success => Errors.Count == 0;
}

/// <summary>
/// 料号尺寸规格长表导入（Doc/14）：一行 = 一料号一测量项。
/// </summary>
/// <remarks>
/// <para><b>全有或全无</b>：任一行校验失败即整批不落库，返回全部错误行让用户一次改完再重导；
/// 避免「导一半」造成部分料号缺规格，建单时才知道。</para>
/// <para><b>幂等</b>：按 <c>(ItemCode, InspectItemCode)</c> upsert，重复导入同一份表不会产生重复行；
/// 变化写 ChangeLog，未变化的行不动。</para>
/// <para><b>公差口径</b>：与前端 <c>utils/dimension.ts</c> 的 <c>toleranceToDeviations</c> 一致——
/// 对称公差写「±0.02 / ±5%」，百分比按标准值换算后四舍五入到 4 位；非对称公差直接写上下限。</para>
/// </remarks>
public class DimensionSpecImportService
{
    #region 常量
    /// <summary>单次导入的最大数据行数（防止误选整本工作簿拖垮请求）。</summary>
    public const Int32 MaxRows = 10000;

    /// <summary>小数位数上限；判定前按它四舍五入，超过 6 位没有质量意义。</summary>
    public const Int32 MaxDecimalPlaces = 6;
    #endregion

    #region 导入
    /// <summary>
    /// 校验并导入规格长表。任一行不合法则整批不落库。
    /// </summary>
    /// <param name="rows">Excel 解析出的原始行。</param>
    /// <param name="operatorName">操作人显示名（仅用于结果描述，ChangeLog 取审计上下文）。</param>
    /// <returns>导入结果；<see cref="DimensionSpecImportResult.Errors"/> 非空表示未落库。</returns>
    /// <example>
    /// 导入是「一次校验、整批落库」：任一行不合法则整批不落，错误行由 <c>Errors</c> 逐行回报。
    /// <code>
    /// var rows = DimensionSpecExcel.Parse(stream);                       // 解析留在 Web（文件形态）
    /// var result = new DimensionSpecImportService().Import(rows, operatorName);
    /// // result.Success == false → result.Errors 里是 行号 / 料号 / 检验项目 / 原因
    /// </code>
    /// </example>
    public DimensionSpecImportResult Import(IEnumerable<DimensionSpecRow> rows, String operatorName = null)
    {
        DimensionSpecImportResult result = new();
        var list = rows?.Where(e => e != null && !String.IsNullOrWhiteSpace(e.ItemCode + e.InspectItemCode
            + e.StdValue + e.Tolerance + e.UpperLimit + e.LowerLimit)).ToList() ?? [];

        result.TotalRows = list.Count;
        if (list.Count == 0)
        {
            result.Errors.Add(new DimensionSpecImportError { RowNo = 0, Message = "Excel 中没有可导入的数据行" });
            return result;
        }
        if (list.Count > MaxRows)
        {
            result.Errors.Add(new DimensionSpecImportError { RowNo = 0, Message = $"数据行 {list.Count} 超过单次上限 {MaxRows}，请拆分后重试" });
            return result;
        }

        var parsed = Parse(list, result.Errors);
        if (result.Errors.Count > 0) return result;

        // 全有或全无：校验通过后才开事务写库 + ChangeLog
        var dal = ItemDimensionSpec.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            ChangeLogService changes = new();
            foreach (var (source, parsedRow, entity) in parsed)
            {
                if (entity.Id > 0)
                {
                    var before = ChangeLogService.Snapshot(entity, ChangeLogService.ObjectItemDimensionSpec);
                    CopyTo(entity, parsedRow);
                    entity.Update();
                    changes.Diff(ChangeLogService.ObjectItemDimensionSpec, Key(entity.ItemCode, entity.InspectItemCode), before, entity);
                    result.Updated++;
                }
                else
                {
                    CopyTo(entity, parsedRow);
                    entity.Insert();
                    changes.Write(ChangeLogService.ObjectItemDimensionSpec, Key(entity.ItemCode, entity.InspectItemCode),
                        "*", "(无)", $"Excel 导入新增（第 {source.RowNo} 行）");
                    result.Inserted++;
                }
            }
            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }

        // 规格表与方案解析走实体缓存，不清会表现为「导入成功但建单仍报缺规格」
        ItemDimensionSpec.Meta.Cache.Clear(null, true);
        return result;
    }

    /// <summary>规格行的审计键，供 ChangeLog 定位。</summary>
    public static String Key(String itemCode, String inspectItemCode) => itemCode + "|" + inspectItemCode;

    /// <summary>
    /// 复制规格的业务字段（不含 Id / 审计列）。导入与「从料号复制」共用，
    /// 保证两条路径写出的值口径一致；新增业务字段时只改这里。
    /// </summary>
    /// <param name="target">目标实体。</param>
    /// <param name="values">字段来源（可以是解析行，也可以是源规格行）。</param>
    private static void CopyValues(ItemDimensionSpec target, ParsedRow values)
    {
        target.ItemCode = values.ItemCode;
        target.InspectItemCode = values.InspectItemCode;
        target.StdValue = values.StdValue;
        target.UpperDeviation = values.UpperDeviation;
        target.LowerDeviation = values.LowerDeviation;
        target.UpperLimit = values.UpperLimit;
        target.LowerLimit = values.LowerLimit;
        target.Unit = values.Unit;
        target.DecimalPlaces = values.DecimalPlaces;
        target.IncludeUpper = values.IncludeUpper;
        target.IncludeLower = values.IncludeLower;
        target.Equipment = values.Equipment;
        target.ReferenceValue = values.ReferenceValue;
        target.Enable = values.Enable;
        // 停用行用 Enable=false 表达；Enabled 是独立启停位，导入保持启用，避免误改
        target.Enabled = 1;
        target.Deleted = 0;
    }

    /// <summary>
    /// 把一条源规格行的业务字段复制到目标料号（供「从料号复制」使用）。
    /// </summary>
    /// <param name="target">目标实体（可新建或已存在）。</param>
    /// <param name="source">源规格行。</param>
    /// <param name="targetItemCode">目标料号。</param>
    public static void CopyValues(ItemDimensionSpec target, ItemDimensionSpec source, String targetItemCode)
        => CopyValues(target, new ParsedRow
        {
            ItemCode = targetItemCode,
            InspectItemCode = source.InspectItemCode,
            StdValue = source.StdValue,
            UpperDeviation = source.UpperDeviation,
            LowerDeviation = source.LowerDeviation,
            UpperLimit = source.UpperLimit,
            LowerLimit = source.LowerLimit,
            Unit = source.Unit,
            DecimalPlaces = source.DecimalPlaces,
            IncludeUpper = source.IncludeUpper,
            IncludeLower = source.IncludeLower,
            Equipment = source.Equipment,
            ReferenceValue = source.ReferenceValue,
            Enable = source.Enable
        });

    /// <summary>把解析后的行写入实体（不含 Id / 审计列，交给拦截器与实体默认值）。</summary>
    private static void CopyTo(ItemDimensionSpec entity, ParsedRow row) => CopyValues(entity, row);
    #endregion

    #region 校验与解析
    private sealed class ParsedRow
    {
        public DimensionSpecRow Source;
        public String ItemCode;
        public String InspectItemCode;
        public Decimal StdValue;
        public Decimal UpperDeviation;
        public Decimal LowerDeviation;
        public Decimal UpperLimit;
        public Decimal LowerLimit;
        public String Unit;
        public Int32 DecimalPlaces;
        public Boolean IncludeUpper;
        public Boolean IncludeLower;
        public String Equipment;
        public String ReferenceValue;
        public Boolean Enable;
    }

    /// <summary>逐行校验并解析；错误写入 <paramref name="errors"/>，正确的返回待落库实体。</summary>
    private IList<(DimensionSpecRow Source, ParsedRow Parsed, ItemDimensionSpec Entity)> Parse(IList<DimensionSpecRow> rows, IList<DimensionSpecImportError> errors)
    {
        IList<(DimensionSpecRow, ParsedRow, ItemDimensionSpec)> result = new List<(DimensionSpecRow, ParsedRow, ItemDimensionSpec)>();
        HashSet<String> seen = new(StringComparer.OrdinalIgnoreCase);
        var items = ItemMaster.FindAll().ToDictionary(e => e.ItemCode, StringComparer.OrdinalIgnoreCase);
        var dict = InspectItem.FindAll().ToDictionary(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
        var existing = ItemDimensionSpec.FindAll().ToDictionary(
            e => Key(e.ItemCode, e.InspectItemCode), StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var itemCode = (row.ItemCode ?? String.Empty).Trim();
            var code = (row.InspectItemCode ?? String.Empty).Trim();

            if (itemCode.IsNullOrEmpty()) { Reject(errors, row, "料号不能为空"); continue; }
            if (!items.ContainsKey(itemCode)) { Reject(errors, row, $"料号 {itemCode} 不存在"); continue; }
            if (code.IsNullOrEmpty()) { Reject(errors, row, "检验项目编码不能为空"); continue; }
            if (!dict.TryGetValue(code, out var item) || item.Category != InspectPlan.CategoryDimension)
            {
                Reject(errors, row, $"检验项目 {code} 不存在或不是测量（Dimension）类别");
                continue;
            }
            if (!seen.Add(Key(itemCode, code))) { Reject(errors, row, $"同一文件内料号 {itemCode} 的项目 {code} 重复"); continue; }

            if (!TryDecimal(row.StdValue, out var std) || std < 0)
            { Reject(errors, row, $"标准值「{row.StdValue}」非法（须为非负数）"); continue; }

            var tolerance = (row.Tolerance ?? String.Empty).Trim();
            var hasDirect = !String.IsNullOrWhiteSpace(row.UpperLimit) || !String.IsNullOrWhiteSpace(row.LowerLimit);
            Decimal upper, lower, upperDev, lowerDev;

            if (!String.IsNullOrEmpty(tolerance) && hasDirect)
            {
                Reject(errors, row, "公差与「上限/下限」只能填一种"); continue;
            }
            else if (!String.IsNullOrEmpty(tolerance))
            {
                if (!TryTolerance(tolerance, std, out upperDev, out lowerDev, out var why))
                { Reject(errors, row, why); continue; }
                upper = Round4(std + upperDev);
                lower = Round4(std + lowerDev);
            }
            else
            {
                upper = 0m; lower = 0m;
                var badValue = false;
                if (!String.IsNullOrWhiteSpace(row.UpperLimit) && !TryDecimal(row.UpperLimit, out upper))
                {
                    Reject(errors, row, $"上限「{row.UpperLimit}」非法");
                    badValue = true;
                }
                if (!String.IsNullOrWhiteSpace(row.LowerLimit) && !TryDecimal(row.LowerLimit, out lower))
                {
                    Reject(errors, row, $"下限「{row.LowerLimit}」非法");
                    badValue = true;
                }
                if (badValue) continue;
                // 0 表示不设限（Doc/09 判定约定），此时偏差没有意义，写 0
                upperDev = upper == 0m || std == 0m ? 0m : Round4(upper - std);
                lowerDev = lower == 0m || std == 0m ? 0m : Round4(lower - std);
            }

            if (upper != 0m && lower != 0m && upper < lower)
            { Reject(errors, row, $"上限 {upper} 小于下限 {lower}"); continue; }

            var places = 0;
            if (!String.IsNullOrWhiteSpace(row.DecimalPlaces))
            {
                if (!Int32.TryParse(row.DecimalPlaces.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out places)
                    || places < 0 || places > MaxDecimalPlaces)
                { Reject(errors, row, $"小数位数「{row.DecimalPlaces}」非法（0~{MaxDecimalPlaces}）"); continue; }
            }
            else places = 2;

            ParsedRow parsed = new()
            {
                Source = row,
                ItemCode = itemCode,
                InspectItemCode = code,
                StdValue = std,
                UpperDeviation = upperDev,
                LowerDeviation = lowerDev,
                UpperLimit = upper,
                LowerLimit = lower,
                Unit = (row.Unit ?? String.Empty).Trim(),
                DecimalPlaces = places,
                IncludeUpper = ParseFlag(row.IncludeUpper, true),
                IncludeLower = ParseFlag(row.IncludeLower, true),
                Equipment = (row.Equipment ?? String.Empty).Trim(),
                ReferenceValue = (row.ReferenceValue ?? String.Empty).Trim(),
                Enable = ParseFlag(row.Enable, true)
            };

            existing.TryGetValue(Key(itemCode, code), out var entity);
            entity ??= new ItemDimensionSpec();
            result.Add((row, parsed, entity));
        }

        return result;
    }

    /// <summary>记录一条错误行。</summary>
    private static void Reject(IList<DimensionSpecImportError> errors, DimensionSpecRow row, String message)
        => errors.Add(new DimensionSpecImportError
        {
            RowNo = row.RowNo,
            ItemCode = row.ItemCode,
            InspectItemCode = row.InspectItemCode,
            Message = message
        });

    /// <summary>把 ±数字 或 ±数字% 解析成对称上下偏差；口径与前端 toleranceToDeviations 一致。</summary>
    public static Boolean TryTolerance(String tolerance, Decimal stdValue, out Decimal upperDev, out Decimal lowerDev, out String error)
    {
        upperDev = lowerDev = 0m;
        error = null;
        var text = (tolerance ?? String.Empty).Trim();
        if (!text.StartsWith("±", StringComparison.Ordinal))
        {
            error = $"公差「{tolerance}」格式错误，应写成 ±0.02 或 ±5%";
            return false;
        }

        var body = text[1..].Trim();
        var isPercent = body.EndsWith("%", StringComparison.Ordinal);
        if (isPercent) body = body[..^1].Trim();

        if (!Decimal.TryParse(body, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) || number < 0)
        {
            error = $"公差「{tolerance}」数值非法";
            return false;
        }
        if (isPercent && number > 100)
        {
            error = $"公差「{tolerance}」百分比不能超过 100%";
            return false;
        }

        var dev = isPercent ? Round4(stdValue * number / 100m) : Round4(number);
        upperDev = dev;
        lowerDev = -dev;
        return true;
    }

    /// <summary>四舍五入到 4 位，避免浮点尾巴进判定。</summary>
    private static Decimal Round4(Decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);

    /// <summary>null / 空 → 默认值；是/true/1 → true；否/false/0 → false。</summary>
    private static Boolean ParseFlag(String text, Boolean defaultValue)
    {
        var s = (text ?? String.Empty).Trim();
        if (s.IsNullOrEmpty()) return defaultValue;
        if (s.Equals("是", StringComparison.Ordinal) || s.Equals("true", StringComparison.OrdinalIgnoreCase)
            || s.Equals("yes", StringComparison.OrdinalIgnoreCase) || s == "1") return true;
        if (s.Equals("否", StringComparison.Ordinal) || s.Equals("false", StringComparison.OrdinalIgnoreCase)
            || s.Equals("no", StringComparison.OrdinalIgnoreCase) || s == "0") return false;
        return defaultValue;
    }

    private static Boolean TryDecimal(String text, out Decimal value)
    {
        value = 0m;
        return !String.IsNullOrWhiteSpace(text)
            && Decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }
    #endregion
}
