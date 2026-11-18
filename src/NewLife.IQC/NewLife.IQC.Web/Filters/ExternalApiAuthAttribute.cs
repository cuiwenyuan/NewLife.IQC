using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NewLife.IQC.Entities.Audit;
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
        // 认证用原始地址：白名单可能只登记了 ::1，归一化会改变匹配结果
        var clientIp = context.HttpContext.Connection.RemoteIpAddress?.ToString();

        if (!ExternalApiAuthenticator.TryAuthenticate(options, appId, token, clientIp, out var error))
        {
            context.Result = new JsonResult(new { code = 401, message = error ?? "外部接口认证失败" }) { StatusCode = 401 };
            return;
        }

        // 认证通过后把审计身份改写成接口账号：这批数据不是人录的，留痕要能一眼区分（Doc/14 §5.3）。
        // 不还原：同一请求内后续所有写入都属于这个应用，请求结束时由 AuditContextMiddleware 统一还原。
        // 留痕 IP 走中间件的归一化口径，避免同一台机器上出现 ::1 与 127.0.0.1 两种写法。
        AuditContext.Current = AuditUser.Create(0, "api:" + appId, AuditContextMiddleware.ResolveClientIp(context.HttpContext));
    }
}
