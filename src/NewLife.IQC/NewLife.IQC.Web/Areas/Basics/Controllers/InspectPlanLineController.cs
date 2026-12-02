using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;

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
    }
}
