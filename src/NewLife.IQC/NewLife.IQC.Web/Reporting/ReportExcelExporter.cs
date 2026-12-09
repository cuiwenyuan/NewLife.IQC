using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;

namespace NewLife.IQC.Web.Reporting;

/// <summary>
/// 检验报告 Excel 导出器（ClosedXML，MIT 许可）。
/// </summary>
/// <remarks>
/// 版式：标题 → 抬头信息（两列键值对）→ 检验项表格 → 整批结论与签核。
/// 表格列固定 12 列，与 PDF 导出器列序一致，便于同一报告两种格式对照审阅。
/// </remarks>
public static class ReportExcelExporter
{
    private static readonly String[] _headers =
    [
        "ItemNo", "InspectItemCode", "ItemName", "Category", "Spec", "Equipment",
        "SampleCount", "FailCount", "Ac", "Result", "KeyItem"
    ];

    /// <summary>生成 xlsx 字节流。</summary>
    /// <param name="report">结构化报告。</param>
    /// <param name="language">输出语言。</param>
    /// <param name="generatedAt">报告生成时间；不传取当前时间（单测需要固定水印与页脚时间）。</param>
    /// <returns>xlsx 文件字节。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="report"/> 为 null。</exception>
    public static Byte[] Build(InspectionReportDto report, ReportLanguage language, DateTime? generatedAt = null)
    {
        if (report == null) throw new ArgumentNullException(nameof(report));

        var now = generatedAt ?? DateTime.Now;

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SafeSheetName(ReportText.Get(language, "Title")));

        var row = 1;
        DrawTitle(sheet, ref row, report, language);
        DrawHeader(sheet, ref row, report, language);

        // 记录表头行号：冻结窗格要停在表头下方，否则滚动时抬头也跟着走
        var headerRow = row;
        DrawItems(sheet, ref row, report, language);
        DrawFooter(sheet, ref row, report, language, now);

        sheet.Columns().AdjustToContents(8, 48);
        // 调整后再压回可打印宽度：项目名与规格列允许换行，其余列窄一些
        sheet.Column(3).Width = 26;
        sheet.Column(5).Width = 30;
        sheet.SheetView.FreezeRows(headerRow);

        // 水印走页眉而**不写进单元格**：写单元格会污染数据区（被筛选、复制、Ctrl+A 选中），
        // 而页眉在每一张打印页上自动重复，正好满足「每页都有水印」。
        var watermark = ReportWatermark.BuildSingleLine(report, now);
        if (!watermark.IsNullOrEmpty()) sheet.PageSetup.Header.Center.AddText(watermark);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static void DrawTitle(IXLWorksheet sheet, ref Int32 row, InspectionReportDto report, ReportLanguage language)
    {
        var lastCol = _headers.Length;
        sheet.Cell(row, 1).Value = ReportText.Get(language, "Title") + "  " + (report.OrderNo ?? String.Empty);
        var title = sheet.Range(row, 1, row, lastCol);
        title.Merge();
        title.Style.Font.SetBold().Font.SetFontSize(16);
        title.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        title.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
        sheet.Row(row).Height = 26;
        row += 2;
    }

    private static void DrawHeader(IXLWorksheet sheet, ref Int32 row, InspectionReportDto report, ReportLanguage language)
    {
        // 抬头信息两两成对：左标签/左值/右标签/右值，共 6 行
        var pairs = new List<(String Key, String Value)>
        {
            ("OrderNo", report.OrderNo),
            ("RCNumber", $"{report.RCNumber} / {report.RCLineNo}"),
            ("PONumber", $"{report.PONumber} / {report.POLineNo}"),
            ("SequenceNo", report.SequenceNo.ToString()),
            ("InspectCount", report.InspectCount.ToString()),
            ("OriginalOrderNo", report.OriginalOrderNo),
            ("Item", $"{report.ItemCode} {report.ItemName}".Trim()),
            ("Supplier", $"{report.SupplierCode} {report.SupplierName}".Trim()),
            ("SampleMode", ReportFormat.SampleMode(language, report.SampleMode)),
            ("SampleCounts", $"{ReportText.Get(language, "CategoryVisual")} {report.SampleCountVisual} / " +
                            $"{ReportText.Get(language, "CategoryDimension")} {report.SampleCountDimension} / " +
                            $"{ReportText.Get(language, "CategoryFunction")} {report.SampleCountFunction}"),
            ("Inspector", report.CreateUserName),
            ("PlanVersion", report.PlanVersion.ToString()),
            ("Status", ReportFormat.Disposition(language, report.Status)),
            ("Disposition", ReportFormat.Disposition(language, report.Disposition)),
            ("Approver", report.DispositionApprover),
            ("ApproveDate", ReportFormat.Time(report.DispositionDate)),
            ("SubmitTime", ReportFormat.Time(report.SubmitTime)),
            ("CreateTime", ReportFormat.Time(report.CreateTime))
        };

        // 每行放两对；总列数 11 → 左(1-2) 右(5-6) 余下留白
        for (var i = 0; i < pairs.Count; i += 2)
        {
            WritePair(sheet, row, 1, pairs[i].Key, pairs[i].Value, language);
            if (i + 1 < pairs.Count) WritePair(sheet, row, 5, pairs[i + 1].Key, pairs[i + 1].Value, language);
            row++;
        }

        row++;
    }

    private static void WritePair(IXLWorksheet sheet, Int32 row, Int32 col, String key, String value, ReportLanguage language)
    {
        var label = sheet.Cell(row, col);
        label.Value = ReportText.Get(language, key) + "：";
        label.Style.Font.SetBold();
        label.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);

        var target = sheet.Range(row, col + 1, row, col + 2);
        target.Merge();
        target.Value = value ?? String.Empty;
    }

    private static void DrawItems(IXLWorksheet sheet, ref Int32 row, InspectionReportDto report, ReportLanguage language)
    {
        for (var i = 0; i < _headers.Length; i++)
        {
            var cell = sheet.Cell(row, i + 1);
            cell.Value = ReportText.Get(language, _headers[i]);
            cell.Style.Font.SetBold();
            cell.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            cell.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            cell.Style.Alignment.SetWrapText(true);
            cell.Style.Fill.SetBackgroundColor(XLColor.FromArgb(0xEF, 0xEF, 0xEF));
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }
        row++;

        var items = report.Items ?? new List<ReportItemDto>();
        if (items.Count == 0)
        {
            var empty = sheet.Range(row, 1, row, _headers.Length);
            empty.Merge();
            empty.Value = ReportText.Get(language, "NoItems");
            empty.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            row++;
        }
        else
        {
            var no = 1;
            foreach (var item in items)
            {
                var line = row;
                sheet.Cell(line, 1).Value = no++;
                sheet.Cell(line, 2).Value = item.InspectItemCode;
                // 项目名单元格：关键项带依据时折行显示（不新增列，保持台账与报告列数稳定）
                sheet.Cell(line, 3).Value = ReportFormat.ItemName(language, item);
                sheet.Cell(line, 4).Value = ReportFormat.Category(language, item.Category);
                sheet.Cell(line, 5).Value = ReportFormat.Spec(language, item);
                sheet.Cell(line, 6).Value = item.Equipment;
                sheet.Cell(line, 7).Value = item.SampleCount;
                sheet.Cell(line, 8).Value = item.FailCount;
                sheet.Cell(line, 9).Value = item.Ac;
                sheet.Cell(line, 10).Value = ReportFormat.Result(language, item.ItemResult);
                sheet.Cell(line, 11).Value = ReportFormat.KeyItem(language, item.IsKeyItem);

                for (var c = 1; c <= _headers.Length; c++)
                {
                    var cell = sheet.Cell(line, c);
                    cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    cell.Style.Alignment.SetWrapText(true);
                    cell.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
                    if (c >= 7 && c <= 9) cell.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                }

                // 不合格项整行标红，便于打印后一眼定位
                if (item.ItemResult == NewLife.IQC.Services.InspectionJudger.Fail)
                    sheet.Range(line, 1, line, _headers.Length).Style.Font.SetFontColor(XLColor.FromArgb(0xC0, 0x00, 0x00));

                row++;
            }
        }

        row++;
    }

    private static void DrawFooter(IXLWorksheet sheet, ref Int32 row, InspectionReportDto report, ReportLanguage language, DateTime generatedAt)
    {
        var summary = ReportText.Format(language, "Summary", report.ItemCount, report.FailItemCount,
            ReportFormat.Disposition(language, report.Disposition));
        var cell = sheet.Range(row, 1, row, _headers.Length);
        cell.Merge();
        cell.Value = summary;
        cell.Style.Font.SetBold();
        cell.Style.Alignment.SetWrapText(true);
        row += 2;

        sheet.Cell(row, 1).Value = ReportText.Get(language, "GeneratedAt") + "：" + generatedAt.ToString("yyyy-MM-dd HH:mm");
        row += 2;

        // 签核区：编制 / 批准，留出手写空间
        sheet.Cell(row, 1).Value = ReportText.Get(language, "PreparedBy") + "：";
        sheet.Cell(row, 3).Value = report.CreateUserName;
        sheet.Cell(row, 7).Value = ReportText.Get(language, "ApprovedBy") + "：";
        sheet.Cell(row, 9).Value = report.DispositionApprover;
    }

    private static String SafeSheetName(String name)
    {
        // Excel 工作表名限制：≤31 字符，且不能含 : \ / ? * [ ]
        if (String.IsNullOrWhiteSpace(name)) return "Report";

        var chars = name.Where(c => c != ':' && c != '\\' && c != '/' && c != '?' && c != '*' && c != '[' && c != ']').ToArray();
        var clean = new String(chars);
        return clean.Length > 31 ? clean.Substring(0, 31) : clean;
    }
}
