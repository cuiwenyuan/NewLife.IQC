using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.Model;
using XCode.Membership;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// IQC 角色权限策略。基于 Cube/XCode Membership 的用户与角色，不自建角色表。
/// 角色名兼容中文与英文写法，管理员角色拥有全部权限；供应商仅可查看报告。
/// </summary>
/// <remarks>
/// 供应商与 SupplierCode 的绑定约定：供应商账号所属 Cube 部门的名称（User.DepartmentName）即为 SupplierCode。
/// 该约定由用户确认，避免新增映射表；部门改名会导致可见范围变化，属于管理操作，需由管理员在 Cube 后台维护。
/// </remarks>
public static class IqcAccessPolicy
{
    private static readonly String[] AdminRoles = ["管理员", "系统管理员", "Admin", "SystemAdmin"];
    private static readonly String[] SupplierRoles = ["供应商", "Supplier", "Vendor"];

    private static readonly Dictionary<IqcPermission, String[]> RoleMap = new()
    {
        [IqcPermission.CreateOrder] = ["主管", "检验员", "Manager", "Inspector"],
        [IqcPermission.EnterResult] = ["主管", "检验员", "Manager", "Inspector"],
        [IqcPermission.SubmitOrder] = ["主管", "检验员", "Manager", "Inspector"],
        [IqcPermission.DeleteOrder] = ["主管", "Manager"],
        [IqcPermission.ReviewDisposition] = ["主管", "QE", "Manager"],
        [IqcPermission.ManageRectification] = ["主管", "QE", "Manager"],
        [IqcPermission.ConfigurePlan] = ["QE", "主管", "Manager"],
        [IqcPermission.SystemAdmin] = [],
        [IqcPermission.ViewReport] = ["主管", "QE", "检验员", "Manager", "Inspector"],
        [IqcPermission.ViewSupplierReport] = ["供应商", "Supplier", "Vendor", "主管", "QE", "管理员", "Admin"],
        [IqcPermission.SendReport] = ["主管", "QE", "Manager"]
    };

    /// <summary>获取用户角色名列表，兼容 User.RoleNames 与 IUser.RoleName。</summary>
    /// <param name="user">Cube 当前用户。</param>
    /// <returns>去空白后的角色名列表；无角色时返回空列表。</returns>
    public static IList<String> GetRoleNames(IManageUser user)
    {
        if (user == null) return new List<String>();

        if (user is User user2 && !String.IsNullOrWhiteSpace(user2.RoleNames))
            return user2.RoleNames.Split(',', ';', '，', '；')
                .Where(r => !String.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).ToList();

        if (user is IUser iuser && !String.IsNullOrWhiteSpace(iuser.RoleName))
            return [iuser.RoleName.Trim()];

        return new List<String>();
    }

    /// <summary>判断角色集合是否拥有指定业务权限。</summary>
    /// <param name="roleNames">角色名列表。</param>
    /// <param name="permission">业务权限点。</param>
    /// <returns>管理员恒为 true；其余角色按映射表判断。</returns>
    public static Boolean Has(IEnumerable<String> roleNames, IqcPermission permission)
    {
        var roles = roleNames?.Where(r => !String.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).ToList();
        if (roles == null || roles.Count == 0) return false;

        if (roles.Any(r => AdminRoles.Contains(r, StringComparer.OrdinalIgnoreCase))) return true;

        if (!RoleMap.TryGetValue(permission, out var allowed)) return false;
        return roles.Any(r => allowed.Contains(r, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>判断是否为供应商账号。</summary>
    /// <param name="roleNames">角色名列表。</param>
    /// <returns>命中供应商角色返回 true。</returns>
    public static Boolean IsSupplier(IEnumerable<String> roleNames)
    {
        var roles = roleNames?.Where(r => !String.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).ToList();
        return roles != null && roles.Any(r => SupplierRoles.Contains(r, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>取用户所属部门名称（本项目约定：供应商账号的部门名即 SupplierCode）。</summary>
    /// <param name="user">Cube 当前用户。</param>
    /// <returns>部门名称；非 XCode 用户或未设置部门时返回 null。</returns>
    public static String GetDepartmentName(IManageUser user) =>
        user is User user2 && !String.IsNullOrWhiteSpace(user2.DepartmentName)
            ? user2.DepartmentName.Trim()
            : null;

    /// <summary>取供应商账号绑定的 SupplierCode（Cube 部门名称）。</summary>
    /// <param name="user">Cube 当前用户。</param>
    /// <returns>部门名称；非 XCode 用户或未设置部门时返回 null。</returns>
    public static String GetSupplierCode(IManageUser user) => GetDepartmentName(user);
}
