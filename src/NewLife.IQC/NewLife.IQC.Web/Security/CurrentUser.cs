using System;
using System.Collections.Generic;
using System.Linq;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 当前登录用户的领域快照（不含任何 Cube/XCode 类型）。
/// </summary>
/// <remarks>
/// 存在的意义是**隔离宿主形态**：业务 API 只认这个快照，不直接依赖 <c>NewLife.Cube</c> 的
/// <c>IManageUser</c>/<c>ManageProvider</c>/<c>ManagerProviderHelper</c>。
/// 这样魔方用 WebAPI 版（令牌）还是 MVC 版（会话）都不影响业务层；
/// 将来若换掉魔方或改用别的认证方式，只需替换 <see cref="ICurrentUserProvider"/> 的实现。
/// </remarks>
public sealed class CurrentUser
{
    /// <summary>用户编号。取不到时为 0。</summary>
    public Int32 Id { get; init; }

    /// <summary>登录名。</summary>
    public String Name { get; init; }

    /// <summary>显示名（昵称）。未设置时回退为登录名。</summary>
    public String DisplayName { get; init; }

    /// <summary>角色名集合。已按分隔符拆分并去空白，可能为空集合但不会为 null。</summary>
    public IReadOnlyList<String> Roles { get; init; } = [];

    /// <summary>所属部门名。本项目约定：供应商账号的部门名即 SupplierCode。</summary>
    public String DepartmentName { get; init; }

    /// <summary>是否供应商账号（按角色名判定）。</summary>
    public Boolean IsSupplier => IqcAccessPolicy.IsSupplier(Roles);

    /// <summary>供应商编码（即部门名）；未绑定部门时返回 null。</summary>
    public String SupplierCode =>
        String.IsNullOrWhiteSpace(DepartmentName) ? null : DepartmentName.Trim();

    /// <summary>用于留痕的操作人显示文本：优先显示名，其次登录名。</summary>
    public String OperatorName =>
        String.IsNullOrWhiteSpace(DisplayName) ? Name : DisplayName;

    /// <summary>判断是否拥有指定业务权限点。</summary>
    /// <param name="permission">业务权限点。</param>
    /// <returns>拥有权限返回 true。</returns>
    public Boolean HasPermission(IqcPermission permission) => IqcAccessPolicy.Has(Roles, permission);

    /// <summary>取角色名的逗号拼接串，便于写日志。</summary>
    /// <returns>角色名以英文逗号拼接；无角色时为空串。</returns>
    public String RoleText => Roles == null || Roles.Count == 0 ? String.Empty : String.Join(",", Roles.Where(r => !String.IsNullOrWhiteSpace(r)));
}
