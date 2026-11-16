using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Controllers.Basics;

/// <summary>
/// 检验项目字典（预设库）Cube 后台维护（替代手工播种，Doc/08 下一步 §2）。
/// 录入页「从预设库勾选」即读取此表。
/// </summary>
[Area("Basics")]
[Menu(58, true, Icon = "fa-list-alt")]
[DisplayName("检验项目字典")]
public class InspectItemDictController : EntityController<InspectItemDict>
{
    static InspectItemDictController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();
    }
}
