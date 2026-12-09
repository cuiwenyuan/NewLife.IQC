using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace NewLife.IQC.Web.Reporting;

/// <summary>
/// 检验报告 PDF 导出器（PDFsharp，MIT 许可）。
/// </summary>
/// <remarks>
/// <para>
/// 手写坐标排版：报告结构固定（抬头键值 + 11 列表格 + 结论签核），用坐标布局比引入 HTML 渲染引擎更可控，
/// 且避免 PDF 生成能力被 AGPL（iText）或收入门槛（QuestPDF 2026 起的商业许可）绑定。
/// </para>
/// <para>
/// 列宽与 Excel 导出器列序一一对应；两种格式共用 <see cref="ReportFormat"/>，保证文字口径一致。
/// </para>
/// </remarks>
public static class ReportPdfExporter
{
    private const Double PageWidth = 595.28;   // A4 纵向，单位 pt
    private const Double PageHeight = 841.89;
    private const Double MarginX = 36;
    private const Double MarginY = 36;
    private const Double FooterHeight = 28;
    private const Double LineHeight = 12.5;
    private const Double CellPadding = 3;
    private const Double BodySize = 9;
    private const Double SmallSize = 8;

    /// <summary>水印不透明度（0-255）。太深会压住表格文字，太浅打印后几乎不可见。</summary>
    private const Int32 WatermarkAlpha = 40;

    /// <summary>水印旋转角度（度，逆时针为正）。</summary>
    private const Double WatermarkAngle = -30;

    /// <summary>表格列宽（合计 = 页宽 - 左右边距）。</summary>
    private static readonly Double[] _colWidths = [26, 58, 84, 48, 80, 44, 44, 38, 22, 40, 30];

    private static readonly String[] _colKeys =
    [
        "ItemNo", "InspectItemCode", "ItemName", "Category", "Spec", "Equipment",
        "SampleCount", "FailCount", "Ac", "Result", "KeyItem"
    ];

    /// <summary>需要右对齐的列下标（数值列）。</summary>
    private static readonly HashSet<Int32> _numericCols = [6, 7, 8];

    /// <summary>生成 PDF 字节流。</summary>
    /// <param name="report">结构化报告。</param>
    /// <param name="language">输出语言。</param>
    /// <param name="generatedAt">报告生成时间；不传取当前时间（单测需要固定水印与页脚时间）。</param>
    /// <returns>PDF 文件字节。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="report"/> 为 null。</exception>
    /// <exception cref="IqcBusinessException">系统缺少可用中文字体。</exception>
    public static Byte[] Build(InspectionReportDto report, ReportLanguage language, DateTime? generatedAt = null)
    {
        if (report == null) throw new ArgumentNullException(nameof(report));

        ReportFontResolver.Register();

        // 水印与页脚「生成时间」必须用同一个时刻：分两次取 DateTime.Now 会出现
        // 水印 09:30、页脚 09:31 这种自相矛盾的报告
        var now = generatedAt ?? DateTime.Now;

        using var doc = new PdfDocument();
        doc.Info.Title = $"{ReportText.Get(language, "Title")} {report.OrderNo}";
        doc.Info.Creator = "NewLife.IQC";

        var writer = new PdfPageWriter(doc, language, report, now);
        writer.StartPage();
        writer.DrawTitle(report.OrderNo);
        writer.DrawHeaderBlock(report);
        writer.DrawTable(report);
        writer.DrawFooterBlock(report);
        // 页码要在所有内容绘制完毕后再统一追加：必须先释放当前页的 XGraphics，
        // 否则 PDFsharp 会抛「An XGraphics object already exists for this page」
        writer.Finish();
        writer.DrawPageNumbers();

        using var ms = new MemoryStream();
        doc.Save(ms, false);
        return ms.ToArray();
    }

    /// <summary>分页写入器：负责当前页/游标、换页与表头重复。</summary>
    private sealed class PdfPageWriter
    {
        private readonly PdfDocument _doc;
        private readonly ReportLanguage _language;
        private readonly XFont _body;
        private readonly XFont _small;
        private readonly XFont _bold;
        private readonly XFont _title;
        private readonly XFont _watermarkTitleFont;
        private readonly XFont _watermarkDetailFont;
        private readonly XPen _thin = new(XColors.Gray, 0.5);

        private readonly DateTime _generatedAt;
        private readonly String _watermarkTitle;
        private readonly String _watermarkDetail;

        private XGraphics _gfx;
        private Double _y;
        private Boolean _needTableHeader;

        public PdfPageWriter(PdfDocument doc, ReportLanguage language, InspectionReportDto report, DateTime generatedAt)
        {
            _doc = doc;
            _language = language;
            _body = new XFont(ReportFontResolver.FamilyName, BodySize);
            _small = new XFont(ReportFontResolver.FamilyName, SmallSize);
            _bold = new XFont(ReportFontResolver.FamilyName, BodySize, XFontStyleEx.Bold);
            _title = new XFont(ReportFontResolver.FamilyName, 15, XFontStyleEx.Bold);
            _watermarkTitleFont = new XFont(ReportFontResolver.FamilyName, 26, XFontStyleEx.Bold);
            _watermarkDetailFont = new XFont(ReportFontResolver.FamilyName, 12);

            _generatedAt = generatedAt;
            (_watermarkTitle, _watermarkDetail) = ReportWatermark.Build(report, generatedAt);
        }

        private Double ContentWidth => PageWidth - MarginX * 2;

        private Double BottomLimit => PageHeight - MarginY - FooterHeight;

        public void StartPage()
        {
            _gfx?.Dispose();

            var page = _doc.AddPage();
            page.Width = XUnit.FromPoint(PageWidth);
            page.Height = XUnit.FromPoint(PageHeight);
            _gfx = XGraphics.FromPdfPage(page);

            // 水印在这里画：PDFsharp 按调用顺序写内容流，先画的在下层，
            // 正文随后绘制即可压在水印之上（表头灰底会盖掉一部分，属预期效果）。
            // 若改成「全部内容画完再 Append」加水印，水印反而会糊在文字上。
            DrawWatermark();

            _y = MarginY;
            _needTableHeader = true;
        }

        /// <summary>绘制整页斜向水印（单号 + 件号 + 生成时间）。</summary>
        private void DrawWatermark()
        {
            if (_watermarkTitle.IsNullOrEmpty() && _watermarkDetail.IsNullOrEmpty()) return;

            // 旋转/平移是作用在画布上的，必须 Save/Restore 还原，
            // 否则后续所有正文都会跟着转 -30°
            var state = _gfx.Save();
            try
            {
                _gfx.TranslateTransform(PageWidth / 2, PageHeight / 2);
                _gfx.RotateTransform(WatermarkAngle);

                var brush = new XSolidBrush(XColor.FromArgb(WatermarkAlpha, 0x66, 0x66, 0x66));

                // 以页面中心为原点，横向由 -PageWidth/2 铺到 +PageWidth/2，居中排版
                var y = _watermarkTitle.IsNullOrEmpty() ? -8.0 : -26.0;
                if (!_watermarkTitle.IsNullOrEmpty())
                {
                    _gfx.DrawString(_watermarkTitle, _watermarkTitleFont, brush,
                        new XRect(-PageWidth / 2, y, PageWidth, 34), XStringFormats.TopCenter);
                    y += 32;
                }

                if (!_watermarkDetail.IsNullOrEmpty())
                    _gfx.DrawString(_watermarkDetail, _watermarkDetailFont, brush,
                        new XRect(-PageWidth / 2, y, PageWidth, 16), XStringFormats.TopCenter);
            }
            finally
            {
                _gfx.Restore(state);
            }
        }

        public void DrawTitle(String orderNo)
        {
            var text = ReportText.Get(_language, "Title") + (String.IsNullOrEmpty(orderNo) ? String.Empty : "  " + orderNo);
            _gfx.DrawString(text, _title, XBrushes.Black, new XRect(MarginX, _y, ContentWidth, 24), XStringFormats.TopCenter);
            _y += 30;
        }

        public void DrawHeaderBlock(InspectionReportDto report)
        {
            var pairs = BuildHeaderPairs(report);

            // 两列排布：左列 x=MarginX，右列 x=中间；每对「标签+值」占半页宽
            var half = ContentWidth / 2;
            // 英文标签明显更长（Inspection Count / Batch Disposition），固定 68pt 会压到取值上
            var labelWidth = _language == ReportLanguage.EnUS ? 94.0 : 68.0;

            for (var i = 0; i < pairs.Count; i += 2)
            {
                DrawPair(MarginX, half, labelWidth, pairs[i]);
                if (i + 1 < pairs.Count) DrawPair(MarginX + half, half, labelWidth, pairs[i + 1]);
                _y += 16;
            }

            _y += 6;
        }

        private List<(String Label, String Value)> BuildHeaderPairs(InspectionReportDto r)
        {
            String T(String key) => ReportText.Get(_language, key);

            return
            [
                (T("OrderNo"), r.OrderNo),
                (T("RCNumber"), $"{r.RCNumber} / {r.RCLineNo}"),
                (T("PONumber"), $"{r.PONumber} / {r.POLineNo}"),
                (T("SequenceNo"), r.SequenceNo.ToString()),
                (T("InspectCount"), r.InspectCount.ToString()),
                (T("OriginalOrderNo"), r.OriginalOrderNo),
                (T("Item"), $"{r.ItemCode} {r.ItemName}".Trim()),
                (T("Supplier"), $"{r.SupplierCode} {r.SupplierName}".Trim()),
                (T("SampleMode"), ReportFormat.SampleMode(_language, r.SampleMode)),
                (T("SampleCounts"), $"{r.SampleCountVisual} / {r.SampleCountDimension} / {r.SampleCountFunction}"),
                (T("Inspector"), r.CreateUserName),
                (T("PlanVersion"), r.PlanVersion.ToString()),
                (T("Status"), ReportFormat.Disposition(_language, r.Status)),
                (T("Disposition"), ReportFormat.Disposition(_language, r.Disposition)),
                (T("Approver"), r.DispositionApprover),
                (T("ApproveDate"), ReportFormat.Time(r.DispositionDate)),
                (T("SubmitTime"), ReportFormat.Time(r.SubmitTime)),
                (T("CreateTime"), ReportFormat.Time(r.CreateTime))
            ];
        }

        private void DrawPair(Double x, Double width, Double labelWidth, (String Label, String Value) pair)
        {
            // 冒号跟随语言：英文用半角，避免 "Order No.：" 这种中英混排
            var separator = _language == ReportLanguage.EnUS ? ": " : "：";
            _gfx.DrawString(pair.Label + separator, _small, XBrushes.Black, new XRect(x, _y, labelWidth, LineHeight), XStringFormats.TopLeft);
            var value = pair.Value ?? String.Empty;
            _gfx.DrawString(TrimToWidth(value, _small, width - labelWidth), _body, XBrushes.Black,
                new XRect(x + labelWidth, _y, width - labelWidth, LineHeight), XStringFormats.TopLeft);
        }

        public void DrawTable(InspectionReportDto report)
        {
            EnsureSpace(24);
            DrawTableHeader();

            var items = report.Items ?? [];
            if (items.Count == 0)
            {
                EnsureSpace(20);
                _gfx.DrawString(ReportText.Get(_language, "NoItems"), _body, XBrushes.Gray,
                    new XRect(MarginX, _y + 4, ContentWidth, 14), XStringFormats.TopCenter);
                _y += 22;
                return;
            }

            var no = 1;
            foreach (var item in items)
            {
                var cells = new[]
                {
                    (no++).ToString(),
                    item.InspectItemCode,
                    ReportFormat.ItemName(_language, item),
                    ReportFormat.Category(_language, item.Category),
                    ReportFormat.Spec(_language, item),
                    item.Equipment,
                    item.SampleCount.ToString(),
                    item.FailCount.ToString(),
                    item.Ac.ToString(),
                    ReportFormat.Result(_language, item.ItemResult),
                    ReportFormat.KeyItem(_language, item.IsKeyItem)
                };

                var wrapped = cells.Select((c, i) => WrapText(c ?? String.Empty, _body, _colWidths[i] - CellPadding * 2)).ToArray();
                var lines = wrapped.Max(w => w.Count);
                var rowHeight = lines * LineHeight + CellPadding * 2;

                if (_y + rowHeight > BottomLimit)
                {
                    StartPage();
                    DrawTableHeader();
                }

                DrawRow(wrapped, rowHeight, item.ItemResult == InspectionJudger.Fail);
                _y += rowHeight;
            }
        }

        private void DrawTableHeader()
        {
            EnsureSpace(20);

            // 表头同样折行：英文表头（Specification / Tolerance）比列宽，单行居中会溢出到相邻列
            var wrapped = _colKeys
                .Select((k, i) => WrapText(ReportText.Get(_language, k), _bold, _colWidths[i] - CellPadding * 2))
                .ToArray();
            var lines = wrapped.Max(w => w.Count);
            var height = lines * LineHeight + CellPadding * 2;

            var x = MarginX;
            for (var i = 0; i < _colKeys.Length; i++)
            {
                var rect = new XRect(x, _y, _colWidths[i], height);
                _gfx.DrawRectangle(XBrushes.Gainsboro, rect);
                _gfx.DrawRectangle(_thin, rect);

                var lineY = _y + CellPadding;
                foreach (var line in wrapped[i])
                {
                    _gfx.DrawString(line, _bold, XBrushes.Black,
                        new XRect(rect.X + CellPadding, lineY, _colWidths[i] - CellPadding * 2, LineHeight), XStringFormats.TopCenter);
                    lineY += LineHeight;
                }

                x += _colWidths[i];
            }

            _y += height;
            _needTableHeader = false;
        }

        private void DrawRow(List<String>[] wrapped, Double rowHeight, Boolean isFail)
        {
            var x = MarginX;
            var brush = isFail ? XBrushes.Firebrick : XBrushes.Black;

            for (var i = 0; i < wrapped.Length; i++)
            {
                var rect = new XRect(x, _y, _colWidths[i], rowHeight);
                _gfx.DrawRectangle(_thin, rect);

                var format = _numericCols.Contains(i) ? XStringFormats.TopRight : XStringFormats.TopLeft;
                var lineY = _y + CellPadding;
                foreach (var line in wrapped[i])
                {
                    _gfx.DrawString(line, _body, brush, new XRect(rect.X + CellPadding, lineY, _colWidths[i] - CellPadding * 2, LineHeight), format);
                    lineY += LineHeight;
                }

                x += _colWidths[i];
            }
        }

        public void DrawFooterBlock(InspectionReportDto report)
        {
            EnsureSpace(60);
            _y += 8;

            var summary = ReportText.Format(_language, "Summary", report.ItemCount, report.FailItemCount,
                ReportFormat.Disposition(_language, report.Disposition));

            foreach (var line in WrapText(summary, _bold, ContentWidth))
            {
                _gfx.DrawString(line, _bold, XBrushes.Black, new XRect(MarginX, _y, ContentWidth, LineHeight), XStringFormats.TopLeft);
                _y += LineHeight;
            }

            _y += 6;
            _gfx.DrawString(ReportText.Get(_language, "GeneratedAt") + "：" + _generatedAt.ToString("yyyy-MM-dd HH:mm"),
                _small, XBrushes.Gray, new XRect(MarginX, _y, ContentWidth, LineHeight), XStringFormats.TopLeft);
            _y += 26;

            // 签核区：编制 / 批准
            _gfx.DrawString(ReportText.Get(_language, "PreparedBy") + "：" + (report.CreateUserName ?? String.Empty), _body, XBrushes.Black,
                new XRect(MarginX, _y, ContentWidth / 2, LineHeight), XStringFormats.TopLeft);
            _gfx.DrawString(ReportText.Get(_language, "ApprovedBy") + "：" + (report.DispositionApprover ?? String.Empty), _body, XBrushes.Black,
                new XRect(MarginX + ContentWidth / 2, _y, ContentWidth / 2, LineHeight), XStringFormats.TopLeft);
        }

        /// <summary>释放当前页绘图对象，允许后续以 Append 方式追加内容（页码）。</summary>
        public void Finish()
        {
            _gfx?.Dispose();
            _gfx = null;
        }

        public void DrawPageNumbers()
        {
            var total = _doc.PageCount;
            for (var i = 0; i < total; i++)
            {
                var page = _doc.Pages[i];
                using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                var text = ReportText.Format(_language, "Page", i + 1, total);
                gfx.DrawString(text, _small, XBrushes.Gray,
                    new XRect(MarginX, PageHeight - MarginY - 12, ContentWidth, 12), XStringFormats.TopRight);
            }
        }

        private void EnsureSpace(Double height)
        {
            if (_y + height <= BottomLimit) return;

            StartPage();
            if (_needTableHeader && _y > MarginY) DrawTableHeader();
        }

        private static XRect Inset(XRect rect) => new(rect.X + CellPadding, rect.Y + CellPadding, rect.Width - CellPadding * 2, rect.Height - CellPadding * 2);

        /// <summary>按字符折行（中文无空格，必须逐字测量而非按空格切分）。</summary>
        private List<String> WrapText(String text, XFont font, Double maxWidth)
        {
            var lines = new List<String>();
            if (String.IsNullOrEmpty(text))
            {
                lines.Add(String.Empty);
                return lines;
            }

            var buffer = new System.Text.StringBuilder();
            foreach (var ch in text)
            {
                if (ch == '\n')
                {
                    lines.Add(buffer.ToString());
                    buffer.Clear();
                    continue;
                }

                buffer.Append(ch);
                if (_gfx.MeasureString(buffer.ToString(), font).Width <= maxWidth) continue;

                // 超宽：回退一个字符，另起一行
                buffer.Length--;
                if (buffer.Length > 0) lines.Add(buffer.ToString());
                buffer.Clear();
                buffer.Append(ch);
            }

            if (buffer.Length > 0) lines.Add(buffer.ToString());
            if (lines.Count == 0) lines.Add(String.Empty);

            return lines;
        }

        /// <summary>单行文本按宽度硬截断（抬头值不允许换行，避免撑破行高）。</summary>
        private String TrimToWidth(String text, XFont font, Double maxWidth)
        {
            if (String.IsNullOrEmpty(text)) return text;
            if (_gfx.MeasureString(text, font).Width <= maxWidth) return text;

            var length = text.Length;
            while (length > 1 && _gfx.MeasureString(text.Substring(0, length) + "…", font).Width > maxWidth) length--;

            return text.Substring(0, length) + "…";
        }
    }
}
