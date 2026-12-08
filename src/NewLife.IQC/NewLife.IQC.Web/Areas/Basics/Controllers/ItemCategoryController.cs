using System;
using System.ComponentModel;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 产品分类维护页（Doc/13 v2.0）：检验员维护分类，QE 绑定分类上的三张默认模板。
/// </summary>
/// <remarks>
/// <para>权限两层：分类 CRUD = <see cref="IqcPermission.EnterResult"/>；模板绑定 = <see cref="IqcPermission.ConfigurePlan"/>。
/// 页面由 IQC 自建皮肤承载，动作内只提供 <c>/api/Basics/ItemCategory/*</c> JSON。</para>
/// <para>分类不允许物理删除——被料号引用后删除会留下悬空 Id，前端只能停用。</para>
/// </remarks>
[BasicsArea]
[Menu(92, true, Icon = "fa-tags")]
[DisplayName("产品分类")]
public class ItemCategoryController : IqcOpsController
{
    private readonly ItemCategoryService _service = new();

    /// <summary>本页写操作涉及的业务权限点。</summary>
    protected override IqcPermission[] WritePermissions => [IqcPermission.EnterResult, IqcPermission.ConfigurePlan];

    /// <summary>菜单入口：跳到皮肤 SPA 同名路由。</summary>
    /// <returns>重定向到 /Basics/ItemCategory。</returns>
    [HttpGet]
    [EntityAuthorize]
    public ActionResult Index() => Redirect("/Basics/ItemCategory");

    /// <summary>取分类列表与能力位（canWrite / canBindPlans）。</summary>
    /// <returns>分类列表与权限能力位。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Board()
    {
        var plans = InspectPlan.FindAll()
            .Where(e => e.Status == PlanBindingService.StatusPublished && e.Enable)
            .OrderBy(e => e.PlanCode).ThenByDescending(e => e.Version)
            .Select(e => new { e.Id, e.PlanCode, e.Category, e.Version, Title = e.Title })
            .ToList();

        return Json(0, null, new
        {
            Categories = _service.GetAll(),
            Plans = plans,
            CanWrite = CanWrite,
            CanBindPlans = HasIqcPermission(IqcPermission.ConfigurePlan)
        });
    }

    /// <summary>新建或改名分类（改名级联刷新料号冗余名）。</summary>
    /// <param name="dto">分类字段。</param>
    /// <returns>保存后的分类 Id。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Save([FromBody] ItemCategorySaveDto dto)
    {
        if (dto == null || String.IsNullOrWhiteSpace(dto.Name)) return Json(400, "产品分类名称必填");

        var entity = _service.Save(dto);
        return Json(0, "已保存", new { entity.Id, entity.Name });
    }

    /// <summary>停用/启用分类（禁止物理删除）。</summary>
    /// <param name="dto">分类 Id 与目标状态。</param>
    /// <returns>操作结果。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult SetEnable([FromBody] ItemCategoryEnableDto dto)
    {
        if (dto == null || dto.Id <= 0) return Json(400, "产品分类 Id 不能为空");
        if (!Confirmed(dto.Enable ? "Enable" : "Disable")) return Json(400, ConfirmHint(dto.Enable ? "启用" : "停用"));

        _service.SetEnable(dto.Id, dto.Enable);
        return Json(0, dto.Enable ? "已启用" : "已停用");
    }

    /// <summary>绑定分类的三张默认模板（0 = 清空该槽位）。</summary>
    /// <param name="dto">绑定请求。</param>
    /// <returns>操作结果。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult BindPlans([FromBody] ItemCategoryPlanDto dto)
    {
        if (dto == null || dto.Id <= 0) return Json(400, "产品分类 Id 不能为空");

        _service.BindPlans(dto);
        return Json(0, "默认模板已保存");
    }

    /// <summary>重算全部料号的分类冗余名（手工改库后的修复动作）。</summary>
    /// <returns>实际变更数。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult RefreshNames()
    {
        if (!Confirmed("RefreshNames")) return Json(400, ConfirmHint("刷新冗余名"));

        var result = _service.RefreshAllNames();
        return Json(0, $"已刷新 {result.Updated} 个料号", result);
    }
}

/// <summary>产品分类启停请求体。</summary>
public class ItemCategoryEnableDto
{
    /// <summary>分类 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>目标状态。</summary>
    public Boolean Enable { get; set; }
}
