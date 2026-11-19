using System;
using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Areas.Basics;

/// <summary>
/// 基础数据管理区域：物料主数据/供应商/供应商联系人/检验项目字典/检验方案/方案明细/系统参数，
/// 另含收货单与收货单行的本地维护入口（开发联调用，远期由 ERP 推送落库）。
/// </summary>
/// <remarks>
/// Cube 6.16 的 EntityController&lt;T&gt; 基础动作带 api/[area]/[controller] 特性路由，
/// 必须提供 [area] 令牌（[Area] + AreaBase 注册），否则宿主启动时特性路由解析失败。
/// 此类同时为该区域提供菜单分组与视图引擎注册。
/// <para>
/// <b>命名空间是本类最容易被忽略的约束</b>：<c>AreaBase.RegisterArea</c> 固定按
/// <c>areaType.Namespace + ".Controllers"</c> 推导控制器命名空间，再由
/// <c>MenuHelper.ScanController</c> 只挑 <c>Namespace</c> 完全相等的类型建菜单。因此：
/// 区域类放 <c>NewLife.IQC.Web.Areas.Basics</c>，控制器必须放
/// <c>NewLife.IQC.Web.Areas.Basics.Controllers</c>。
/// 曾经把控制器放在 <c>NewLife.IQC.Web.Controllers.Basics</c>，推导出的命名空间多了一层
/// <c>.Controllers</c>，扫不到任何控制器 → 菜单表不建行 → 后台访问 /api/Basics/* 恒 403
/// （日志只说「Menu [...] was not found during permission validation」，不会提示命名空间不对）。
/// 另外 <c>AreaBase.Contains</c> 也要求控制器命名空间以 ".Controllers" 结尾。
/// </para>
/// </remarks>
[Area("Basics")]
[DisplayName("基础数据")]
[Menu(55, true, Icon = "fa-database", LastUpdate = "20261116")]
public class BasicsArea : AreaBase
{
    /// <summary>实例化基础数据区域，区域名取类名去掉 Area 后缀（Basics）。</summary>
    public BasicsArea() : base(nameof(BasicsArea).Replace("Area", String.Empty)) { }
}
