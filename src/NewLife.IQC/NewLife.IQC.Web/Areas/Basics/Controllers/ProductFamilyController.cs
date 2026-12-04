using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>产品族维护（同类产品共用外观/功能模板，Doc/19）。</summary>
/// <remarks>族本身的增删改走 Cube 自动生成页面；模板指针由「方案绑定」页统一维护，避免绕过发布校验。</remarks>
[BasicsArea]
[Menu(67, true, Icon = "fa-object-group")]
[DisplayName("产品族")]
public class ProductFamilyController : EntityController<ProductFamily>
{
    static ProductFamilyController()
    {
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/14 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(ProductFamily.SortCode));
        ListFields.RemoveField(nameof(ProductFamily.Deleted));
        ListFields.RemoveField(nameof(ProductFamily.Enabled));
        AddFormFields.RemoveField(nameof(ProductFamily.DefaultVisualPlanId));
        AddFormFields.RemoveField(nameof(ProductFamily.DefaultFunctionPlanId));
        EditFormFields.RemoveField(nameof(ProductFamily.DefaultVisualPlanId));
        EditFormFields.RemoveField(nameof(ProductFamily.DefaultFunctionPlanId));

        // 兼容字段表单规则（Doc/14 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(ProductFamily.Deleted));
        AddFormFields.RemoveField(nameof(ProductFamily.Enabled));
        AddFormFields.RemoveField(nameof(ProductFamily.Enable));
        EditFormFields.RemoveField(nameof(ProductFamily.Deleted));
        EditFormFields.RemoveField(nameof(ProductFamily.Enabled));

        // 审计留痕字段规则（Doc/14 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
