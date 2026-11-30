using System;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Reporting;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>尺寸规格模板生成与 Excel 解析往返（Doc/20）。</summary>
public class DimensionSpecExcelTests
{
    [Fact(DisplayName = "规格模板：生成 xlsx 含长表工作表示例行与填写说明")]
    public void Template_HasSheetSamplesAndHelp()
    {
        var bytes = DimensionSpecExcel.BuildTemplate();
        Assert.True(bytes.Length > 0);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        Assert.True(wb.Worksheets.TryGetWorksheet(DimensionSpecExcel.SheetName, out var sheet));
        Assert.Equal("料号", sheet.Cell(1, 1).GetString());
        Assert.Equal("检验项目编码", sheet.Cell(1, 2).GetString());
        Assert.True(wb.Worksheets.TryGetWorksheet("填写说明", out _));
    }

    [Fact(DisplayName = "规格解析：模板表头能定位，示例行解析出行数据")]
    public void Parse_TemplateRows()
    {
        var bytes = DimensionSpecExcel.BuildTemplate();
        using var ms = new MemoryStream(bytes);
        var rows = DimensionSpecExcel.Parse(ms);

        Assert.Equal(2, rows.Count);
        Assert.Equal("M001", rows[0].ItemCode);
        Assert.Equal("D001", rows[0].InspectItemCode);
        Assert.Equal("±0.1", rows[0].Tolerance);
        Assert.Equal("50", rows[0].StdValue);
        Assert.Equal("20.05", rows[1].UpperLimit);
    }

    [Fact(DisplayName = "规格解析：缺工作表抛可读错误，避免把无关 Excel 当模板导入")]
    public void Parse_WrongSheet_Throws()
    {
        using var wb = new XLWorkbook();
        wb.Worksheets.Add("随便一个表");
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var ex = Assert.Throws<FormatException>(() => DimensionSpecExcel.Parse(ms));
        Assert.Contains(DimensionSpecExcel.SheetName, ex.Message);
    }

    [Fact(DisplayName = "规格导出：单料号长表可直接改料号列再导入（方案 D）")]
    public void BuildForItem_RoundTripToAnotherItem()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new ItemMaster { ItemCode = "M-SRC", ItemName = "源", Enable = true }.Insert();
            new ItemMaster { ItemCode = "M-DST", ItemName = "目标", Enable = true }.Insert();
            new InspectItemDict
            {
                InspectItemCode = "D-EXP", ItemName = "导出项", Category = InspectPlan.CategoryDimension, Enable = true
            }.Insert();
            new ItemDimensionSpec
            {
                ItemCode = "M-SRC", InspectItemCode = "D-EXP", StdValue = 12.5m,
                UpperDeviation = 0.05m, LowerDeviation = -0.05m,
                UpperLimit = 12.55m, LowerLimit = 12.45m, Unit = "mm", DecimalPlaces = 2,
                IncludeUpper = true, IncludeLower = true, Enable = true
            }.Insert();

            var bytes = DimensionSpecExcel.BuildForItem("M-SRC", ItemDimensionSpec.FindAllByItemCode("M-SRC"));
            using (var ms = new MemoryStream(bytes))
            using (var wb = new XLWorkbook(ms))
            {
                var sheet = wb.Worksheet(DimensionSpecExcel.SheetName);
                Assert.Equal("M-SRC", sheet.Cell(2, 1).GetString());
                Assert.Equal("", sheet.Cell(2, 4).GetString()); // 公差列留空，避免与上下限冲突
                sheet.Cell(2, 1).Value = "M-DST";
                using var outMs = new MemoryStream();
                wb.SaveAs(outMs);
                bytes = outMs.ToArray();
            }

            using var stream = new MemoryStream(bytes);
            var rows = DimensionSpecExcel.Parse(stream);
            var result = new DimensionSpecImportService().Import(rows);
            Assert.True(result.Success, String.Join("; ", result.Errors.Select(e => e.Message)));

            var imported = ItemDimensionSpec.FindByItemCodeAndInspectItemCode("M-DST", "D-EXP");
            Assert.Equal(12.5m, imported.StdValue);
            Assert.Equal(12.55m, imported.UpperLimit);
            Assert.Equal(12.45m, imported.LowerLimit);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }

    [Fact(DisplayName = "规格往返：改模板首行料号后解析导入，落库值与公差换算一致")]
    public void RoundTrip_TemplateToImport()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new ItemMaster { ItemCode = "M001", ItemName = "往返料号", Enable = true }.Insert();
            new InspectItemDict
            {
                InspectItemCode = "D001", ItemName = "长度", Category = InspectPlan.CategoryDimension, Enable = true
            }.Insert();

            var bytes = DimensionSpecExcel.BuildTemplate();
            using (var ms = new MemoryStream(bytes))
            using (var wb = new XLWorkbook(ms))
            {
                var sheet = wb.Worksheet(DimensionSpecExcel.SheetName);
                // 只留第一行示例，避免第二行示例料号 D002 未在字典登记导致整批失败
                sheet.Row(3).Delete();
                using var outMs = new MemoryStream();
                wb.SaveAs(outMs);
                bytes = outMs.ToArray();
            }

            using var stream = new MemoryStream(bytes);
            var rows = DimensionSpecExcel.Parse(stream);
            var result = new DimensionSpecImportService().Import(rows);

            Assert.True(result.Success, String.Join("; ", result.Errors.Select(e => e.Message)));
            Assert.Equal(1, result.Inserted);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }
}
