using System;
using Microsoft.AspNetCore.Http;
using NewLife.IQC.Web.Security;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 令牌 Cookie 桥单测：切到魔方 WebAPI 版后，浏览器导航打开的后台运维页靠它把
/// <c>iqc_at</c> Cookie 还原成 <c>Authorization: Bearer</c>。
/// </summary>
public class TokenCookieBridgeTests
{
    private static DefaultHttpContext CreateContext(String cookieToken, String authorization = null, String secFetchSite = null)
    {
        var context = new DefaultHttpContext();
        if (!String.IsNullOrEmpty(cookieToken))
            context.Request.Headers.Cookie = $"{TokenCookieBridgeMiddleware.CookieName}={cookieToken}";
        if (!String.IsNullOrEmpty(authorization))
            context.Request.Headers.Authorization = authorization;
        if (!String.IsNullOrEmpty(secFetchSite))
            context.Request.Headers["Sec-Fetch-Site"] = secFetchSite;

        return context;
    }

    [Fact(DisplayName = "令牌桥：有 Cookie 且同源导航时还原成 Bearer 头")]
    public void Apply_SameOrigin_InjectsBearer()
    {
        var context = CreateContext("abc123", secFetchSite: "same-origin");

        TokenCookieBridgeMiddleware.Apply(context);

        Assert.Equal("Bearer abc123", context.Request.Headers.Authorization.ToString());
    }

    [Fact(DisplayName = "令牌桥：缺 Sec-Fetch-Site 时按同源处理（老浏览器/非浏览器客户端）")]
    public void Apply_NoSecFetchSite_InjectsBearer()
    {
        var context = CreateContext("abc123");

        TokenCookieBridgeMiddleware.Apply(context);

        Assert.Equal("Bearer abc123", context.Request.Headers.Authorization.ToString());
    }

    [Fact(DisplayName = "令牌桥：请求已带 Authorization 时不覆盖")]
    public void Apply_ExistingHeader_Kept()
    {
        var context = CreateContext("cookie-token", authorization: "Bearer header-token", secFetchSite: "same-origin");

        TokenCookieBridgeMiddleware.Apply(context);

        Assert.Equal("Bearer header-token", context.Request.Headers.Authorization.ToString());
    }

    [Fact(DisplayName = "令牌桥：跨站与同站来源不注入，避免被第三方借 Cookie 发请求")]
    public void Apply_CrossSite_NotInjected()
    {
        var crossSite = CreateContext("abc123", secFetchSite: "cross-site");
        TokenCookieBridgeMiddleware.Apply(crossSite);
        Assert.Equal(String.Empty, crossSite.Request.Headers.Authorization.ToString());

        var sameSite = CreateContext("abc123", secFetchSite: "same-site");
        TokenCookieBridgeMiddleware.Apply(sameSite);
        Assert.Equal(String.Empty, sameSite.Request.Headers.Authorization.ToString());
    }

    [Fact(DisplayName = "令牌桥：没有 Cookie 时不动请求")]
    public void Apply_NoCookie_Noop()
    {
        var context = CreateContext(null, secFetchSite: "same-origin");

        TokenCookieBridgeMiddleware.Apply(context);

        Assert.Equal(String.Empty, context.Request.Headers.Authorization.ToString());
    }
}
