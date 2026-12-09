using System;
using System.Globalization;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;

namespace NewLife.IQC.Web.Reporting;

/// <summary>
/// 报告字段的展示格式化：判定/类别/状态的本地化映射，以及公差区间的可读表达。
/// </summary>
/// <remarks>
/// 导出器（Excel / PDF）共用本类，保证两种格式对同一份数据的**文字表达完全一致**——
/// 否则同一单号的 PDF 与 Excel 会出现口径差异，审计时说不清。
/// </remarks>
public static class ReportFormat
{
    /// <summary>判定码 → 本地化文案。</summary>
    public static String Result(ReportLanguage language, String code)
    {
        var key = code switch
        {
            InspectionJudger.Pass => "Pass",
            InspectionJudger.Fail => "Fail",
            InspectionJudger.NA => "NA",
            InspectionJudger.Pending => "Pending",
            _ => null
        };

        return key == null ? (code ?? String.Empty) : ReportText.Get(language, key);
    }

    /// <summary>类别码 → 本地化文案。</summary>
    public static String Category(ReportLanguage language, String code) => code switch
    {
        InspectionJudger.CategoryVisual => ReportText.Get(language, "CategoryVisual"),
        InspectionJudger.CategoryDimension => ReportText.Get(language, "CategoryDimension"),
        InspectionJudger.CategoryFunction => ReportText.Get(language, "CategoryFunction"),
        _ => code ?? String.Empty
    };

    /// <summary>整批处置 / 单据状态 → 本地化文案。</summary>
    public static String Disposition(ReportLanguage language, String code) => code switch
    {
        "Accept" => ReportText.Get(language, "Accept"),
        "Reject" => ReportText.Get(language, "Reject"),
        "Concession" => ReportText.Get(language, "Concession"),
        "Voided" => ReportText.Get(language, "Voided"),
        "Pending" => ReportText.Get(language, "Pending"),
        "Draft" => ReportText.Get(language, "Draft"),
        "Review" => ReportText.Get(language, "Review"),
        "Completed" => ReportText.Get(language, "Completed"),
        "InProgress" => ReportText.Get(language, "InProgress"),
        _ => code ?? String.Empty
    };

    /// <summary>抽样模式 → 本地化文案。</summary>
    public static String SampleMode(ReportLanguage language, String code) => code switch
    {
        "Unified" => ReportText.Get(language, "SampleModeUnified"),
        "Category" => ReportText.Get(language, "SampleModeCategory"),
        _ => code ?? String.Empty
    };

    /// <summary>是否关键项 → 本地化文案。</summary>
    public static String KeyItem(ReportLanguage language, Boolean isKey) => ReportText.Get(language, isKey ? "Yes" : "No");

    /// <summary>
    /// 检验项目列的显示文本：关键项且填了依据时，折行追加「依据：xxx」。
    /// </summary>
    /// <param name="language">语言。</param>
    /// <param name="item">报告单项。</param>
    /// <returns>Excel 单元格 / PDF 表格里可换行显示的文本。</returns>
    /// <remarks>
    /// 刻意不新增列：台账导出固定 19 列、PDF 表宽也已排满，加列会把打印版式挤坏；
    /// 依据本质是「关键项的补充说明」，与项目名同格最符合阅读顺序（Excel 已开自动换行，PDF 折行器也认 \n）。
    /// </remarks>
    public static String ItemName(ReportLanguage language, ReportItemDto item)
    {
        var name = item.ItemName ?? String.Empty;
        if (!item.IsKeyItem || String.IsNullOrWhiteSpace(item.Basis)) return name;

        return name + "\n" + ReportText.Format(language, "BasisLine", item.Basis.Trim());
    }

    /// <summary>
    /// 规格区间的可读表达（数值型优先按上下限与含否生成，其余回退标准值/参考值）。
    /// </summary>
    /// <param name="language">语言。</param>
    /// <param name="item">报告单项。</param>
    /// <returns>可直接打印的规格文本。</returns>
    public static String Spec(ReportLanguage language, ReportItemDto item)
    {
        if (item == null) return String.Empty;

        var unit = item.Unit ?? String.Empty;
        var lower = item.LowerLimit;
        var upper = item.UpperLimit;
        var hasLower = lower != 0m;
        var hasUpper = upper != 0m;

        if (hasLower && hasUpper)
        {
            // 0 视为「该侧未配置」，与 InspectionJudger.InTolerance 的边界规则保持一致
            var left = item.IncludeLower ? "[" : "(";
            var right = item.IncludeUpper ? "]" : ")";
            return $"{left}{Number(lower, item.DecimalPlaces)}, {Number(upper, item.DecimalPlaces)}{right}{Suffix(unit)}";
        }

        if (hasUpper) return $"≤ {Number(upper, item.DecimalPlaces)}{Suffix(unit)}";
        if (hasLower) return $"≥ {Number(lower, item.DecimalPlaces)}{Suffix(unit)}";

        // 0 视为未配置标准值（XCode 不产出可空 Decimal，快照未填即为 0）
        if (item.StdValue != 0m) return $"= {Number(item.StdValue, item.DecimalPlaces)}{Suffix(unit)}";
        if (!String.IsNullOrWhiteSpace(item.ReferenceValue)) return WithUnit(item.ReferenceValue, unit);

        return String.Empty;
    }

    /// <summary>按小数位格式化数值，避免 10.00 被写成 10。</summary>
    public static String Number(Decimal value, Int32 decimalPlaces)
    {
        var digits = decimalPlaces < 0 ? 0 : (decimalPlaces > 6 ? 6 : decimalPlaces);
        return value.ToString("F" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    /// <summary>时间格式化（本地时区，精确到分钟）。</summary>
    public static String Time(DateTime? value) => value == null || value == default ? String.Empty : value.Value.ToString("yyyy-MM-dd HH:mm");

    private static String Suffix(String unit) => String.IsNullOrWhiteSpace(unit) ? String.Empty : " " + unit;

    private static String WithUnit(String text, String unit) => String.IsNullOrWhiteSpace(unit) ? text : $"{text} {unit}";
}
