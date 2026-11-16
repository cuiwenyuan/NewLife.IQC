using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Controllers.Basics;

/// <summary>
/// 检验方案明细（含物料级适用标志与公差）Cube 后台维护（Doc/08 下一步 §2）。
/// </summary>
[Area("Basics")]
[Menu(56, true, Icon = "fa-list")]
[DisplayName("检验方案明细")]
public class InspectPlanItemController : EntityController<InspectPlanItem>
{
    static InspectPlanItemController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();
    }
}
