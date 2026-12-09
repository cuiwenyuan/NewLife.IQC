using System;
using System.Collections.Generic;
using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;
using XCode.Membership;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 物料检验方案（带版本，发布后冻结只读）Cube 后台维护（Doc/06 下一步 §2）。
/// </summary>
/// <remarks>
/// 2026-12-09 增补发布闭环：以前方案本体在本页维护，发布动作却只在「检验方案绑定」页——
/// 建完方案不知道去哪发布。现在本页行内即可发布（<see cref="Publish"/>），
/// 与绑定页方案库 tab 同一服务 <see cref="PlanBindingService.Publish"/>，不另起炉灶。
/// </remarks>
[BasicsArea]
[Menu(57, true, Icon = "fa-check-square-o")]
[DisplayName("检验方案")]
public class InspectPlanController : EntityController<InspectPlan>
{
    static InspectPlanController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(InspectPlan.SortCode));
        ListFields.RemoveField(nameof(InspectPlan.Deleted));
        ListFields.RemoveField(nameof(InspectPlan.Enabled));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(InspectPlan.Deleted));
        AddFormFields.RemoveField(nameof(InspectPlan.Enabled));
        AddFormFields.RemoveField(nameof(InspectPlan.Enable));
        EditFormFields.RemoveField(nameof(InspectPlan.Deleted));
        EditFormFields.RemoveField(nameof(InspectPlan.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }

        // 表单候选值（Doc/06 §字段元数据）：类别/状态是固定词表，不再靠手打字符串。
        IqcFormFields.Options(AddFormFields, EditFormFields, nameof(InspectPlan.Category), Categories);
        IqcFormFields.Options(AddFormFields, EditFormFields, nameof(InspectPlan.Status), Statuses);

        // 新增方案天然是草稿，发布人由 PlanBindingService.Publish 写入，表单里不让人手填；
        // 编辑时发布人只展示、不可改（避免绕过发布流程伪造发布记录）。
        AddFormFields.RemoveField(nameof(InspectPlan.Status));
        AddFormFields.RemoveField(nameof(InspectPlan.Publisher));
        IqcFormFields.ReadOnly(EditFormFields, nameof(InspectPlan.Publisher));
    }

    /// <summary>方案类别候选值，键与库里存的英文业务码一致。</summary>
    private static readonly IDictionary<String, String> Categories = new Dictionary<String, String>
    {
        [InspectPlan.CategoryVisual] = "外观",
        [InspectPlan.CategoryDimension] = "尺寸",
        [InspectPlan.CategoryFunction] = "功能"
    };

    /// <summary>方案状态候选值；新增表单隐藏（默认 Draft），编辑可选。</summary>
    private static readonly IDictionary<String, String> Statuses = new Dictionary<String, String>
    {
        [InspectPlan.StatusDraft] = "草稿",
        [InspectPlan.StatusPublished] = "已发布",
        [InspectPlan.StatusFreezed] = "已冻结"
    };

    /// <summary>按方案类别给编码前缀，便于从编码直接看出用途。</summary>
    private static String CodePrefix(String category) => category switch
    {
        InspectPlan.CategoryVisual => "PV",
        InspectPlan.CategoryDimension => "PD",
        InspectPlan.CategoryFunction => "PF",
        _ => "P"
    };

    /// <summary>新增时补齐草稿状态与方案编码，避免后台录入人员手填业务码。</summary>
    /// <param name="entity">待插入的方案。</param>
    /// <returns>插入行数。</returns>
    protected override Int32 OnInsert(InspectPlan entity)
    {
        if (entity != null)
        {
            if (entity.Status.IsNullOrEmpty()) entity.Status = InspectPlan.StatusDraft;
            if (entity.PlanCode.IsNullOrEmpty())
            {
                var serial = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
                entity.PlanCode = $"{CodePrefix(entity.Category)}-{DateTime.Now:yyyyMMddHHmmss}-{serial}";
            }
        }
        return base.OnInsert(entity);
    }

    /// <summary>本页写操作的业务权限点：发布与方案配置同级（QE / 主管）。</summary>
    private static readonly IqcPermission[] PublishPermissions = [IqcPermission.ConfigurePlan];

    /// <summary>权限探测：发布按钮按此显隐，与 <see cref="Publish"/> 的接口权限同一判据。</summary>
    /// <returns><c>{ code:0, message:null, data:{ canWrite, canDelete, operatorName } }</c>。</returns>
    /// <remarks>与 <see cref="IqcOpsController.Capability"/> 同形态，前端 <c>useIqcPage</c> 无需感知两页差异。</remarks>
    [HttpGet]
    [EntityAuthorize(PermissionFlags.Detail)]
    public ActionResult Capability()
    {
        var user = CurrentUserAccessor.Get(HttpContext);
        var canWrite = user != null && user.HasPermission(IqcPermission.ConfigurePlan)
            || HasMenuPermission(PermissionFlags.Update);

        return new JsonResult(new
        {
            code = 0,
            message = (String)null,
            data = new
            {
                canWrite,
                canDelete = HasMenuPermission(PermissionFlags.Delete),
                operatorName = CurrentUserAccessor.GetOperatorName(HttpContext),
            }
        });
    }

    /// <summary>发布指定方案版本，同编码旧版自动冻结。</summary>
    /// <param name="dto">要发布的方案版本。</param>
    /// <returns>被冻结的旧版本数量。</returns>
    /// <remarks>与 <see cref="InspectPlanBindingController.Publish"/> 同一服务、同一响应形态；
    /// 发布幂等且低风险（重复发布=冻结同编码旧版），沿用绑定页口径不加二次确认头。</remarks>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Publish([FromBody] PublishPlanDto dto)
    {
        if (dto == null || dto.PlanId <= 0)
            return new JsonResult(new { code = 400, message = "方案版本 Id 不能为空", data = (Object)null });

        var frozen = new PlanBindingService().Publish(dto.PlanId, CurrentUserAccessor.GetOperatorName(HttpContext));
        var message = frozen > 0 ? $"已发布，同时冻结同编码旧版本 {frozen} 个" : "已发布";
        return new JsonResult(new
        {
            code = 0,
            message,
            data = new { message, changed = frozen }
        });
    }

    /// <summary>菜单权限兜底判断：业务权限点未登记时，管理员勾了对应权限位也能操作。</summary>
    /// <param name="flags">权限位。</param>
    /// <returns>有权限返回 true。</returns>
    private Boolean HasMenuPermission(PermissionFlags flags)
    {
        var user = ManageProvider.User;
        if (user == null) return false;

        var menu = ManageProvider.CurrentMenu ?? ManageProvider.Menu?.FindByFullName(GetType().FullName);
        return menu != null && user.Has(menu, flags);
    }
}
