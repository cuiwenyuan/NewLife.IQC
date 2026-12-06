using System;
using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>重算归族运维页（Doc/18 P1）：按物料组映射给空缺料号补产品族。</summary>
/// <remarks>
/// <para>从 ItemMasterController 拆出独立控制器，使「一页一控制器」与皮肤路由约定一致（Doc/21）。</para>
/// <para>重算会改写物料主数据的产品族归属，按「配置基础数据」把关：迁移前该动作只要求登录，
/// 这里收紧到 <see cref="IqcPermission.ConfigurePlan"/>（QE / 主管 / 管理员），与同类主数据维护页口径统一。</para>
/// </remarks>
[BasicsArea]
[Menu(72, true, Icon = "fa-refresh")]
[DisplayName("重算归族")]
public class FamilyRecalcController : IqcOpsController
{
    /// <summary>本页唯一的写动作涉及的业务权限点。</summary>
    protected override IqcPermission[] WritePermissions => [IqcPermission.ConfigurePlan];

    /// <summary>菜单入口：跳到皮肤 SPA 同名路由。</summary>
    /// <returns>重定向到 /Basics/FamilyRecalc。</returns>
    [HttpGet]
    [EntityAuthorize]
    public ActionResult Index() => Redirect("/Basics/FamilyRecalc");

    /// <summary>执行重算：只填空缺 ProductFamilyId，不覆盖人工归属。</summary>
    /// <returns>重算统计。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Recalc()
    {
        if (!Confirmed("Recalc")) return Json(400, ConfirmHint("重算归族"));

        try
        {
            var result = new MasterDataSyncService().RecalculateItemFamilies();
            return Json(0,
                $"重算完成：待归 {result.Pending}，成功归族 {result.Mapped}，未命中映射 {result.NoMap}（补映射后可再次重算）",
                result);
        }
        catch (Exception ex)
        {
            return Json(500, $"重算失败：{ex.Message}");
        }
    }
}
