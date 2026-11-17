using System;
using Microsoft.AspNetCore.Http;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 当前登录用户的解析入口（宿主无关抽象）。
/// </summary>
/// <remarks>
/// 这是业务 API 与「魔方宿主形态」之间唯一的接缝。
/// 现有实现 <see cref="CubeCurrentUserProvider"/> 同时适配：
/// <list type="bullet">
/// <item>WebAPI 版魔方（<c>NewLife.Cube</c>）：用户态来自 <c>Authorization: Bearer</c> 令牌；</item>
/// <item>MVC 版魔方（<c>NewLife.Cube.Core</c>）：用户态来自 <c>.Cube.Session</c> 会话 Cookie。</item>
/// </list>
/// 两者底层的 <c>ManagerProviderHelper.TryLogin</c> 都会按需从请求头或会话中取，故一个实现即可覆盖。
/// 若将来更换认证机制，只需新写一个实现并在 <c>Program.cs</c> 注册，业务控制器无需改动。
/// </remarks>
public interface ICurrentUserProvider
{
    /// <summary>解析当前请求的登录用户。</summary>
    /// <param name="context">当前 HTTP 上下文；可为 null（单测等无请求场景）。</param>
    /// <returns>登录用户快照；未登录或上下文缺失时返回 null。</returns>
    CurrentUser GetCurrentUser(HttpContext context);
}
