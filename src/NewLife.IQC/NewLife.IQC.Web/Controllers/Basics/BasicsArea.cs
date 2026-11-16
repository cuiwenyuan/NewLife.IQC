using System;
using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Controllers.Basics;

/// <summary>
/// 基础数据管理区域：物料/供应商/检验项目字典/检验方案/方案明细/系统参数。
/// </summary>
/// <remarks>
/// Cube 6.16 的 EntityController&lt;T&gt; 基础动作带 api/[area]/[controller] 特性路由，
/// 必须提供 [area] 令牌（[Area] + AreaBase 注册），否则宿主启动时特性路由解析失败。
/// 此类同时为该区域提供菜单分组与视图引擎注册。
/// </remarks>
[Area("Basics")]
[DisplayName("基础数据")]
[Menu(55, true, Icon = "fa-database", LastUpdate = "20261116")]
public class BasicsArea : AreaBase
{
    /// <summary>实例化基础数据区域，区域名取类名去掉 Area 后缀（Basics）。</summary>
    public BasicsArea() : base(nameof(BasicsArea).Replace("Area", String.Empty)) { }
}
