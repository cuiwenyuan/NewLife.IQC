using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;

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
        AddFormFields.RemoveField(nameof(ProductFamily.DefaultVisualPlanId));
        AddFormFields.RemoveField(nameof(ProductFamily.DefaultFunctionPlanId));
        EditFormFields.RemoveField(nameof(ProductFamily.DefaultVisualPlanId));
        EditFormFields.RemoveField(nameof(ProductFamily.DefaultFunctionPlanId));
    }
}
