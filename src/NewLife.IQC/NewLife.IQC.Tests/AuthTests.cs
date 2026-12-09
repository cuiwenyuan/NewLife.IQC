using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;
using XCode.Membership;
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
                ItemCode = "M001", SupplierCode = "SUP01",
                Status = "Completed", Disposition = "Accept", CreateTime = now, SubmitTime = now
            }.Insert();
            new InspectionOrder
            {
                OrderNo = "IQC-002", RCNumber = "RC-A2", RCLineNo = 1, InspectCount = 0,
                PONumber = "PO-1", POLineNo = "20", SequenceNo = 2,
                ItemCode = "M002", SupplierCode = "SUP01",
                Status = "Completed", Disposition = "Reject", CreateTime = now.AddMinutes(1), SubmitTime = now.AddMinutes(1)
            }.Insert();
            // 前缀相似的供应商不得被包含（精确匹配，而非 Contains）
            new InspectionOrder
            {
                OrderNo = "IQC-003", RCNumber = "RC-B1", RCLineNo = 1, InspectCount = 0,
                PONumber = "PO-9", POLineNo = "90", SequenceNo = 1,
                ItemCode = "M003", SupplierCode = "SUP011",
                Status = "Completed", Disposition = "Accept", CreateTime = now.AddMinutes(2)
            }.Insert();

            var report = ReportBuildService.BuildSupplier("SUP01");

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
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "权限资源：每个权限点都有对应隐藏菜单，菜单名与排序不重复")]
    public void PermissionCatalog_CoversAllPermissions()
    {
        var all = IqcPermissionCatalog.All;
        var values = Enum.GetValues<IqcPermission>().ToList();

        // 只加枚举不加目录（或反之）都会在这里失败，防止权限点「存在但配不出来」
        Assert.Equal(values.Count, all.Count);
        Assert.All(values, p => Assert.Contains(all, e => e.Permission == p));

        Assert.All(all, e => Assert.StartsWith(IqcPermissionCatalog.MenuNamePrefix, e.MenuName, StringComparison.Ordinal));
        Assert.Equal(all.Count, all.Select(e => e.MenuName).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(e => e.DisplayName).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(e => e.Sort).Distinct().Count());

        Assert.Equal("IQC_DeleteOrder", IqcPermissionCatalog.Find(IqcPermission.DeleteOrder)!.MenuName);
        Assert.Null(IqcPermissionCatalog.Find((IqcPermission)9999));
    }

    [Fact(DisplayName = "权限资源：删单用删除位，查看类用查看位，其余动作统一用修改位")]
    public void PermissionCatalog_FlagMapping()
    {
        Assert.Equal(PermissionFlags.Delete, IqcPermissionCatalog.Find(IqcPermission.DeleteOrder)!.Flag);
        Assert.Equal(PermissionFlags.Detail, IqcPermissionCatalog.Find(IqcPermission.ViewReport)!.Flag);
        Assert.Equal(PermissionFlags.Detail, IqcPermissionCatalog.Find(IqcPermission.ViewSupplierReport)!.Flag);
        Assert.Equal(PermissionFlags.Update, IqcPermissionCatalog.Find(IqcPermission.ReviewDisposition)!.Flag);
        Assert.Equal(PermissionFlags.Update, IqcPermissionCatalog.Find(IqcPermission.ManageRectification)!.Flag);
    }

    [Fact(DisplayName = "回退映射：删单与整改独立授权，检验员不可删单也不可登记整改")]
    public void AccessPolicy_DeleteAndRectification()
    {
        Assert.True(IqcAccessPolicy.Has(["主管"], IqcPermission.DeleteOrder));
        Assert.True(IqcAccessPolicy.Has(["Manager"], IqcPermission.DeleteOrder));
        Assert.False(IqcAccessPolicy.Has(["检验员"], IqcPermission.DeleteOrder));
        Assert.False(IqcAccessPolicy.Has(["Inspector"], IqcPermission.DeleteOrder));

        Assert.True(IqcAccessPolicy.Has(["QE"], IqcPermission.ManageRectification));
        Assert.False(IqcAccessPolicy.Has(["检验员"], IqcPermission.ManageRectification));

        // 管理员不受映射表限制
        Assert.True(IqcAccessPolicy.Has(["管理员"], IqcPermission.DeleteOrder));
        Assert.True(IqcAccessPolicy.Has(["管理员"], IqcPermission.ManageRectification));
    }

    [Fact(DisplayName = "权限判定：Cube 未就绪时回退角色名，就绪后严格以授权集合为准")]
    public void CurrentUser_HasPermission_TwoStages()
    {
        // 未解析：沿用角色名映射（兼容期，避免上线即锁死）
        var fallback = new CurrentUser { Name = "inspector", Roles = ["检验员"] };
        Assert.False(fallback.PermissionsResolved);
        Assert.True(fallback.HasPermission(IqcPermission.SubmitOrder));
        Assert.False(fallback.HasPermission(IqcPermission.ReviewDisposition));

        // 已解析：即便角色名是管理员，没在「角色管理」里授予也不算，避免绕过授权
        var strict = new CurrentUser
        {
            Name = "admin",
            Roles = ["管理员"],
            PermissionsResolved = true,
            Permissions = new HashSet<IqcPermission> { IqcPermission.ReviewDisposition }
        };
        Assert.True(strict.HasPermission(IqcPermission.ReviewDisposition));
        Assert.False(strict.HasPermission(IqcPermission.DeleteOrder));
    }

    [Fact(DisplayName = "端点授权：删单与整改登记走独立权限点，不复用录入/审核")]
    public void Endpoints_UseDedicatedPermissions()
    {
        AssertPermission(typeof(InspectionOrderController), "Delete", IqcPermission.DeleteOrder);
        AssertPermission(typeof(InspectionOrderController), "Review", IqcPermission.ReviewDisposition);
        AssertPermission(typeof(RectificationController), "Post", IqcPermission.ManageRectification);
        AssertPermission(typeof(RectificationController), "Verify", IqcPermission.ManageRectification);
    }

    private static void AssertPermission(Type controller, String action, IqcPermission expected)
    {
        var method = controller.GetMethod(action);
        Assert.NotNull(method);

        var attr = method!.GetCustomAttribute<IqcPermissionAttribute>();
        Assert.NotNull(attr);
        Assert.Equal(expected, attr!.Permission);
    }
}
