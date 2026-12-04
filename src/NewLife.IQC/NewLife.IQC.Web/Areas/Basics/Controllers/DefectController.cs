using System;
using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 缺陷类型字典 Cube 后台维护（不合格归类与 Pareto 统计的取数口径）。
/// </summary>
/// <remarks>
/// <para>
/// 录入页「不合格处理」区的下拉读这张表（<c>GET /api/defect</c>），检验员没有后台账号，
/// 因此由质量主管在此维护，新增类型后无需发版。停用（Enable=false）只影响下拉可选性，
/// 历史单据上的 <c>DefectCode</c> 不动。
/// </para>
/// <para>
/// 初始 16 条常见类型由 <c>Doc/sql/19-defect-dict-and-concession-scope.sql</c> 预置。
/// </para>
/// </remarks>
[BasicsArea]
[Menu(67, true, Icon = "fa-exclamation-triangle")]
[DisplayName("缺陷类型字典")]
public class DefectController : EntityController<Defect>
{
    static DefectController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/14 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(Defect.SortCode));
        ListFields.RemoveField(nameof(Defect.Deleted));
        ListFields.RemoveField(nameof(Defect.Enabled));

        // 兼容字段表单规则（Doc/14 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(Defect.Deleted));
        AddFormFields.RemoveField(nameof(Defect.Enabled));
        AddFormFields.RemoveField(nameof(Defect.Enable));
        EditFormFields.RemoveField(nameof(Defect.Deleted));
        EditFormFields.RemoveField(nameof(Defect.Enabled));

        // 审计留痕字段规则（Doc/14 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
