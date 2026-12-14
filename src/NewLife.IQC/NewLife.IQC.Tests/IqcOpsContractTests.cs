using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Web.Areas.Basics.Controllers;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;
using NewLife.IQC.Web.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// IQC 自建运维页契约守卫（Doc/21）：五页一控制器、菜单只跳转、Capability 必须鉴权、菜单校正清单不漏项。
/// 只测编译期可确定的契约，不连数据库；页面渲染由皮肤 SPA 承担。
/// </summary>
public class IqcOpsContractTests
{
    private static readonly Type[] Controllers =
    [
        typeof(DataPullController),
        typeof(InspectPlanBindingController),
        typeof(DimensionSpecImportController),
        typeof(ItemMasterController),
        typeof(ItemCategoryController),
    ];

    private static Object Create(Type type)
    {
        // DataPull 需注入四个服务；DimensionSpecImport 的 logger 是可选构造参数
        if (type == typeof(DataPullController))
            return Activator.CreateInstance(type, new Object[] { null, null, null, null })!;
        if (type == typeof(DimensionSpecImportController))
            return Activator.CreateInstance(type, new Object[] { null })!;
        return Activator.CreateInstance(type)!;
    }

    [Fact(DisplayName = "运维页契约：各控制器继承 IqcOpsController 且 Index 只跳转到皮肤同名路由")]
    public void OpsControllers_ShouldRedirectToSkinRoute()
    {
        foreach (var type in Controllers)
        {
            Assert.True(typeof(IqcOpsController).IsAssignableFrom(type), $"{type.Name} 未继承 IqcOpsController");

            var method = type.GetMethod("Index", Type.EmptyTypes);
            Assert.NotNull(method);
            Assert.Contains(method!.GetCustomAttributesData(), a => a.AttributeType.Name == "HttpGetAttribute");
            Assert.Contains(method.GetCustomAttributesData(), a => a.AttributeType.Name == "EntityAuthorizeAttribute");

            var redirect = Assert.IsType<RedirectResult>(method.Invoke(Create(type), null));
            var page = type.Name.Replace("Controller", String.Empty);
            Assert.Equal($"/Basics/{page}", redirect.Url);
            Assert.False(redirect.Permanent);
        }
    }

    [Fact(DisplayName = "运维页契约：控制器不得再返回内联 HTML / Razor 视图")]
    public void OpsControllers_MustNotRenderServerHtml()
    {
        foreach (var type in Controllers)
        {
            var htmlActions = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.ReturnType == typeof(ContentResult) || m.ReturnType == typeof(ViewResult))
                .Select(m => m.Name).ToList();

            Assert.True(htmlActions.Count == 0, $"{type.Name} 仍有直出 HTML 的动作：{String.Join(", ", htmlActions)}");
        }
    }

    [Fact(DisplayName = "运维页契约：Capability 必须登录可见，二次确认头固定为 X-Confirm")]
    public void OpsBase_MustAuthorizeCapabilityAndUseConfirmHeader()
    {
        var capability = typeof(IqcOpsController).GetMethod("Capability");
        Assert.NotNull(capability);
        Assert.Contains(capability!.GetCustomAttributesData(), a => a.AttributeType.Name == "HttpGetAttribute");
        Assert.Contains(capability.GetCustomAttributesData(), a => a.AttributeType.Name == "EntityAuthorizeAttribute");
        Assert.Equal("X-Confirm", IqcOpsController.ConfirmHeader);
    }

    [Fact(DisplayName = "菜单校正：自建页目标 URL 齐全，含产品分类与料号维护")]
    public void MenuMigrator_ShouldCoverFivePages()
    {
        var field = typeof(IqcMenuMigrator).GetField("Targets", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);

        var targets = Assert.IsType<Dictionary<String, String>>(field!.GetValue(null));
        Assert.Equal(5, targets.Count);
        Assert.Equal("/Basics/DataPull", targets[IqcMenuMigrator.ControllerNamespace + ".DataPullController"]);
        Assert.Equal("/Basics/InspectPlanBinding", targets[IqcMenuMigrator.ControllerNamespace + ".InspectPlanBindingController"]);
        Assert.Equal("/Basics/DimensionSpecImport", targets[IqcMenuMigrator.ControllerNamespace + ".DimensionSpecImportController"]);
        Assert.Equal("/Basics/ItemMaster", targets[IqcMenuMigrator.ControllerNamespace + ".ItemMasterController"]);
        Assert.Equal("/Basics/ItemCategory", targets[IqcMenuMigrator.ControllerNamespace + ".ItemCategoryController"]);
    }

    /// <summary>各动作的业务权限点（旧 /api/sync、/api/plan-binding、/api/dimension-spec 原口径）。</summary>
    /// <remarks>2026-12-08：<c>ItemMasterController.BindPlans</c> 由 ConfigurePlan 放宽为 EnterResult——
    /// 检验员可在业务 SPA 自行维护料号级模板；分类级默认模板仍限 ConfigurePlan。
    /// 2026-12-14：<c>DimensionSpecImportController.Maintenance</c> 取 EnterResult，与写端点 <c>Quick</c> 同档——
    /// 料号页「尺寸规格」抽屉主张检验员自助维护，读不到就没有写的入口。</remarks>
    private static readonly Dictionary<String, IqcPermission> LegacyPermissionMap = new()
    {
        ["DataPullController.Status"] = IqcPermission.EnterResult,
        ["DataPullController.PullReceipts"] = IqcPermission.CreateOrder,
        ["DataPullController.PullSuppliers"] = IqcPermission.ConfigurePlan,
        ["DataPullController.PullItemMasters"] = IqcPermission.ConfigurePlan,
        ["InspectPlanBindingController.Board"] = IqcPermission.ConfigurePlan,
        ["InspectPlanBindingController.Publish"] = IqcPermission.ConfigurePlan,
        ["InspectPlanBindingController.Bind"] = IqcPermission.ConfigurePlan,
        ["InspectPlanBindingController.Rebind"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Template"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Sources"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Rows"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Export"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Copy"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Import"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Stats"] = IqcPermission.ConfigurePlan,
        ["DimensionSpecImportController.Quick"] = IqcPermission.EnterResult,
        ["DimensionSpecImportController.Categories"] = IqcPermission.EnterResult,
        ["DimensionSpecImportController.Maintenance"] = IqcPermission.EnterResult,
        ["ItemMasterController.Board"] = IqcPermission.EnterResult,
        ["ItemMasterController.Save"] = IqcPermission.EnterResult,
        ["ItemMasterController.BindPlans"] = IqcPermission.EnterResult,
        ["ItemMasterController.Toggle"] = IqcPermission.EnterResult,
        ["ItemCategoryController.Board"] = IqcPermission.EnterResult,
        ["ItemCategoryController.Save"] = IqcPermission.EnterResult,
        ["ItemCategoryController.SetEnable"] = IqcPermission.EnterResult,
        ["ItemCategoryController.BindPlans"] = IqcPermission.ConfigurePlan,
        ["ItemCategoryController.RefreshNames"] = IqcPermission.EnterResult,
    };

    [Fact(DisplayName = "运维页契约：每个动作同时挂登录态与细粒度业务权限，权限点与迁移前一一对应")]
    public void OpsActions_MustKeepLegacyBusinessPermission()
    {
        foreach (var type in Controllers)
        {
            var actions = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.DeclaringType == type && m.IsPublic && !m.IsSpecialName)
                .Where(m => m.Name != nameof(IqcOpsController.Capability))
                .ToList();
            Assert.NotEmpty(actions);

            foreach (var action in actions)
            {
                var key = $"{type.Name}.{action.Name}";
                var attrs = action.GetCustomAttributesData();

                // 登录态：所有动作都要，否则匿名也能打
                Assert.True(attrs.Any(a => a.AttributeType.Name == "EntityAuthorizeAttribute"), $"{key} 缺 EntityAuthorize");

                // 菜单跳转只要求登录；其余动作必须有细粒度业务权限点
                if (action.Name == "Index")
                {
                    Assert.False(attrs.Any(a => a.AttributeType.Name == "IqcPermissionAttribute"), $"{key} 是纯跳转，不该要业务权限");
                    continue;
                }

                var permission = action.GetCustomAttribute<IqcPermissionAttribute>();
                Assert.True(permission != null, $"{key} 丢了 IqcPermission，权限会退化成仅登录");
                Assert.True(LegacyPermissionMap.TryGetValue(key, out var expected), $"{key} 未登记迁移前口径");
                Assert.Equal(expected, permission!.Permission);
            }

            // 页面声明的写权限必须与动作一致（前端按钮靠它显隐）
            var instance = Create(type);
            var writePermissions = type.GetProperty("WritePermissions", BindingFlags.NonPublic | BindingFlags.Instance)
                ?.GetValue(instance) as IqcPermission[];
            Assert.True(writePermissions != null && writePermissions.Length > 0, $"{type.Name} 未声明 WritePermissions");
        }

        // 口径表自身也要齐：五页业务动作一个不漏
        var mapped = LegacyPermissionMap.Count;
        Assert.Equal(27, mapped);
    }
}
