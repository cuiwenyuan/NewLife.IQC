using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace NewLife.IQC.Web.Security;

/// <summary>令牌 Cookie 桥：把同源页面携带的 <c>iqc_at</c> Cookie 还原成 <c>Authorization: Bearer</c>。</summary>
/// <remarks>
/// <para>
/// 魔方切到 WebAPI 版后业务凭证是 Bearer 令牌，而<b>浏览器直接导航</b>（点后台菜单进
/// <c>/Basics/DataPull</c>、<c>/Basics/InspectPlanBinding</c>、<c>/Basics/DimensionSpecImport</c>）
/// 无法附加请求头，页面本身与页面内的 fetch 都会 401。
/// </para>
/// <para>
/// 前台 SPA 登录后把令牌同时写一份到 <c>iqc_at</c> Cookie（同源、非 HttpOnly、<c>SameSite=Lax</c>），
/// 本中间件在管道最前面把它还原成 Bearer 头，于是「后台页导航 + 页面内 fetch」与「SPA 的 XHR」
/// 走同一套认证，不需要给这些后台页单独开匿名。Cookie 不参与鉴权判断，令牌真伪仍由魔方校验。
/// </para>
/// <para>
/// 安全取舍：只在缺少 <c>Authorization</c> 头时注入；<c>Sec-Fetch-Site</c> 为 <c>cross-site</c>
/// 或 <c>same-site</c> 时一律不注入，避免被第三方站点借 Cookie 发起请求。
/// </para>
/// </remarks>
public sealed class TokenCookieBridgeMiddleware
{
    /// <summary>承载业务令牌的 Cookie 名（与前端 <c>stores/auth.ts</c> 保持一致）。</summary>
    public const String CookieName = "iqc_at";

    private readonly RequestDelegate _next;

    /// <summary>构造中间件。</summary>
    /// <param name="next">管道中的下一个中间件。</param>
    public TokenCookieBridgeMiddleware(RequestDelegate next) => _next = next ?? throw new ArgumentNullException(nameof(next));

    /// <summary>请求进入时先做令牌还原，再交给后续管道。</summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <returns>管道执行任务。</returns>
    public Task InvokeAsync(HttpContext context)
    {
        Apply(context);
        return _next(context);
    }

    /// <summary>把 Cookie 中的令牌还原为 <c>Authorization</c> 头。</summary>
    /// <param name="context">当前 HTTP 上下文；为 null 时直接返回。</param>
    /// <remarks>已有 Authorization 头、没有 Cookie、或来源被判定为跨站时都不动请求。</remarks>
    public static void Apply(HttpContext context)
    {
        if (context == null) return;

        var headers = context.Request.Headers;
        if (!String.IsNullOrEmpty(headers.Authorization)) return;
        if (!context.Request.Cookies.TryGetValue(CookieName, out var token) || String.IsNullOrEmpty(token)) return;

        // Sec-Fetch-Site 缺省（老浏览器、curl 等非浏览器客户端）按同源处理：
        // 跨站的 XHR 本来就被 SameSite=Lax 挡住，顶层 GET 导航的响应也不可被第三方读取。
        var site = headers["Sec-Fetch-Site"].ToString();
        if (site == "cross-site" || site == "same-site") return;

        headers.Authorization = "Bearer " + token;
    }
}
