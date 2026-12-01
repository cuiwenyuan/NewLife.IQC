using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.Cube;
using NewLife.Log;
using NewLife.Model;
using XCode.Membership;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 一个业务权限点对应的 Cube 权限资源（隐藏菜单）。
/// </summary>
/// <param name="Permission">业务权限点。</param>
/// <param name="MenuName">Cube <c>Menu.Name</c>，全局唯一，带 <c>IQC_</c> 前缀避免与框架菜单混淆。</param>
/// <param name="DisplayName">后台「角色管理」里显示的权限项名称。</param>
/// <param name="Flag">执行该动作所需的 <see cref="PermissionFlags"/> 位。</param>
/// <param name="Sort">菜单排序号，统一排在框架菜单之后。</param>
public sealed record IqcPermissionResource(IqcPermission Permission, String MenuName, String DisplayName, PermissionFlags Flag, Int32 Sort);

/// <summary>
/// IQC 权限点与 Cube 权限资源的映射，以及「当前用户拥有哪些业务权限点」的解析。
/// </summary>
/// <remarks>
/// <para>★ 权限模型完全复用魔方，不自建角色/授权表：</para>
/// <list type="number">
/// <item>每个业务权限点在 <c>Menu</c> 表登记一条**隐藏菜单**（Visible=false）作为权限资源；</item>
/// <item>角色授权写在 <c>Role.Permission</c> 字符串里，格式 <c>菜单ID#权限位</c>，例如 <c>52#4</c> 表示拥有 52 号菜单的「修改」位；</item>
/// <item>判断权限用魔方用户实体的 <see cref="User.Has(IMenu, PermissionFlags[])"/>，它会把用户的全部角色合并后判断，
/// 与框架自己的授权过滤器走同一条逻辑，因此「页面能看到」和「接口能调通」不会打架。</item>
/// </list>
/// <para>因此「谁能审核」「谁能删单」这类问题，答案在 <b>Cube 后台 → 角色管理</b> 里，改配置即生效，不需要改代码、不需要重启（角色权限走实体缓存，权限变更后刷新页面即可）。</para>
/// <para>★ 兼容策略：菜单尚未登记（首次部署、或自动登记失败）时视为「权限体系未就绪」，
/// 由 <see cref="CurrentUser"/> 回退到 <see cref="IqcAccessPolicy"/> 的角色名映射，避免上线即把所有人锁死；
/// 只要有一条菜单存在，就进入严格模式 —— 用户在 Cube 里没被授权的动作一律 403。</para>
/// </remarks>
public static class IqcPermissionCatalog
{
    /// <summary>菜名前缀。所有 IQC 权限资源都以它开头，便于在菜单列表里识别与批量维护。</summary>
    public const String MenuNamePrefix = "IQC_";

    /// <summary>权限子项定义。与魔方框架菜单保持同一写法，管理员在后台看到的勾选项就是「查看/添加/修改/删除」。</summary>
    private const String MenuPermissionItems = "1#查看,2#添加,4#修改,8#删除";

    /// <summary>全部权限资源。新增业务权限点时在此登记一行即可。</summary>
    public static IReadOnlyList<IqcPermissionResource> All { get; } =
    [
        new(IqcPermission.CreateOrder,         MenuNamePrefix + "CreateOrder",         "IQC 创建检验单",       PermissionFlags.Update, 9001),
        new(IqcPermission.EnterResult,         MenuNamePrefix + "EnterResult",         "IQC 录入检验结果",     PermissionFlags.Update, 9002),
        new(IqcPermission.SubmitOrder,         MenuNamePrefix + "SubmitOrder",         "IQC 提交检验单",       PermissionFlags.Update, 9003),
        new(IqcPermission.DeleteOrder,         MenuNamePrefix + "DeleteOrder",         "IQC 删除检验单",       PermissionFlags.Delete, 9004),
        new(IqcPermission.ReviewDisposition,   MenuNamePrefix + "ReviewDisposition",   "IQC 审核处置结论",     PermissionFlags.Update, 9005),
        new(IqcPermission.ManageRectification, MenuNamePrefix + "ManageRectification", "IQC 整改登记与验证",   PermissionFlags.Update, 9006),
        new(IqcPermission.ConfigurePlan,       MenuNamePrefix + "ConfigurePlan",       "IQC 配置基础数据",     PermissionFlags.Update, 9007),
        new(IqcPermission.SendReport,          MenuNamePrefix + "SendReport",          "IQC 发送检验报告",     PermissionFlags.Update, 9008),
        new(IqcPermission.ViewReport,          MenuNamePrefix + "ViewReport",          "IQC 查看内部报告",     PermissionFlags.Detail, 9009),
        new(IqcPermission.ViewSupplierReport,  MenuNamePrefix + "ViewSupplierReport",  "IQC 查看供应商报告",   PermissionFlags.Detail, 9010),
        new(IqcPermission.SystemAdmin,         MenuNamePrefix + "SystemAdmin",         "IQC 系统管理",         PermissionFlags.Update, 9011)
    ];

    /// <summary>按权限点取资源定义。</summary>
    /// <param name="permission">业务权限点。</param>
    /// <returns>资源定义；未登记时返回 null。</returns>
    public static IqcPermissionResource Find(IqcPermission permission) => All.FirstOrDefault(e => e.Permission == permission);

    /// <summary>
    /// 解析当前用户在 Cube 里被授予的业务权限点。
    /// </summary>
    /// <param name="user">Cube 当前用户。</param>
    /// <param name="resolved">是否已进入「以 Cube 授权为准」的严格模式（至少一条权限资源菜单存在）。</param>
    /// <returns>拥有的业务权限点集合；未登录或用户不支持角色时为空集合。</returns>
    public static IReadOnlySet<IqcPermission> Resolve(IManageUser user, out Boolean resolved)
    {
        var result = new HashSet<IqcPermission>();
        resolved = false;

        // 角色权限只能在 XCode 用户实体上判定（与 IqcAccessPolicy 取角色名同一个前提）。
        // 换成别的 IManageUser 实现时宁可判不出来走回退，也不要静默放行或静默拒绝。
        if (user is not User xuser) return result;

        foreach (var item in All)
        {
            var menu = Menu.FindByName(item.MenuName);
            if (menu == null) continue;

            // 只要有一条资源菜单存在，就说明权限体系已登记，后续一律以 Cube 授权为准
            resolved = true;

            if (xuser.Has(menu, item.Flag)) result.Add(item.Permission);
        }

        return result;
    }

    /// <summary>
    /// 幂等登记全部权限资源菜单（隐藏，仅供角色授权使用）。
    /// </summary>
    /// <returns>本次新建的菜单条数；已存在的不计。</returns>
    /// <remarks>
    /// <para>由 <see cref="IqcPermissionMenuHostedService"/> 在应用启动后调用。任何异常都被吞掉并记日志 ——
    /// 权限登记失败不应该阻止系统启动（此时会自动回退到角色名映射）。</para>
    /// <para>★ 新登记的资源默认谁都没有。为避免「登记完新资源，现存管理员立刻全部 403」，
    /// 新建后立即给<b>已经持有「全部权限」(-1) 的角色</b>补授这些资源；没有 -1 的角色保持原样，
    /// 由管理员在「角色管理」里按需勾选。</para>
    /// </remarks>
    public static Int32 EnsureMenus()
    {
        var created = 0;
        var createdIds = new List<Int32>();
        try
        {
            // 菜单走实体缓存，先清一次避免读到旧快照（首次部署时表是空的）
            Menu.Meta.Cache?.Clear(null, true);

            foreach (var item in All)
            {
                if (Menu.FindByName(item.MenuName) != null) continue;

                var menu = new Menu
                {
                    Name = item.MenuName,
                    DisplayName = item.DisplayName,
                    // 无实际页面：这些菜单只作为权限资源存在，不渲染到导航
                    Url = "",
                    ParentId = 0,
                    Visible = false,
                    Sort = item.Sort,
                    Permission = MenuPermissionItems,
                    Remark = "IQC 业务权限点（代码自动登记）。请在「角色管理」中给角色勾选对应权限位后再使用。",
                };
                menu.Insert();
                created++;
                // 魔方框架实体的主键属性自 Cube 6.16.2026.1128-beta 起也迁到 Id（ID 已标记过时）
                if (menu.Id > 0) createdIds.Add(menu.Id);
            }

            if (created > 0)
            {
                Menu.Meta.Cache?.Clear(null, true);
                XTrace.WriteLine("[IQC] 已登记 {0} 个业务权限资源菜单（隐藏），请到 Cube 后台「角色管理」授权", created);

                var roles = GrantToFullPermissionRoles(createdIds);
                if (roles > 0) XTrace.WriteLine("[IQC] 已为 {0} 个全权限角色补授新建的权限资源", roles);
            }
        }
        catch (Exception ex)
        {
            XTrace.WriteException(ex);
            XTrace.WriteLine("[IQC] 业务权限菜单登记失败，本次启动回退到角色名映射（IqcAccessPolicy）");
        }

        return created;
    }

    /// <summary>
    /// 给已持有「全部权限」(-1) 的角色补授新建的权限资源。
    /// </summary>
    /// <param name="menuIds">本次新建的菜单编号。</param>
    /// <returns>被修改的角色数。</returns>
    /// <remarks>
    /// 判定标准是「权限串里存在任意一个 <c>#-1</c>」：魔方里把某个资源勾成「全部权限」时存的就是 -1，
    /// 这类角色本来就是「给我所有能给的」。没有 -1 的角色不动 —— 自动扩张普通角色的授权属于越权。
    /// 若管理员后来手工收紧了全权限角色，本方法只在<b>新建菜单</b>时生效，不会反复补授。
    /// </remarks>
    private static Int32 GrantToFullPermissionRoles(IList<Int32> menuIds)
    {
        if (menuIds == null || menuIds.Count == 0) return 0;

        var changed = 0;
        foreach (var role in Role.FindAll())
        {
            var text = role.Permission;
            if (String.IsNullOrWhiteSpace(text)) continue;

            var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (!parts.Any(e => e.EndsWith("#-1", StringComparison.Ordinal))) continue;

            // 已有授权的资源编号，避免重复追加
            var owned = new HashSet<Int32>();
            foreach (var part in parts)
            {
                var idx = part.IndexOf('#');
                if (idx <= 0) continue;
                if (Int32.TryParse(part[..idx], out var id)) owned.Add(id);
            }

            var missing = menuIds.Where(e => e > 0 && !owned.Contains(e)).ToList();
            if (missing.Count == 0) continue;

            role.Permission = text.TrimEnd(',') + "," + String.Join(",", missing.Select(e => e + "#-1"));
            role.Save();
            changed++;
            XTrace.WriteLine("[IQC] 角色 {0} 补授 {1} 个业务权限资源", role.Name, missing.Count);
        }

        if (changed > 0) Role.Meta.Cache?.Clear(null, true);

        return changed;
    }
}
