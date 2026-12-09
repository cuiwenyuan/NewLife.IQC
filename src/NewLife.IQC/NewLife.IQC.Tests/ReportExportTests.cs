using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Reporting;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>报告导出测试（FR-08-02，B2）：Excel / PDF / 批量 ZIP / 端点契约。</summary>
public class ReportExportTests
{
    #region 造数
    private static InspectionReportDto BuildReport(ReportLanguage language = ReportLanguage.ZhCN) => new()
    {
        OrderId = 1,
        OrderNo = "IQC-20261117-001",
        RCNumber = "RC-001",
        RCLineNo = 2,
        PONumber = "PO-001",
        POLineNo = "10",
        SequenceNo = 1,
        InspectCount = 1,
        PlanVersion = 3,
        ItemCode = "M001",
        ItemName = "测试物料",
        SupplierCode = "SUP1",
        SupplierName = "测试供应商",
        SampleMode = "Category",
        SampleCountVisual = 5,
        SampleCountDimension = 3,
        SampleCountFunction = 1,
        CreateUserName = "tester",
        Status = "Completed",
        Disposition = "Reject",
        DispositionApprover = "QE",
        DispositionDate = new DateTime(2026, 11, 17, 9, 30, 0),
        CreateTime = new DateTime(2026, 11, 17, 8, 0, 0),
        SubmitTime = new DateTime(2026, 11, 17, 9, 0, 0),
        ItemCount = 2,
        FailItemCount = 1,
        GeneratedAt = DateTime.Now.ToString("o"),
        Items =
        [
            new ReportItemDto
            {
                InspectItemCode = "D001",
                ItemName = "长度",
                Category = "Dimension",
                StdValue = 10m,
                LowerLimit = 9.5m,
                UpperLimit = 10.5m,
                Unit = "mm",
                DecimalPlaces = 2,
                IncludeUpper = true,
                IncludeLower = true,
                Equipment = "卡尺",
                Ac = 0,
                ItemResult = "Fail",
                SampleCount = 3,
                FailCount = 1
            },
            new ReportItemDto
            {
                InspectItemCode = "V001",
                ItemName = "外观检查",
                Category = "Visual",
                ReferenceValue = "无划伤、无变形",
                Ac = 0,
                ItemResult = "Pass",
                SampleCount = 5,
                FailCount = 0,
                IsKeyItem = true
            }
        ]
    };

    private static Int32 SeedOrder(String orderNo, Boolean fail = true)
    {
        var order = new InspectionOrder
        {
            OrderNo = orderNo,
            RCNumber = "RC-" + orderNo,
            RCLineNo = 1,
            PONumber = "PO-001",
            POLineNo = "10",
            SequenceNo = 1,
            InspectCount = 1,
            ItemCode = "M001",
            SupplierCode = "SUP1",
            Status = "Completed",
            Disposition = fail ? "Reject" : "Accept",
            IsLocked = true,
            CreateUserName = "tester",
            CreateTime = DateTime.Now,
            SubmitTime = DateTime.Now
        };
        order.Insert();

        var item = new InspectOrderItem
        {
            OrderId = order.Id,
            InspectItemCode = "D001",
            ItemName = "长度",
            Category = "Dimension",
            StdValue = 10m,
            LowerLimit = 9.5m,
            UpperLimit = 10.5m,
            Unit = "mm",
            DecimalPlaces = 2,
            Ac = 0,
            SampleCount = 1,
            ItemResult = fail ? "Fail" : "Pass",
            OrderNo = 1
        };
        item.Insert();

        new InspectRecord
        {
            OrderId = order.Id,
            ItemId = item.Id,
            PieceNo = 1,
            MeasureValue = fail ? 11m : 10m,
            PassFail = fail ? "Fail" : "Pass"
        }.Insert();

        return order.Id;
    }
    #endregion

    #region Excel
    [Fact(DisplayName = "Excel 导出：生成合法 xlsx 且含单号与项目名")]
    public void Excel_Build_ProducesValidWorkbook()
    {
        var bytes = ReportExcelExporter.Build(BuildReport(), ReportLanguage.ZhCN);

        Assert.Equal("PK", Encoding.ASCII.GetString(bytes, 0, 2));

        using var ms = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(ms);
        var sheet = workbook.Worksheets.First();

        var text = String.Join("|", sheet.CellsUsed().Select(c => c.GetString()));
        Assert.Contains("IQC-20261117-001", text);
        Assert.Contains("长度", text);
        Assert.Contains("进货检验报告", text);
        Assert.Contains("拒收", text);
    }

    [Fact(DisplayName = "Excel 导出：英文模板表头本地化")]
    public void Excel_Build_EnglishHeaders()
    {
        var bytes = ReportExcelExporter.Build(BuildReport(), ReportLanguage.EnUS);

        using var ms = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(ms);
        var text = String.Join("|", workbook.Worksheets.First().CellsUsed().Select(c => c.GetString()));

        Assert.Contains("Incoming Inspection Report", text);
        Assert.Contains("Item Code", text);
        Assert.Contains("Reject", text);
        Assert.DoesNotContain("检验项目", text);
    }
    #endregion

    #region PDF
    [Fact(DisplayName = "PDF 导出：生成合法 PDF 且体积合理")]
    public void Pdf_Build_ProducesValidPdf()
    {
        var bytes = ReportPdfExporter.Build(BuildReport(), ReportLanguage.ZhCN);

        Assert.True(bytes.Length > 2000, $"PDF 体积异常：{bytes.Length}");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        // PDF 尾部是 %%EOF 加可能的换行，取最后 16 字节判断即可
        var tail = Encoding.ASCII.GetString(bytes, Math.Max(0, bytes.Length - 16), Math.Min(16, bytes.Length));
        Assert.Contains("%%EOF", tail);
    }

    [Fact(DisplayName = "PDF 导出：多行项目跨页不抛异常")]
    public void Pdf_Build_ManyItemsPaged()
    {
        var report = BuildReport();
        report.Items = Enumerable.Range(1, 60).Select(i => new ReportItemDto
        {
            InspectItemCode = $"D{i:000}",
            ItemName = "长度尺寸测量项目名称较长用于触发折行与分页",
            Category = "Dimension",
            LowerLimit = 1m,
            UpperLimit = 2m,
            Unit = "mm",
            DecimalPlaces = 2,
            SampleCount = 3,
            FailCount = i % 7 == 0 ? 1 : 0,
            ItemResult = i % 7 == 0 ? "Fail" : "Pass",
            Ac = 0
        }).ToList();
        report.ItemCount = 60;
        report.FailItemCount = report.Items.Count(x => x.ItemResult == "Fail");

        var bytes = ReportPdfExporter.Build(report, ReportLanguage.ZhCN);

        Assert.True(bytes.Length > 5000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact(DisplayName = "PDF 字体解析：本机应能找到中文字体")]
    public void FontResolver_FindsChineseFont()
    {
        var path = ReportFontResolver.ResolveFontPath();

        Assert.NotNull(path);
        Assert.EndsWith(".ttf", path, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(path));
    }
    #endregion

    #region 水印（P2-4）
    /// <summary>固定水印/页脚时间，避免断言依赖 DateTime.Now。</summary>
    private static readonly DateTime _stamp = new(2026, 11, 17, 9, 30, 0);

    [Fact(DisplayName = "水印文案：主行为单号，副行为件号 + 生成时间")]
    public void Watermark_Build_ContainsOrderNoItemCodeAndTime()
    {
        var (title, detail) = ReportWatermark.Build(BuildReport(), _stamp);

        Assert.Equal("IQC-20261117-001", title);
        Assert.Equal("M001  ·  2026-11-17 09:30", detail);

        var line = ReportWatermark.BuildSingleLine(BuildReport(), _stamp);
        Assert.Equal("IQC-20261117-001  ·  M001  ·  2026-11-17 09:30", line);
    }

    [Fact(DisplayName = "水印文案：缺单号/件号时不打空行")]
    public void Watermark_Build_SkipsMissingParts()
    {
        var report = BuildReport();
        report.OrderNo = null;
        report.ItemCode = "  ";

        var (title, detail) = ReportWatermark.Build(report, _stamp);
        Assert.Equal(String.Empty, title);
        Assert.Equal("2026-11-17 09:30", detail);

        // 单号与件号都缺时只剩时间，且不能出现连续分隔符
        var line = ReportWatermark.BuildSingleLine(report, _stamp);
        Assert.Equal("2026-11-17 09:30", line);

        Assert.Empty(ReportWatermark.Build(null, _stamp).Title);
        Assert.Equal(String.Empty, ReportWatermark.BuildSingleLine(null, _stamp));
    }

    [Fact(DisplayName = "Excel 导出：水印落在页眉而不写进单元格")]
    public void Excel_Build_WatermarkInPageHeader()
    {
        var bytes = ReportExcelExporter.Build(BuildReport(), ReportLanguage.ZhCN, _stamp);

        // 页眉/页脚属于工作表打印属性，不在 CellsUsed 里；直接看 xlsx 内的 sheet xml
        using var ms = new MemoryStream(bytes);
        using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
        var entry = archive.Entries.First(e => e.FullName.EndsWith("worksheets/sheet1.xml", StringComparison.OrdinalIgnoreCase));
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        var xml = reader.ReadToEnd();

        Assert.Contains("headerFooter", xml, StringComparison.OrdinalIgnoreCase);

        // 元素带命名空间前缀（<x:oddHeader>），所以先定位标签名再取标签之间的内容
        var start = xml.IndexOf("oddHeader", StringComparison.OrdinalIgnoreCase);
        Assert.True(start >= 0, "未找到页眉定义");

        var open = xml.IndexOf('>', start);
        var close = xml.IndexOf("</", open);
        Assert.True(open > 0 && close > open, "页眉元素结构异常");

        var header = xml[(open + 1)..close];
        Assert.StartsWith("&amp;C", header);          // 居中指令
        Assert.Contains("IQC-20261117-001", header);
        Assert.Contains("M001", header);
        Assert.Contains("2026-11-17 09:30", header);

        // 数据区不被污染：单元格里不应出现水印的单行文本
        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var cells = String.Join("|", workbook.Worksheets.First().CellsUsed().Select(c => c.GetString()));
        Assert.DoesNotContain("M001  ·  2026-11-17 09:30", cells);
    }

    [Fact(DisplayName = "PDF 导出：水印以透明图层写入内容流")]
    public void Pdf_Build_EmbedsWatermarkWithTransparency()
    {
        var withWatermark = ReportPdfExporter.Build(BuildReport(), ReportLanguage.ZhCN, _stamp);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(withWatermark, 0, 4));

        // 全文唯一的半透明绘制就是水印：PDFsharp 用 ExtGState 的 /ca 表达填充透明度，
        // 不透明绘制一律是 /ca 1。这条断言能挡住「水印忘记画」与「透明度丢失变成黑块」两类回归。
        // 不写死 40/255 的完整小数，避免 PDFsharp 改精度格式就误报。
        var raw = Encoding.Latin1.GetString(withWatermark);
        Assert.Contains("/ca 0.1", raw);

        // 无单号无件号时只剩时间行，仍不应抛异常
        var bare = BuildReport();
        bare.OrderNo = null;
        bare.ItemCode = null;
        var bytes = ReportPdfExporter.Build(bare, ReportLanguage.ZhCN, _stamp);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }
    #endregion

    #region 打包与格式
    [Fact(DisplayName = "批量打包：两个文件两个条目，重名自动加序号")]
    public void Package_Zip_HandlesDuplicateNames()
    {
        var zip = ReportPackage.Zip([
            ("A.xlsx", [1, 2, 3]),
            ("A.xlsx", [4, 5, 6]),
            ("B.pdf", [7])
        ]);

        using var ms = new MemoryStream(zip);
        using var archive = new ZipArchive(ms, ZipArchiveMode.Read);

        Assert.Equal(3, archive.Entries.Count);
        Assert.Contains(archive.Entries, e => e.Name == "A(2).xlsx");
        Assert.Contains(archive.Entries, e => e.Name == "B.pdf");
    }

    [Theory(DisplayName = "格式解析：别名与大写归一化")]
    [InlineData(null, "xlsx")]
    [InlineData("PDF", "pdf")]
    [InlineData("excel", "xlsx")]
    [InlineData("docx", null)]
    public void ParseFormat_Normalizes(String input, String expected) => Assert.Equal(expected, ReportFormatKind.Parse(input));

    [Fact(DisplayName = "规格文本：双边含/不含、单边、参考值")]
    public void Spec_RendersTolerance()
    {
        var lang = ReportLanguage.ZhCN;

        Assert.Equal("[9.50, 10.50] mm", ReportFormat.Spec(lang, new ReportItemDto
        {
            LowerLimit = 9.5m,
            UpperLimit = 10.5m,
            DecimalPlaces = 2,
            Unit = "mm",
            IncludeLower = true,
            IncludeUpper = true
        }));

        Assert.Equal("(9.50, 10.50) mm", ReportFormat.Spec(lang, new ReportItemDto
        {
            LowerLimit = 9.5m,
            UpperLimit = 10.5m,
            DecimalPlaces = 2,
            Unit = "mm",
            IncludeLower = false,
            IncludeUpper = false
        }));

        Assert.Equal("≥ 9.50 mm", ReportFormat.Spec(lang, new ReportItemDto { LowerLimit = 9.5m, DecimalPlaces = 2, Unit = "mm" }));
        Assert.Equal("无划伤、无变形", ReportFormat.Spec(lang, new ReportItemDto { ReferenceValue = "无划伤、无变形" }));
    }

    [Theory(DisplayName = "语言解析：zh/en 及默认回退")]
    [InlineData("zh-CN", ReportLanguage.ZhCN)]
    [InlineData("en-US", ReportLanguage.EnUS)]
    [InlineData("EN", ReportLanguage.EnUS)]
    [InlineData("fr-FR", ReportLanguage.ZhCN)]
    [InlineData(null, ReportLanguage.ZhCN)]
    public void ParseLanguage_FallsBack(String input, ReportLanguage expected) => Assert.Equal(expected, ReportText.Parse(input));
    #endregion

    #region 端点契约
    [Fact(DisplayName = "导出端点：非法格式返回 400")]
    public void Controller_Export_InvalidFormat_Returns400()
    {
        TestDb.NewDb();

        var result = new ReportController().Export(1, "docx", null);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, bad.StatusCode);
    }

    [Fact(DisplayName = "导出端点：检验单不存在返回 404")]
    public void Controller_Export_MissingOrder_Returns404()
    {
        TestDb.NewDb();

        var result = new ReportController().Export(999999, "xlsx", null);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact(DisplayName = "导出端点：单份导出返回文件流且文件名带单号")]
    public void Controller_Export_ReturnsFile()
    {
        TestDb.NewDb();
        var id = SeedOrder("IQC-EXP-1");

        var result = new ReportController().Export(id, "xlsx", "zh-CN");

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("IQC-EXP-1.xlsx", file.FileDownloadName);
        Assert.Equal("PK", Encoding.ASCII.GetString(file.FileContents, 0, 2));
    }

    [Fact(DisplayName = "批量导出：空列表返回 400")]
    public void Controller_Batch_Empty_Returns400()
    {
        TestDb.NewDb();

        var result = new ReportController().ExportBatch(new ReportBatchExportRequest());

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact(DisplayName = "批量导出：超过 50 份返回 400")]
    public void Controller_Batch_TooMany_Returns400()
    {
        TestDb.NewDb();

        var req = new ReportBatchExportRequest { OrderIds = Enumerable.Range(1, 51).ToList(), Format = "pdf" };
        var result = new ReportController().ExportBatch(req);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, bad.StatusCode);
    }

    [Fact(DisplayName = "批量导出：多份打成 zip，跳过的空单号不影响其余")]
    public void Controller_Batch_ReturnsZip()
    {
        TestDb.NewDb();
        var id1 = SeedOrder("IQC-EXP-2", false);
        var id2 = SeedOrder("IQC-EXP-3");

        var req = new ReportBatchExportRequest { OrderIds = [id1, id2, 999999], Format = "pdf", Language = "en-US" };
        var result = new ReportController().ExportBatch(req);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("application/zip", file.ContentType);

        using var ms = new MemoryStream(file.FileContents);
        using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Equal(2, archive.Entries.Count);
        Assert.All(archive.Entries, e => Assert.EndsWith(".pdf", e.Name));
    }

    [Fact(DisplayName = "批量导出：全部单号不存在返回 404")]
    public void Controller_Batch_AllMissing_Returns404()
    {
        TestDb.NewDb();

        var result = new ReportController().ExportBatch(new ReportBatchExportRequest { OrderIds = [888888, 999999] });

        Assert.IsType<NotFoundObjectResult>(result);
    }
    #endregion
}
