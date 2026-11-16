using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using NewLife.Cube;
using NewLife.IQC.Web.Security;
using XCode.Membership;

namespace NewLife.IQC.Web.Filters;

/// <summary>
/// IQC 业务权限授权过滤器。复用 Cube 内置认证解析当前用户（Header Bearer / Cookie），
/// 再按 IqcAccessPolicy 的角色映射判断细粒度权限点。
/// </summary>
/// <remarks>
/// 与 Cube EntityAuthorizeAttribute 叠加使用：后者负责「是否已登录」，本特性负责「角色能否执行该动作」。
/// 不直接复用 EntityAuthorize(PermissionFlags) 的原因：Cube 仅有五个粗粒度权限位，无法区分审核/提交/报告发送。
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class IqcPermissionAttribute : Attribute, IAuthorizationFilter
{
    /// <summary>要求的业务权限点。</summary>
    public IqcPermission Permission { get; }

    /// <summary>实例化业务权限特性。</summary>
    /// <param name="permission">要求的业务权限点。</param>
    public IqcPermissionAttribute(IqcPermission permission) => Permission = permission;

    /// <summary>授权发生时触发。未登录返回 401，已登录但无权限返回 403。</summary>
    /// <param name="context">授权过滤器上下文。</param>
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        // 允许匿名访问的端点跳过检查，语义与 Cube EntityAuthorizeAttribute 一致
        if (context.ActionDescriptor is ControllerActionDescriptor descriptor &&
            (descriptor.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute), true) ||
             descriptor.ControllerTypeInfo.IsDefined(typeof(AllowAnonymousAttribute), true))) return;

        var user = ManagerProviderHelper.TryLogin(ManageProvider.Provider, context.HttpContext);
        if (user == null)
        {
            context.Result = new JsonResult(new { code = 401, message = "未登录或会话已过期" }) { StatusCode = 401 };
            return;
        }

        var roles = IqcAccessPolicy.GetRoleNames(user);
        if (!IqcAccessPolicy.Has(roles, Permission))
        {
            context.Result = new JsonResult(new { code = 403, message = $"当前角色无权执行该操作（需要 {Permission}）" }) { StatusCode = 403 };
        }
    }
}
