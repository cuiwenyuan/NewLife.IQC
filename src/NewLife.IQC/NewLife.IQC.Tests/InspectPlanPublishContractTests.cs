using System;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Web.Areas.Basics.Controllers;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 检验方案页（Menu 57）发布闭环守卫：方案本体维护页必须自带 Capability 与 Publish，
/// 与「检验方案绑定」页同一服务同一判据，避免「建了方案不知道去哪发布」再次出现（2026-12-09）。
/// </summary>
public class InspectPlanPublishContractTests
{
    private static readonly Type ControllerType = typeof(InspectPlanController);

    [Fact(DisplayName = "检验方案页：Publish 动作存在且挂 ConfigurePlan 权限")]
    public void Publish_ShouldRequireConfigurePlan()
    {
        var method = ControllerType.GetMethods().Single(m => m.Name == "Publish" && m.GetParameters().Length == 1);
        Assert.NotNull(method);

        // EntityAuthorize 声明登录态；IqcPermission 声明业务权限点，两者缺一不可
        Assert.Contains(method!.GetCustomAttributesData(), a => a.AttributeType.Name == "HttpPostAttribute");
        Assert.Contains(method.GetCustomAttributesData(), a => a.AttributeType.Name == "EntityAuthorizeAttribute");
        Assert.Contains(method.GetCustomAttributesData(), a =>
            a.AttributeType.Name == "IqcPermissionAttribute"
            && a.ConstructorArguments.Any(arg =>
                Convert.ToInt64(arg.Value) == Convert.ToInt64(IqcPermission.ConfigurePlan)));
    }

    [Fact(DisplayName = "检验方案页：Capability 权限探测存在且按 Detail 鉴权")]
    public void Capability_ShouldExistAndRequireAuth()
    {
        var method = ControllerType.GetMethod("Capability", Type.EmptyTypes);
        Assert.NotNull(method);

        Assert.Contains(method!.GetCustomAttributesData(), a => a.AttributeType.Name == "HttpGetAttribute");
        Assert.Contains(method.GetCustomAttributesData(), a => a.AttributeType.Name == "EntityAuthorizeAttribute");
    }

    [Fact(DisplayName = "检验方案页：与绑定页发布共用同一 PublishPlanDto 入参")]
    public void Publish_ShouldShareBindingPageDto()
    {
        var method = ControllerType.GetMethods().Single(m => m.Name == "Publish" && m.GetParameters().Length == 1);

        var parameter = Assert.Single(method.GetParameters());
        Assert.Equal(typeof(NewLife.IQC.Web.Dtos.PublishPlanDto), parameter.ParameterType);
    }
}
