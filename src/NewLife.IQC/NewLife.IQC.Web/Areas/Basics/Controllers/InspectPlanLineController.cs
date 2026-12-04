using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 检验方案明细（含物料级适用标志与公差）Cube 后台维护（Doc/08 下一步 §2）。
/// </summary>
[BasicsArea]
[Menu(56, true, Icon = "fa-list")]
[DisplayName("检验方案明细")]
public class InspectPlanLineController : EntityController<InspectPlanLine>
{
    static InspectPlanLineController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/14 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(InspectPlanLine.SortCode));
        ListFields.RemoveField(nameof(InspectPlanLine.Deleted));
        ListFields.RemoveField(nameof(InspectPlanLine.Enabled));

        // 兼容字段表单规则（Doc/14 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(InspectPlanLine.Deleted));
        AddFormFields.RemoveField(nameof(InspectPlanLine.Enabled));
        AddFormFields.RemoveField(nameof(InspectPlanLine.Enable));
        EditFormFields.RemoveField(nameof(InspectPlanLine.Deleted));
        EditFormFields.RemoveField(nameof(InspectPlanLine.Enabled));

        // 审计留痕字段规则（Doc/14 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
