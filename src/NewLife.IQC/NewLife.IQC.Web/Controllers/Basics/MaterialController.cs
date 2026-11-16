using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Controllers.Basics;

/// <summary>
/// 物料主数据 Cube 后台维护（替代手工播种，Doc/08 下一步 §2）。
/// 注册 EntityController&lt;Material&gt; 后由 Cube 自动生成增删改查页面，菜单标签见 [DisplayName]。
/// </summary>
[Area("Basics")]
[Menu(60, true, Icon = "fa-cubes")]
[DisplayName("物料主数据")]
public class MaterialController : EntityController<Material>
{
    static MaterialController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();
    }
}
