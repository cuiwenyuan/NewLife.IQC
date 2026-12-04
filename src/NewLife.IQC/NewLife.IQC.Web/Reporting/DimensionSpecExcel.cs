using System;
using System.Collections.Generic;
using System.IO;
using ClosedXML.Excel;
using NewLife.IQC.Services;

namespace NewLife.IQC.Web.Reporting;

/// <summary>
/// 料号尺寸规格长表 Excel：模板下载与上传解析（Doc/14）。
/// </summary>
/// <remarks>
/// 本类只做「单元格 ⇄ 字符串」的转换与表头定位，所有业务校验都在
/// <see cref="DimensionSpecImportService"/>，保证校验逻辑可脱离 ClosedXML 单测。
/// </remarks>
public static class DimensionSpecExcel
{
    /// <summary>工作表名（解析时按它定位，避免用户把别的表放第一个）。</summary>
    public const String SheetName = "尺寸规格";

    /// <summary>长表列头，顺序即模板与解析的字段顺序。</summary>
    private static readonly String[] _headers =
    [
        "料号", "检验项目编码", "标准值", "公差(±绝对值/±%)", "上限", "下限",
        "单位", "小数位数", "含上限", "含下限", "检具", "接受标准", "启用"
    ];

    /// <summary>模板示例行：一行对称公差、一行直接给上下限，展示两种写法。</summary>
    private static readonly String[][] _samples =
    [
        ["M001", "D001", "50", "±0.1", "", "", "mm", "2", "是", "是", "卡尺", "按图纸", "是"],
        ["M001", "D002", "20", "", "20.05", "19.95", "mm", "2", "是", "是", "外径千分尺", "", "是"]
    ];

    /// <summary>生成可下载的长表模板（含表头、两行示例、填写说明）。</summary>
    /// <returns>xlsx 字节。</returns>
    public static Byte[] BuildTemplate()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SheetName);

        for (var c = 0; c < _headers.Length; c++)
        {
            var cell = sheet.Cell(1, c + 1);
            cell.Value = _headers[c];
            cell.Style.Font.SetBold();
            cell.Style.Fill.SetBackgroundColor(XLColor.FromArgb(0xEF, 0xEF, 0xEF));
            cell.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        for (var r = 0; r < _samples.Length; r++)
            for (var c = 0; c < _samples[r].Length; c++)
                sheet.Cell(r + 2, c + 1).Value = _samples[r][c];

        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, _samples.Length + 1, _headers.Length).SetAutoFilter();
        sheet.Columns().AdjustToContents(10, 22);

        var help = workbook.Worksheets.Add("填写说明");
        var lines = new[]
        {
            "料号、检验项目编码必填；项目必须是测量（Dimension）类别，且料号已存在于物料主数据。",
            "一行 = 一个料号的一个测量项；同一料号同一项目在表内不得重复。",
            "「公差」与「上限/下限」二选一：公差写 ±0.02 或 ±5%（按标准值换算），上下限写具体数值（支持非对称）。",
            "公差留空且上下限也留空，表示该侧不设限（0），判定层跳过该侧——请确认这确实是预期。",
            "小数位数 0~6，默认 2；含上限/含下限/启用 留空按「是」处理。",
            "检具、接受标准留空表示取测量模板上的原值，不覆盖。",
            "任一行校验失败则整批不导入；按料号+项目 upsert，重复导入不会生成重复行。",
            "示例行仅演示写法，导入前请按实际料号与项目编码替换或删除。"
        };
        for (var i = 0; i < lines.Length; i++) help.Cell(i + 1, 1).Value = lines[i];
        help.Column(1).Width = 110;

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// 导出指定料号的现有规格为长表（与模板同列序），供用户「导出→改料号/数值→再导入」快速派生新料号规格。
    /// </summary>
    /// <param name="itemCode">料号。</param>
    /// <param name="specs">该料号的规格行。</param>
    /// <returns>xlsx 字节（数据在第 2 行起，不含示例行）。</returns>
    public static Byte[] BuildForItem(String itemCode, IEnumerable<Entities.ItemDimensionSpec> specs)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SheetName);

        for (var c = 0; c < _headers.Length; c++)
        {
            var cell = sheet.Cell(1, c + 1);
            cell.Value = _headers[c];
            cell.Style.Font.SetBold();
            cell.Style.Fill.SetBackgroundColor(XLColor.FromArgb(0xEF, 0xEF, 0xEF));
            cell.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        var row = 2;
        foreach (var s in specs ?? [])
        {
            // 已有规格直接写「上限/下限」，公差列留空——避免出现「填了公差又填上下限」被导入判为冲突
            var values = new[]
            {
                itemCode, s.InspectItemCode,
                Number(s.StdValue), "", Number(s.UpperLimit), Number(s.LowerLimit),
                s.Unit ?? "", s.DecimalPlaces.ToString(),
                s.IncludeUpper ? "是" : "否", s.IncludeLower ? "是" : "否",
                s.Equipment ?? "", s.ReferenceValue ?? "", s.Enable ? "是" : "否"
            };
            for (var c = 0; c < values.Length; c++) sheet.Cell(row, c + 1).Value = values[c];
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        if (row > 2) sheet.Range(1, 1, row - 1, _headers.Length).SetAutoFilter();
        sheet.Columns().AdjustToContents(10, 22);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>Decimal 转不变量文化字符串，避免区域小数点差异。</summary>
    private static String Number(Decimal value)
        => value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Double 转不变量文化字符串，与 Decimal 口径一致。</summary>
    private static String Number(Double value)
        => value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// 解析上传的 xlsx 为待校验行。
    /// </summary>
    /// <param name="stream">xlsx 文件流。</param>
    /// <returns>原始行；结构性问题（无工作表/表头不符）以 <see cref="FormatException"/> 抛出。</returns>
    public static IList<DimensionSpecRow> Parse(Stream stream)
    {
        using var workbook = new XLWorkbook(stream);
        if (!workbook.Worksheets.TryGetWorksheet(SheetName, out var sheet))
            throw new FormatException($"Excel 中找不到名为「{SheetName}」的工作表，请使用下载的模板填写");

        var headerMap = new Dictionary<Int32, String>();
        var usedColumns = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (var c = 1; c <= usedColumns; c++)
        {
            var name = Read(sheet.Cell(1, c));
            if (!String.IsNullOrEmpty(name)) headerMap[c] = name.Trim();
        }

        var required = new[] { "料号", "检验项目编码" };
        foreach (var r in required)
            if (!Contains(headerMap, r)) throw new FormatException($"模板缺少必填列「{r}」，请重新下载模板");

        // 列头 → 行字段：按名称匹配，容忍列顺序调整与非必需列缺失
        var rows = new List<DimensionSpecRow>();
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        for (var r = 2; r <= lastRow; r++)
        {
            var row = new DimensionSpecRow { RowNo = r };
            var hasValue = false;
            for (var c = 1; c <= usedColumns; c++)
            {
                if (!headerMap.TryGetValue(c, out var name)) continue;
                var text = Read(sheet.Cell(r, c));
                if (!String.IsNullOrWhiteSpace(text)) hasValue = true;
                Assign(row, name, text);
            }
            if (hasValue) rows.Add(row);
        }
        return rows;
    }

    private static Boolean Contains(Dictionary<Int32, String> map, String name)
    {
        foreach (var v in map.Values) if (String.Equals(v, name, StringComparison.Ordinal)) return true;
        return false;
    }

    private static void Assign(DimensionSpecRow row, String header, String value)
    {
        switch (header)
        {
            case "料号": row.ItemCode = value; break;
            case "检验项目编码": row.InspectItemCode = value; break;
            case "标准值": row.StdValue = value; break;
            case "公差(±绝对值/±%)": row.Tolerance = value; break;
            case "上限": row.UpperLimit = value; break;
            case "下限": row.LowerLimit = value; break;
            case "单位": row.Unit = value; break;
            case "小数位数": row.DecimalPlaces = value; break;
            case "含上限": row.IncludeUpper = value; break;
            case "含下限": row.IncludeLower = value; break;
            case "检具": row.Equipment = value; break;
            case "接受标准": row.ReferenceValue = value; break;
            case "启用": row.Enable = value; break;
        }
    }

    /// <summary>单元格值转文本：数值统一用不变量文化，避免区域小数点差异。</summary>
    private static String Read(IXLCell cell)
    {
        if (cell.IsEmpty()) return String.Empty;
        var value = cell.Value; // XLCellValue 是结构体，按 XLDataType 分支取值
        return value.Type switch
        {
            XLDataType.Boolean => value.GetBoolean() ? "是" : "否",
            XLDataType.DateTime => value.GetDateTime().ToString("yyyy-MM-dd"),
            XLDataType.Number => Number(value.GetNumber()),
            XLDataType.Text => value.GetText(),
            _ => value.ToString()
        };
    }
}
