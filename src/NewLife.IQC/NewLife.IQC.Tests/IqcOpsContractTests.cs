using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Web.Areas.Basics.Controllers;
using NewLife.IQC.Web.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// IQC 自建运维页契约守卫（Doc/21）：四页一控制器、菜单只跳转、Capability 必须鉴权、菜单校正清单不漏项。
/// 只测编译期可确定的契约，不连数据库；页面渲染由皮肤 SPA 承担。
/// </summary>
public class IqcOpsContractTests
{
    private static readonly Type[] Controllers =
    [
        typeof(DataPullController),
        typeof(InspectPlanBindingController),
        typeof(DimensionSpecImportController),
        typeof(FamilyRecalcController),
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

    [Fact(DisplayName = "运维页契约：四个控制器继承 IqcOpsController 且 Index 只跳转到皮肤同名路由")]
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

    [Fact(DisplayName = "菜单校正：四页目标 URL 齐全，含拆出的 FamilyRecalc")]
    public void MenuMigrator_ShouldCoverFourPages()
    {
        var field = typeof(IqcMenuMigrator).GetField("Targets", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);

        var targets = Assert.IsType<Dictionary<String, String>>(field!.GetValue(null));
        Assert.Equal(4, targets.Count);
        Assert.Equal("/Basics/DataPull", targets[IqcMenuMigrator.ControllerNamespace + ".DataPullController"]);
        Assert.Equal("/Basics/InspectPlanBinding", targets[IqcMenuMigrator.ControllerNamespace + ".InspectPlanBindingController"]);
        Assert.Equal("/Basics/DimensionSpecImport", targets[IqcMenuMigrator.ControllerNamespace + ".DimensionSpecImportController"]);
        Assert.Equal("/Basics/FamilyRecalc", targets[IqcMenuMigrator.ControllerNamespace + ".FamilyRecalcController"]);
    }
}
