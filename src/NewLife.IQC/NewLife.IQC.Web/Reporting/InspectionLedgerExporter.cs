using System;
using System.Collections.Generic;
using System.IO;
using ClosedXML.Excel;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Reporting;

/// <summary>
/// 检验台账导出器：把「检验单查询」当前筛选结果导成一张可筛选的 Excel 台账。
/// </summary>
/// <remarks>
/// 与 <see cref="ReportExcelExporter"/> 的区别：报告导出是**一单一份**的对外交付件（含水印、签核），
/// 台账是**多单一张**的内部数据表，供主管做趋势分析与二次筛选；两者不共用版式。
/// <para>
/// 只写单元格、不设密码/隐藏列：台账是要被复制粘贴和透视的，任何「保护」都会碍事。
/// </para>
/// </remarks>
public static class InspectionLedgerExporter
{
    private static readonly String[] _headers =
    [
        "检验单号", "料号", "供应商", "生产批号", "收货单号", "收货行", "PO 号", "PO 行", "到货序次",
        "检验次数", "状态", "整批结论", "处置批准人", "处置日期", "检验员",
        "创建时间", "提交时间", "最后更新人", "更新时间", "锁定"
    ];

    /// <summary>生成 xlsx 字节流。</summary>
    /// <param name="orders">已按创建时间倒序的检验单列表。</param>
    /// <returns>xlsx 文件字节。</returns>
    public static Byte[] Build(IList<InspectionOrder> orders)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("检验台账");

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
        foreach (var o in orders ?? Array.Empty<InspectionOrder>())
        {
            var values = Values(o);
            for (var c = 0; c < values.Length; c++) SetValue(sheet.Cell(row, c + 1), values[c]);
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        if (row > 1) sheet.Range(1, 1, row - 1, _headers.Length).SetAutoFilter();

        sheet.Columns().AdjustToContents(10, 32);
        sheet.Column(1).Width = 24;   // 单号最长，别被压窄
        sheet.Column(16).Width = 20;  // 创建时间
        sheet.Column(17).Width = 20;  // 提交时间
        sheet.Column(19).Width = 20;  // 更新时间

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>行值：与表头逐列对应。</summary>
    private static Object[] Values(InspectionOrder o)
    {
        var lang = ReportLanguage.ZhCN;
        return
        [
            o.OrderNo,
            o.ItemCode,
            o.SupplierCode,
            o.ProductionBatchNo,
            o.RCNumber,
            o.RCLineNo,
            o.PONumber,
            o.POLineNo,
            o.SequenceNo,
            o.InspectCount,
            ReportText.Get(lang, o.Status),
            ReportFormat.Disposition(lang, o.Disposition),
            o.DispositionApprover,
            o.DispositionDate == default ? null : o.DispositionDate,
            o.CreateUserName,
            o.CreateTime,
            o.SubmitTime == default ? null : o.SubmitTime,
            o.UpdateUserName,
            o.UpdateTime,
            o.IsLocked ? "是" : "否"
        ];
    }

    /// <summary>ClosedXML 的单元格值有重载，但 Object 传进去会落到字符串分支；这里按真实类型写入。</summary>
    private static void SetValue(IXLCell cell, Object value)
    {
        switch (value)
        {
            case DateTime dt: cell.Value = dt; break;
            case Int32 i: cell.Value = i; break;
            default: cell.Value = value?.ToString() ?? String.Empty; break;
        }
    }
}
