using System;
using Microsoft.AspNetCore.Http;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 从 HTTP 上下文取当前用户的便捷入口。
/// </summary>
/// <remarks>
/// <para>为什么不用构造函数注入：业务控制器在单元测试里是直接 <c>new XxxController()</c> 的（数十处），
/// 加构造参数会让这些测试全部编译失败。改为从 <see cref="HttpContext.RequestServices"/> 按需取实现，
/// 取不到时退回默认实现，既保持零参构造，也保证单测（<c>HttpContext</c> 为 null）安全返回 null。</para>
/// </remarks>
public static class CurrentUserAccessor
{
    /// <summary>容器未注册时的兜底实现。魔方形态（令牌/会话）差异由它内部适配。</summary>
    private static readonly ICurrentUserProvider Default = new CubeCurrentUserProvider();

    /// <summary>解析当前请求的登录用户。</summary>
    /// <param name="context">当前 HTTP 上下文；可为 null。</param>
    /// <returns>登录用户快照；未登录或上下文缺失时返回 null。</returns>
    public static CurrentUser Get(HttpContext context)
    {
        if (context == null) return null;

        var provider = context.RequestServices?.GetService(typeof(ICurrentUserProvider)) as ICurrentUserProvider
                       ?? Default;
        return provider.GetCurrentUser(context);
    }

    /// <summary>取操作人显示名，用于留痕字段。</summary>
    /// <param name="context">当前 HTTP 上下文；可为 null。</param>
    /// <returns>操作人显示名；未登录时返回 null。</returns>
    public static String GetOperatorName(HttpContext context) => Get(context)?.OperatorName;
}
