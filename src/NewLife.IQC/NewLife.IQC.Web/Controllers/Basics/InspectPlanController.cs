using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Controllers.Basics;

/// <summary>
/// 物料检验方案（带版本，发布后冻结只读）Cube 后台维护（Doc/08 下一步 §2）。
/// </summary>
[Area("Basics")]
[Menu(57, true, Icon = "fa-check-square-o")]
[DisplayName("检验方案")]
public class InspectPlanController : EntityController<InspectPlan>
{
    static InspectPlanController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();
    }
}
