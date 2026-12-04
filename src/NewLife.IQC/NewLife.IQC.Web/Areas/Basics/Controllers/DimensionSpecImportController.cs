using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 料号尺寸规格维护页（Cube 后台）：从料号复制、单料号导出、长表 Excel 导入（Doc/14）。
/// </summary>
/// <remarks>
/// 页面使用 Razor 视图 <c>Areas/Basics/Views/DimensionSpecImport/Index.cshtml</c>；交互走 <c>/api/dimension-spec</c>，
/// 登录态 Cookie + <see cref="Security.IqcPermission.ConfigurePlan"/> 在服务端兜底。
/// 三种批量路径：复制（源料号→多目标）、导出（改料号/数值后再导入）、Excel 长表整表导入。
/// </remarks>
[BasicsArea]
[Menu(69, true, Icon = "fa-table")]
[DisplayName("尺寸规格导入")]
public class DimensionSpecImportController : Controller
{
    /// <summary>渲染维护页面。</summary>
    [EntityAuthorize]
    public IActionResult Index() => View();
}
