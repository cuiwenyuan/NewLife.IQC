using System;
using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;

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
    }
}
