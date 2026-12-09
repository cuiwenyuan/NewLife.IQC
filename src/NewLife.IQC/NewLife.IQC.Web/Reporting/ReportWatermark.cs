using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;

namespace NewLife.IQC.Web.Reporting;

/// <summary>
/// 报告水印内容口径（PDF / Excel 共用）。
/// </summary>
/// <remarks>
/// <para>
/// 需求（FR-05 / P2-4）要求水印含「时间 / 单号 / 件号」三要素。三要素都是**代码与时间**、
/// 不含自然语言，因此这里不做多语言处理——若哪天要加「内部资料」这类可翻译文案，
/// 再走 <see cref="ReportText"/> 的字典即可。
/// </para>
/// <para>
/// 内容拼装单独成类而**不写进两个导出器**，是因为水印一旦两种格式口径不一致（比如 PDF 有件号、
/// Excel 只有时间），对外发出的报告就出现两套溯源标识，审计时无法互认。
/// </para>
/// </remarks>
public static class ReportWatermark
{
    /// <summary>各行之间的分隔符。</summary>
    public const String Separator = "  ·  ";

    /// <summary>构造水印文本。</summary>
    /// <param name="report">结构化报告。</param>
    /// <param name="generatedAt">报告生成时间。</param>
    /// <returns>
    /// <c>Title</c> 为检验单号（可能为空串）；<c>Detail</c> 为「件号（物料编码）+ 生成时间」，
    /// 件号缺失时只留时间。缺值一律给空串而不给 null，导出器无需再判空。
    /// </returns>
    public static (String Title, String Detail) Build(InspectionReportDto report, DateTime generatedAt)
    {
        if (report == null) return (String.Empty, String.Empty);

        var detail = new List<String>(2);
        if (!report.ItemCode.IsNullOrWhiteSpace()) detail.Add(report.ItemCode.Trim());
        detail.Add(generatedAt.ToString("yyyy-MM-dd HH:mm"));

        // 单号是报告的唯一定位标识；缺失属数据异常，此时宁可不打这一行，也不打出一行空白
        var title = report.OrderNo.IsNullOrWhiteSpace() ? String.Empty : report.OrderNo.Trim();

        return (title, String.Join(Separator, detail));
    }

    /// <summary>构造单行水印文本（Excel 页眉只能放一段连续文本）。</summary>
    /// <param name="report">结构化报告。</param>
    /// <param name="generatedAt">报告生成时间。</param>
    /// <returns>非空部分以分隔符连接后的单行文本。</returns>
    public static String BuildSingleLine(InspectionReportDto report, DateTime generatedAt)
    {
        var (title, detail) = Build(report, generatedAt);
        return String.Join(Separator, new[] { title, detail }.Where(e => !e.IsNullOrEmpty()));
    }
}
