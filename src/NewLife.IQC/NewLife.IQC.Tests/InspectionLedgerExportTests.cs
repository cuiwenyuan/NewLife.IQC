using System;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>检验台账导出：筛选口径复用、行数上限与 xlsx 内容契约。</summary>
public class InspectionLedgerExportTests
{
    private static Int32 SeedOrder(String orderNo, String itemCode, String supplierCode,
        String disposition, String status, DateTime createTime)
    {
        var order = new InspectionOrder
        {
            OrderNo = orderNo,
            RCNumber = "RC-" + orderNo,
            RCLineNo = 1,
            PONumber = "PO-LEDGER",
            POLineNo = "10",
            SequenceNo = 1,
            InspectCount = 1,
            ItemCode = itemCode,
            SupplierCode = supplierCode,
            Status = status,
            Disposition = disposition,
            DispositionApprover = "QE",
            DispositionDate = createTime.AddHours(1),
            CreateUserName = "tester",
            CreateTime = createTime,
            SubmitTime = createTime.AddMinutes(30),
            UpdateUserName = "updater",
            UpdateTime = createTime.AddHours(2),
            IsLocked = true,
        };
        order.Insert();
        return order.Id;
    }

    [Fact(DisplayName = "台账查询：导出口径与列表查询一致，DateTo 含当日")]
    public void SearchForExport_UsesSameFiltersAsSearch()
    {
        TestDb.NewDb();
        var expected = SeedOrder("LEDGER-F1", "M001", "SUP1", "Accept", "Completed", new DateTime(2026, 11, 1, 9, 0, 0));
        SeedOrder("LEDGER-F2", "M001", "SUP2", "Reject", "Completed", new DateTime(2026, 11, 2, 9, 0, 0));
        SeedOrder("LEDGER-F3", "M002", "SUP1", "Accept", "Review", new DateTime(2026, 11, 1, 10, 0, 0));

        var list = InspectionOrder.Search("M001", null, "Accept",
            new DateTime(2026, 11, 1), new DateTime(2026, 11, 1), 1, 20, out var listTotal, "Completed");
        var export = InspectionOrder.SearchForExport("M001", null, "Accept",
            new DateTime(2026, 11, 1), new DateTime(2026, 11, 1), "Completed", 100, out var exportTotal);

        Assert.Equal(1, listTotal);
        Assert.Equal(listTotal, exportTotal);
        Assert.Equal(new[] { expected }, list.Select(e => e.Id));
        Assert.Equal(new[] { expected }, export.Select(e => e.Id));
    }

    [Fact(DisplayName = "台账查询：maxRows 只截断行，不影响真实总数")]
    public void SearchForExport_CapsRowsButKeepsRealTotal()
    {
        TestDb.NewDb();
        SeedOrder("LEDGER-C1", "M001", "SUP1", "Accept", "Completed", new DateTime(2026, 11, 1, 9, 0, 0));
        var latest = SeedOrder("LEDGER-C2", "M001", "SUP1", "Accept", "Completed", new DateTime(2026, 11, 3, 9, 0, 0));
        SeedOrder("LEDGER-C3", "M001", "SUP1", "Accept", "Completed", new DateTime(2026, 11, 2, 9, 0, 0));

        var rows = InspectionOrder.SearchForExport(null, null, null, null, null, null, 2, out var total);

        Assert.Equal(3, total);
        Assert.Equal(2, rows.Count);
        Assert.Equal(latest, rows.First().Id);
        Assert.Equal(2, rows.Select(e => e.Id).Distinct().Count());
    }

    [Fact(DisplayName = "台账端点：无匹配筛选返回 404")]
    public void Controller_ExportLedger_NoMatch_Returns404()
    {
        TestDb.NewDb();
        SeedOrder("LEDGER-N1", "M001", "SUP1", "Accept", "Completed", DateTime.Now);

        var result = new InspectionOrderController().ExportLedger(new InspectionOrderQueryDto { ItemCode = "NO-SUCH-ITEM" });

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact(DisplayName = "台账端点：超过行数上限返回 400 并带真实总数")]
    public void Controller_ExportLedger_OverLimit_Returns400()
    {
        TestDb.NewDb();
        SeedOrder("LEDGER-L1", "M001", "SUP1", "Accept", "Completed", DateTime.Now);
        SeedOrder("LEDGER-L2", "M001", "SUP1", "Accept", "Completed", DateTime.Now);
        SeedOrder("LEDGER-L3", "M001", "SUP1", "Accept", "Completed", DateTime.Now);

        var result = new InspectionOrderController().ExportLedgerCore(new InspectionOrderQueryDto(), 2);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, bad.StatusCode);
        var error = Assert.IsType<ApiError>(bad.Value);
        Assert.Contains("共 3 条", error.Message);
        Assert.Contains("上限 2 条", error.Message);
    }

    [Fact(DisplayName = "台账端点：返回 xlsx，表头与数据行可复制筛选")]
    public void Controller_ExportLedger_ReturnsXlsx()
    {
        TestDb.NewDb();
        SeedOrder("LEDGER-X1", "M001", "SUP1", "Accept", "Completed", new DateTime(2026, 11, 1, 9, 0, 0));
        SeedOrder("LEDGER-X2", "M002", "SUP2", "Reject", "Completed", new DateTime(2026, 11, 2, 9, 0, 0));

        var result = new InspectionOrderController().ExportLedger(new InspectionOrderQueryDto());

        var file = Assert.IsType<FileContentResult>(result);
        Assert.StartsWith("IQC-检验台账-", file.FileDownloadName);
        Assert.EndsWith(".xlsx", file.FileDownloadName);
        Assert.Contains("spreadsheetml", file.ContentType);
        Assert.Equal("PK", System.Text.Encoding.ASCII.GetString(file.FileContents, 0, 2));

        using var stream = new MemoryStream(file.FileContents);
        using var workbook = new XLWorkbook(stream);
        var sheet = Assert.Single(workbook.Worksheets);
        Assert.Equal("检验台账", sheet.Name);
        Assert.Equal("检验单号", sheet.Cell(1, 1).GetString());
        Assert.Equal("料号", sheet.Cell(1, 2).GetString());
        // 生产批号（C-9）插在供应商之后，后续列整体右移一位
        Assert.Equal("生产批号", sheet.Cell(1, 4).GetString());
        Assert.Equal("整批结论", sheet.Cell(1, 12).GetString());
        Assert.Equal(3, sheet.LastRowUsed().RowNumber());

        var orderNos = new[] { sheet.Cell(2, 1).GetString(), sheet.Cell(3, 1).GetString() };
        Assert.Contains("LEDGER-X1", orderNos);
        Assert.Contains("LEDGER-X2", orderNos);
        Assert.All(new[] { sheet.Cell(2, 11).GetString(), sheet.Cell(3, 11).GetString() }, s => Assert.Equal("已完成", s));
        Assert.Contains(sheet.Cell(2, 12).GetString(), new[] { "接受", "拒收" });
        Assert.Equal("是", sheet.Cell(2, 20).GetString());
        Assert.DoesNotContain("水印", String.Join("|", sheet.CellsUsed().Select(c => c.GetString())));
    }
}
