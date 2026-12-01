using System;
using Microsoft.AspNetCore.Http;
using NewLife.Cube;
using NewLife.Model;
using XCode.Membership;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 基于魔方（NewLife.Cube）登录态的用户解析实现。
/// </summary>
/// <remarks>
/// <para>★ 本文件是本项目**唯一**直接接触魔方认证类型的业务侧代码（另有 <c>Program.cs</c> 的宿主装配）。</para>
/// <para>切换魔方形态时无需改动它：<c>ManagerProviderHelper.TryLogin</c> 在 WebAPI 版与 MVC 版中签名一致，
/// 且两者都会自动适配各自的用户态载体（Bearer 令牌 / 会话 Cookie）。已实测：把 csproj 的
/// <c>NewLife.Cube.Core</c> 换成 <c>NewLife.Cube</c> 后，业务层连同本文件 0 警告 0 错误。</para>
/// </remarks>
public sealed class CubeCurrentUserProvider : ICurrentUserProvider
{
    /// <summary>解析当前请求的登录用户。</summary>
    /// <param name="context">当前 HTTP 上下文；可为 null（单测等无请求场景）。</param>
    /// <returns>登录用户快照；未登录或上下文缺失时返回 null。</returns>
    public CurrentUser GetCurrentUser(HttpContext context)
    {
        if (context == null) return null;

        // ManageProvider.Provider 在未初始化 Membership 时可能为 null，显式判空避免单测环境 NRE。
        var provider = ManageProvider.Provider;
        if (provider == null) return null;

        IManageUser user;
        try
        {
            user = ManagerProviderHelper.TryLogin(provider, context);
        }
        catch
        {
            // 无请求上下文/未配置认证的极端场景（如直接 new 控制器跑单测）按未登录处理，不向上抛。
            return null;
        }
        if (user == null) return null;

        // IManageUser 只有 ID/Name（Cube 框架属性名仍是 ID，不要跟着业务实体改成 Id）；显示名在 IUser 上，取不到时回退登录名。
        // ★ 不要升级到 NewLife.Core 12.1：该版本接口改名为 Id，而 XCode 12.3 的 User 仍只实现 ID，
        //   运行期 UseCube → EntityFactory.InitAll 会抛 TypeLoadException（get_Id 无实现）。
        var displayName = user is IUser iuser && !String.IsNullOrWhiteSpace(iuser.DisplayName)
            ? iuser.DisplayName
            : user.Name;

        // 业务权限点交给 Cube 的菜单权限解析（角色管理里配什么就是什么），解析不出时置 resolved=false 走角色名回退
        var permissions = IqcPermissionCatalog.Resolve(user, out var resolved);

        return new CurrentUser
        {
            Id = user.ID,
            Name = user.Name,
            DisplayName = displayName,
            // GetRoleNames 返回 IList<String>，复制成数组以满足 IReadOnlyList<String>。
            Roles = [.. IqcAccessPolicy.GetRoleNames(user)],
            DepartmentName = IqcAccessPolicy.GetDepartmentName(user),
            Permissions = permissions,
            PermissionsResolved = resolved,
        };
    }
}
