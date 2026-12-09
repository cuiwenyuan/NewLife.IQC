using System;
using System.Collections.Generic;
using System.Text;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;

namespace NewLife.IQC.Web.Reporting;

/// <summary>报告通知内容（主题 + 纯文本正文）。</summary>
public class ReportMailContent
{
    /// <summary>主题。</summary>
    public String Subject { get; set; }

    /// <summary>正文（纯文本，便于邮件 / 企微 / 钉钉多种渠道复用）。</summary>
    public String Body { get; set; }
}

/// <summary>
/// 报告通知内容编排（B3）。主题与正文与导出文件共用 <see cref="ReportText"/> 字典，
/// 保证「文件里写的」和「消息里说的」口径一致，不会出现两套翻译。
/// </summary>
public static class ReportMailComposer
{
    /// <summary>
    /// 编排主题与正文。
    /// </summary>
    /// <param name="report">检验报告。</param>
    /// <param name="language">语言。</param>
    /// <returns>通知内容。</returns>
    public static ReportMailContent Compose(InspectionReportDto report, ReportLanguage language)
    {
        if (report == null) throw new ArgumentNullException(nameof(report));

        var subject = BuildSubject(report, language);
        var body = BuildBody(report, language);

        return new ReportMailContent { Subject = subject, Body = body };
    }

    /// <summary>主题：[IQC] 报告标题 + 单号 + 物料编码。</summary>
    /// <param name="report">检验报告。</param>
    /// <param name="language">语言。</param>
    /// <returns>主题。</returns>
    private static String BuildSubject(InspectionReportDto report, ReportLanguage language)
    {
        var parts = new List<String> { "[IQC]", ReportText.Get(language, "Title") };
        if (!String.IsNullOrWhiteSpace(report.OrderNo)) parts.Add(report.OrderNo);
        if (!String.IsNullOrWhiteSpace(report.ItemCode)) parts.Add(report.ItemCode);

        return String.Join(" ", parts);
    }

    /// <summary>正文：抬头键值 + 结论摘要，逐行「标签：值」。</summary>
    /// <param name="report">检验报告。</param>
    /// <param name="language">语言。</param>
    /// <returns>正文纯文本。</returns>
    private static String BuildBody(InspectionReportDto report, ReportLanguage language)
    {
        var colon = language == ReportLanguage.EnUS ? ": " : "：";
        var sb = new StringBuilder();

        void Line(String key, String value)
        {
            if (String.IsNullOrWhiteSpace(value)) return;
            sb.Append(ReportText.Get(language, key)).Append(colon).AppendLine(value);
        }

        Line("OrderNo", report.OrderNo);
        Line("Supplier", Join(report.SupplierCode, report.SupplierName));
        Line("Item", Join(report.ItemCode, report.ItemName));
        Line("RCNumber", report.RCNumber == null ? null : $"{report.RCNumber} / {ReportText.Get(language, "RCLineNo")} {report.RCLineNo}");
        Line("PONumber", Join(report.PONumber, report.POLineNo));
        Line("InspectCount", report.InspectCount.ToString());
        Line("Disposition", String.IsNullOrWhiteSpace(report.Disposition) ? null : ReportText.Get(language, report.Disposition));
        Line("Inspector", report.CreateUserName);

        sb.AppendLine();
        sb.AppendLine(ReportText.Format(language, "Summary",
            report.ItemCount,
            report.FailItemCount,
            String.IsNullOrWhiteSpace(report.Disposition) ? "-" : ReportText.Get(language, report.Disposition)));

        // 逐项明细在附件里，正文只给前若干条不合格项，避免消息过长
        var fails = report.Items?.FindAll(e => e.ItemResult == "Fail");
        if (fails != null && fails.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine(ReportText.Get(language, "FailItemCount") + colon);
            var max = Math.Min(fails.Count, 10);
            for (var i = 0; i < max; i++)
            {
                var item = fails[i];
                sb.Append("  - ").Append(item.InspectItemCode.IsNullOrWhiteSpace() ? item.ItemName : item.InspectItemCode);
                if (!item.ItemName.IsNullOrWhiteSpace()) sb.Append(' ').Append(item.ItemName);
                if (item.FailCount > 0) sb.Append($" ({ReportText.Get(language, "FailCount")} {item.FailCount})");
                sb.AppendLine();
            }
            if (fails.Count > max) sb.AppendLine("  ...");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>拼接编码与名称（任一为空时只出另一个）。</summary>
    /// <param name="code">编码。</param>
    /// <param name="name">名称。</param>
    /// <returns>拼接结果。</returns>
    private static String Join(String code, String name)
    {
        if (String.IsNullOrWhiteSpace(code)) return name;
        if (String.IsNullOrWhiteSpace(name)) return code;

        return $"{code} {name}";
    }
}
