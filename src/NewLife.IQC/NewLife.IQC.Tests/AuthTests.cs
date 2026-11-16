using System;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Security;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 认证与权限单测：角色策略为纯函数，供应商报告隔离走真实 SQLite 查询。
/// </summary>
public class AuthTests
{
    [Fact(DisplayName = "权限策略：管理员全权限，检验员不可审核，供应商仅供应商报告")]
    public void AccessPolicy_RoleMapping()
    {
        Assert.True(IqcAccessPolicy.Has(["管理员"], IqcPermission.ReviewDisposition));
        Assert.True(IqcAccessPolicy.Has(["Admin"], IqcPermission.SystemAdmin));
        Assert.True(IqcAccessPolicy.Has(["检验员"], IqcPermission.SubmitOrder));
        Assert.False(IqcAccessPolicy.Has(["检验员"], IqcPermission.ReviewDisposition));
        Assert.True(IqcAccessPolicy.Has(["供应商"], IqcPermission.ViewSupplierReport));
        Assert.False(IqcAccessPolicy.Has(["供应商"], IqcPermission.ViewReport));
        Assert.False(IqcAccessPolicy.Has(["供应商"], IqcPermission.SendReport));
        Assert.False(IqcAccessPolicy.Has([], IqcPermission.CreateOrder));
        Assert.True(IqcAccessPolicy.IsSupplier(["供应商"]));
        Assert.False(IqcAccessPolicy.IsSupplier(["检验员"]));
    }

    [Fact(DisplayName = "供应商报告：按 SupplierCode 精确隔离，PO Line 分组且不含 Sequence 与内部判定字段")]
    public void SupplierReport_IsolatesBySupplierCode()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var now = DateTime.Now;
            new InspectionOrder
            {
                OrderNo = "IQC-001", RCNumber = "RC-A1", RCLineNo = 1, InspectCount = 0,
                PONumber = "PO-1", POLineNo = "10", SequenceNo = 1,
                MaterialCode = "M001", SupplierCode = "SUP01",
                Status = "Completed", Disposition = "Accept", CreateTime = now, SubmitTime = now
            }.Insert();
            new InspectionOrder
            {
                OrderNo = "IQC-002", RCNumber = "RC-A2", RCLineNo = 1, InspectCount = 0,
                PONumber = "PO-1", POLineNo = "20", SequenceNo = 2,
                MaterialCode = "M002", SupplierCode = "SUP01",
                Status = "Completed", Disposition = "Reject", CreateTime = now.AddMinutes(1), SubmitTime = now.AddMinutes(1)
            }.Insert();
            // 前缀相似的供应商不得被包含（精确匹配，而非 Contains）
            new InspectionOrder
            {
                OrderNo = "IQC-003", RCNumber = "RC-B1", RCLineNo = 1, InspectCount = 0,
                PONumber = "PO-9", POLineNo = "90", SequenceNo = 1,
                MaterialCode = "M003", SupplierCode = "SUP011",
                Status = "Completed", Disposition = "Accept", CreateTime = now.AddMinutes(2)
            }.Insert();

            var report = ReportController.BuildSupplierReport("SUP01");

            Assert.Equal("SUP01", report.SupplierCode);
            Assert.Equal(2, report.PoLineCount);
            Assert.All(report.PoLines, line => Assert.Equal("PO-1", line.PONumber));
            Assert.DoesNotContain(report.PoLines, line => line.POLineNo == "90");
            Assert.Equal(2, report.PoLines.Sum(line => line.ReportCount));
            Assert.Contains(report.PoLines.SelectMany(line => line.Reports), r => r.OrderNo == "IQC-001");

            // 供应商 DTO 不得暴露 Sequence、逐件判定与内部关键项字段
            var exposed = typeof(SupplierReportDto).GetProperties().Select(p => p.Name).ToList();
            Assert.DoesNotContain(exposed, n => n.Contains("Sequence", StringComparison.OrdinalIgnoreCase));
            var summary = typeof(SupplierReportSummaryDto).GetProperties().Select(p => p.Name).ToList();
            Assert.DoesNotContain(summary, n => n.Contains("Fail", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(summary, n => n.Contains("KeyItem", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
