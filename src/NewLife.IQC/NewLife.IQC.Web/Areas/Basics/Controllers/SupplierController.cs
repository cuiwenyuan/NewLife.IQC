using System;
using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 供应商主数据 Cube 后台维护（替代手工播种，Doc/08 下一步 §2）。
/// </summary>
[BasicsArea]
[Menu(59, true, Icon = "fa-truck")]
[DisplayName("供应商主数据")]
public class SupplierController : EntityController<Supplier>
{
    static SupplierController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/14 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(Supplier.SortCode));
        ListFields.RemoveField(nameof(Supplier.Deleted));
        ListFields.RemoveField(nameof(Supplier.Enabled));

        // 兼容字段表单规则（Doc/14 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(Supplier.Deleted));
        AddFormFields.RemoveField(nameof(Supplier.Enabled));
        AddFormFields.RemoveField(nameof(Supplier.Enable));
        EditFormFields.RemoveField(nameof(Supplier.Deleted));
        EditFormFields.RemoveField(nameof(Supplier.Enabled));

        // 审计留痕字段规则（Doc/14 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
