using System;
using System.Collections.Generic;
using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 检验项目字典（预设库）Cube 后台维护（替代手工播种，Doc/06 下一步 §2）。
/// 录入页「从预设库勾选」即读取此表。
/// </summary>
[BasicsArea]
[Menu(58, true, Icon = "fa-list-alt")]
[DisplayName("检验项目字典")]
public class InspectItemController : EntityController<InspectItem>
{
    static InspectItemController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(InspectItem.SortCode));
        ListFields.RemoveField(nameof(InspectItem.Deleted));
        ListFields.RemoveField(nameof(InspectItem.Enabled));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(InspectItem.Deleted));
        AddFormFields.RemoveField(nameof(InspectItem.Enabled));
        AddFormFields.RemoveField(nameof(InspectItem.Enable));
        EditFormFields.RemoveField(nameof(InspectItem.Deleted));
        EditFormFields.RemoveField(nameof(InspectItem.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }

        // 检验项目字典的固定词表也改成下拉，避免手打业务码（截图反馈的「规格/要求、工具」等同类问题）
        IqcFormFields.Options(AddFormFields, EditFormFields, nameof(InspectItem.Category), Categories);
        IqcFormFields.Options(AddFormFields, EditFormFields, nameof(InspectItem.ToleranceMode), ToleranceModes);
        IqcFormFields.Lov(AddFormFields, EditFormFields, nameof(InspectItem.Equipment), "List.IQC.Gauge");
    }

    private static readonly IDictionary<String, String> Categories = new Dictionary<String, String>
    {
        [InspectPlan.CategoryVisual] = "外观",
        [InspectPlan.CategoryDimension] = "尺寸",
        [InspectPlan.CategoryFunction] = "功能"
    };

    private static readonly IDictionary<String, String> ToleranceModes = new Dictionary<String, String>
    {
        ["Deviation"] = "Deviation（标准值+上下偏差）",
        ["Range"] = "Range（上下限）",
        ["Percent"] = "Percent（百分比）",
        ["None"] = "None（无公差）"
    };
}
