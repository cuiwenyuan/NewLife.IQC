using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Filters;

/// <summary>
/// IQC 业务权限授权过滤器。通过 <see cref="ICurrentUserProvider"/> 取当前用户（宿主无关），
/// 再判断其是否拥有所需业务权限点。
/// </summary>
/// <remarks>
/// <para>与魔方 EntityAuthorizeAttribute 叠加使用：后者负责「是否已登录」，本特性负责「能否执行该动作」。</para>
/// <para>权限结论由 <see cref="CurrentUser.HasPermission"/> 给出：Cube 授权已就绪时以<b>角色管理里勾选的权限位</b>为准，
/// 尚未就绪（首次部署、权限资源菜单未登记）时回退到 <see cref="IqcAccessPolicy"/> 的角色名映射。
/// 本特性不关心走哪条路，只拿最终结论。</para>
/// <para>不直接复用 EntityAuthorize(PermissionFlags) 的原因：魔方仅有五个粗粒度权限位，无法区分审核/提交/报告发送；
/// 本项目把每个业务动作映射成一条隐藏菜单（<see cref="IqcPermissionCatalog"/>），既保留了魔方的授权模型，
/// 又能表达细粒度动作。</para>
/// <para>本特性**不引用任何 NewLife.Cube 类型**：用户态解析收敛在 <see cref="CurrentUserAccessor"/>，
/// 因此魔方切 WebAPI 版（令牌）或 MVC 版（会话）都不需要改这里。</para>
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

        // 允许匿名访问的端点跳过检查，语义与魔方 EntityAuthorizeAttribute 一致
        if (context.ActionDescriptor is ControllerActionDescriptor descriptor &&
            (descriptor.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute), true) ||
             descriptor.ControllerTypeInfo.IsDefined(typeof(AllowAnonymousAttribute), true))) return;

        var user = CurrentUserAccessor.Get(context.HttpContext);
        if (user == null)
        {
            context.Result = new JsonResult(new { code = 401, message = "未登录或会话已过期" }) { StatusCode = 401 };
            return;
        }

        if (!user.HasPermission(Permission))
        {
            context.Result = new JsonResult(new { code = 403, message = $"当前账号无权执行该操作（缺少权限 {Permission}）" }) { StatusCode = 403 };
        }
    }
}
