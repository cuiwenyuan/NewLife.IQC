using System;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Security;

/// <summary>审计上下文中间件：把「当前请求的登录用户 + 来源 IP」压入 <see cref="AuditContext"/>。</summary>
/// <remarks>
/// <para>放在管道最前面（<c>UseCube</c> 之前），因此 SPA 业务接口、魔方后台维护页、外部接口三条链路
/// 都能拿到同一份审计身份；请求结束自动还原，不会串到别的请求。</para>
/// <para>这里只做「尽力而为」的解析：拿不到登录用户时压入系统身份，绝不抛异常 ——
/// 留痕字段缺失不应该让业务请求失败。</para>
/// </remarks>
public sealed class AuditContextMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>构造中间件。</summary>
    /// <param name="next">管道中的下一个中间件。</param>
    public AuditContextMiddleware(RequestDelegate next) => _next = next ?? throw new ArgumentNullException(nameof(next));

    /// <summary>请求进入时压入审计身份，响应完成后还原。</summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <returns>管道执行任务。</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var ip = ResolveClientIp(context);
        var user = CurrentUserAccessor.Get(context);
        var audit = user == null
            ? AuditUser.Create(0, null, ip)
            : AuditUser.Create(user.Id, user.OperatorName, ip);

        // 必须 await：若直接 return _next(context)，using 会在管道跑完之前就释放掉上下文
        using (AuditContext.Push(audit))
            await _next(context);
    }

    /// <summary>取客户端 IP（IPv4 归一化，回环地址统一为 127.0.0.1）。</summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <returns>IP 文本；取不到时返回 null。</returns>
    /// <remarks>
    /// 部署在反向代理之后时，必须先在 <c>Program.cs</c> 启用 <c>ForwardedHeaders</c>，
    /// 届时 <c>RemoteIpAddress</c> 已是真实客户端地址。**不要**直接读 <c>X-Forwarded-For</c> 头：
    /// 未启用代理信任时该头可被客户端伪造，会把审计 IP 写成任意值。
    /// </remarks>
    public static String ResolveClientIp(HttpContext context)
    {
        var address = context?.Connection?.RemoteIpAddress;
        if (address == null) return null;

        // 双栈监听时 IPv4 连接会表现为 ::ffff:127.0.0.1，转回 IPv4 便于阅读与比对白名单
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();

        // 回环统一写成 127.0.0.1：本机联调时 ::1 与 127.0.0.1 混用会让日志看起来像两个人
        if (IPAddress.IsLoopback(address)) address = IPAddress.Loopback;

        return address.ToString();
    }
}
