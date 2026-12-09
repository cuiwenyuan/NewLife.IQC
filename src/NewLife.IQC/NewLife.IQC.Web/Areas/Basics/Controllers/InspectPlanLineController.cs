using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using NewLife;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 检验方案明细（含物料级适用标志与公差）Cube 后台维护（Doc/06 下一步 §2）。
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

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(InspectPlanLine.SortCode));
        ListFields.RemoveField(nameof(InspectPlanLine.Deleted));
        ListFields.RemoveField(nameof(InspectPlanLine.Enabled));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(InspectPlanLine.Deleted));
        AddFormFields.RemoveField(nameof(InspectPlanLine.Enabled));
        AddFormFields.RemoveField(nameof(InspectPlanLine.Enable));
        EditFormFields.RemoveField(nameof(InspectPlanLine.Deleted));
        EditFormFields.RemoveField(nameof(InspectPlanLine.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }

        // 列表页把关联键直译成名称：方案 Id 显示「编码 v版本」，检验项目编码显示「编码 · 项目名称」。
        // 仍走既有 /api/lov-options/* 值集，不引入每行查库的扩展属性（避免 N+1）。
        var listPlan = ListFields.GetField(nameof(InspectPlanLine.PlanId));
        if (listPlan != null)
        {
            listPlan.LovCode = "List.IQC.InspectPlan";
            listPlan.ValueField = nameof(InspectPlanLine.PlanName);
            listPlan.DisplayName = "方案名称";
            ListFields.SetHeader(nameof(InspectPlanLine.PlanId), "方案名称");
        }
        var listItem = ListFields.GetField(nameof(InspectPlanLine.InspectItemCode));
        if (listItem != null)
        {
            listItem.LovCode = "List.IQC.InspectItem";
            listItem.ValueField = nameof(InspectPlanLine.InspectItemName);
            listItem.DisplayName = "检验项目名称";
            ListFields.SetHeader(nameof(InspectPlanLine.InspectItemCode), "检验项目名称");
        }

        // 类别是固定词表；是否适用是 Boolean，皮肤自动渲染成开关，不再手打 true/false。
        IqcFormFields.Options(AddFormFields, EditFormFields, nameof(InspectPlanLine.Category), Categories);
        // 方案 / 检验项目 / 检具都会超过 200 条，改走远程 LOV（弹窗搜索 + 服务端分页）
        IqcFormFields.Lov(AddFormFields, EditFormFields, nameof(InspectPlanLine.PlanId), "List.IQC.InspectPlan");
        IqcFormFields.Lov(AddFormFields, EditFormFields, nameof(InspectPlanLine.InspectItemCode), "List.IQC.InspectItem");
        IqcFormFields.Lov(AddFormFields, EditFormFields, nameof(InspectPlanLine.Equipment), "List.IQC.Gauge");
        IqcFormFields.Options(AddFormFields, EditFormFields, nameof(InspectPlanLine.Unit), Units);
    }

    /// <summary>明细类别候选值。</summary>
    private static readonly IDictionary<String, String> Categories = new Dictionary<String, String>
    {
        [InspectPlan.CategoryVisual] = "外观",
        [InspectPlan.CategoryDimension] = "尺寸",
        [InspectPlan.CategoryFunction] = "功能"
    };

    /// <summary>常用计量单位；允许手填其他单位（下拉数据源只给候选，不做输入限制）。</summary>
    private static readonly IDictionary<String, String> Units = new Dictionary<String, String>
    {
        ["mm"] = "mm（毫米）",
        ["cm"] = "cm（厘米）",
        ["m"] = "m（米）",
        ["μm"] = "μm（微米）",
        ["°"] = "°（角度）",
        ["%"] = "%（百分比）",
        ["N"] = "N（牛顿）",
        ["kg"] = "kg（千克）"
    };

}
