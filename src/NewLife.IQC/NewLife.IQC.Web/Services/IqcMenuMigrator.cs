using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.Log;
using XCode.Membership;

namespace NewLife.IQC.Web.Services;

/// <summary>把 IQC 自建运维页菜单校正到 Cube 皮肤 SPA 路由。</summary>
/// <remarks>
/// 菜单 ID 是角色权限串（<c>菜单ID#权限位</c>）的锚点，只改 Url / Visible / NewWindow，不删重建。
/// 必须在 <c>UseCube</c> 之后调用：菜单由 Cube 扫描控制器生成，先跑会被覆盖。方法幂等，已是目标值时不写库。
/// </remarks>
public static class IqcMenuMigrator
{
    /// <summary>业务控制器命名空间，与 BasicsArea 一致。</summary>
    public const String ControllerNamespace = "NewLife.IQC.Web.Areas.Basics.Controllers";

    /// <summary>自建运维页的目标路由（Doc/21 + Doc/13 v2.0 的产品分类、料号维护）。</summary>
    private static readonly Dictionary<String, String> Targets = new(StringComparer.OrdinalIgnoreCase)
    {
        [ControllerNamespace + ".DataPullController"] = "/Basics/DataPull",
        [ControllerNamespace + ".InspectPlanBindingController"] = "/Basics/InspectPlanBinding",
        [ControllerNamespace + ".DimensionSpecImportController"] = "/Basics/DimensionSpecImport",
        [ControllerNamespace + ".ItemMasterController"] = "/Basics/ItemMaster",
        [ControllerNamespace + ".ItemCategoryController"] = "/Basics/ItemCategory",
    };

    /// <summary>菜单显示名的目标值（Doc/04 §3.1 命名规则：一律用全称，与页面标题同口径）。</summary>
    /// <remarks>
    /// Cube 扫描控制器时只在「菜单不存在」时插入，已存在菜单的 <c>DisplayName</c> 不会跟着特性变；
    /// 所以改 <c>[DisplayName]</c> 后必须在这里补一条，否则库里还是老名字。
    /// 显示名不参与权限串（权限串是「菜单ID#权限位」），改它不影响授权。
    /// </remarks>
    private static readonly Dictionary<String, String> DisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        [ControllerNamespace + ".InspectPlanBindingController"] = "检验方案绑定",
    };

    /// <summary>把自建运维页菜单收回 SPA 路由并恢复可见。</summary>
    /// <returns>实际变更的菜单数。</returns>
    public static Int32 RestoreSpaMenus()
    {
        var count = 0;
        foreach (var menu in Menu.FindAll())
        {
            if (menu.FullName == null) continue;

            if (!Targets.TryGetValue(menu.FullName, out var url))
            {
                // 只校正显示名（无路由改动需求的页）
                if (DisplayNames.TryGetValue(menu.FullName, out var displayName) &&
                    !String.Equals(menu.DisplayName, displayName, StringComparison.Ordinal))
                {
                    menu.DisplayName = displayName;
                    if (menu.Update() > 0) count++;
                }
                continue;
            }

            var changed = false;
            if (!String.Equals(menu.Url, url, StringComparison.OrdinalIgnoreCase))
            {
                menu.Url = url;
                changed = true;
            }
            if (menu.NewWindow)
            {
                menu.NewWindow = false;
                changed = true;
            }
            if (!menu.Visible)
            {
                menu.Visible = true;
                changed = true;
            }
            if (DisplayNames.TryGetValue(menu.FullName, out var name) &&
                !String.Equals(menu.DisplayName, name, StringComparison.Ordinal))
            {
                menu.DisplayName = name;
                changed = true;
            }
            if (changed) count += menu.Update();
        }

        if (count > 0) XTrace.WriteLine("IQC 运维页菜单已收回 SPA 路由：{0} 项", count);
        return count;
    }

    /// <summary>删除 Cube 误把抽象基类当成控制器生成的菜单。</summary>
    /// <returns>删除的菜单数。</returns>
    public static Int32 RemovePhantomMenus()
    {
        var phantoms = Menu.FindAll()
            .Where(e => e.Name == "IqcOps" || e.FullName == ControllerNamespace + ".IqcOpsController")
            .ToList();

        var count = 0;
        foreach (var menu in phantoms) count += menu.Delete();

        if (count > 0) XTrace.WriteLine("已清理误生成的抽象基类菜单：{0} 项", count);
        return count;
    }
}
