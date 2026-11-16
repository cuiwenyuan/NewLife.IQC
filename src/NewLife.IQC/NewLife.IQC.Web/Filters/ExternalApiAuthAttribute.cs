using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Filters;

/// <summary>
/// 外部系统接口认证过滤器：校验 appId + Token + IP 白名单，不依赖 Cube 会话。
/// </summary>
/// <remarks>
/// 仅用于 <c>/api/integrations/*</c> 外部接口控制器；内部业务 API 仍使用 EntityAuthorize + IqcPermission。
/// 客户端 IP 取自 HttpContext.Connection.RemoteIpAddress；若部署在反向代理后，须在 Program.cs 启用 ForwardedHeaders。
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class ExternalApiAuthAttribute : Attribute, IAuthorizationFilter
{
    /// <summary>授权发生时触发。校验不通过返回 401。</summary>
    /// <param name="context">授权过滤器上下文。</param>
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        // 允许匿名访问的端点跳过检查（契约与 IqcPermissionAttribute 一致）
        if (context.ActionDescriptor is ControllerActionDescriptor descriptor &&
            (descriptor.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute), true) ||
             descriptor.ControllerTypeInfo.IsDefined(typeof(AllowAnonymousAttribute), true))) return;

        var options = context.HttpContext.RequestServices.GetService<IOptions<ExternalApiOptions>>()?.Value;
        var request = context.HttpContext.Request;
        var appId = request.Headers[ExternalApiAuthenticator.AppIdHeader].ToString();
        var token = request.Headers[ExternalApiAuthenticator.TokenHeader].ToString();
        var clientIp = context.HttpContext.Connection.RemoteIpAddress?.ToString();

        if (!ExternalApiAuthenticator.TryAuthenticate(options, appId, token, clientIp, out var error))
        {
            context.Result = new JsonResult(new { code = 401, message = error ?? "外部接口认证失败" }) { StatusCode = 401 };
        }
    }
}
