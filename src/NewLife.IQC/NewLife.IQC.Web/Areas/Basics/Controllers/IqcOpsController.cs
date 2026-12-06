using System;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Web.Security;
using XCode.Membership;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>IQC Cube 自建运维页控制器公共基类：操作人、权限探测、二次确认、统一响应。</summary>
/// <remarks>
/// 只收敛每个写操作都要重复的基础设施，不接管权限：权限仍由各动作上的 <see cref="EntityAuthorizeAttribute"/> 声明。
/// 二次确认与权限正交——确认防手滑，权限由 Cube 菜单授权位决定，所以放在基类而不放进特性。
/// 菜单由 Cube 按控制器扫描生成；抽象基类不应生成菜单，故用 <see cref="MenuAttribute"/> 关闭。
/// </remarks>
[Menu(0, false)]
public abstract class IqcOpsController : Controller
{
    /// <summary>二次确认请求头名。</summary>
    public const String ConfirmHeader = "X-Confirm";

    /// <summary>当前操作人：优先取审计上下文，取不到时记 unknown。</summary>
    protected String OperatorName => Security.CurrentUserAccessor.GetOperatorName(HttpContext);

    /// <summary>当前用户是否拥有本页修改权限。</summary>
    protected Boolean CanWrite => HasPermission(PermissionFlags.Update);

    /// <summary>当前用户是否拥有本页删除权限。</summary>
    protected Boolean CanDelete => HasPermission(PermissionFlags.Delete);

    /// <summary>运维页挂载时的权限探测。</summary>
    /// <returns><c>{ code:0, message:null, data:{ canWrite, canDelete, operatorName } }</c>。</returns>
    /// <remarks>
    /// 前端只拿到登录态，看不到菜单权限串；硬编码菜单 ID 到页面会在换库后失效。
    /// 服务端算一次、页面照着藏，是唯一不会漂移的做法。声明 Detail 权限而非放过匿名，
    /// 未登录时这里必须先返回 401，页面才能把用户踢回登录页。
    /// </remarks>
    [HttpGet]
    [EntityAuthorize(PermissionFlags.Detail)]
    public ActionResult Capability() => Json(0, null, new
    {
        canWrite = CanWrite,
        canDelete = CanDelete,
        operatorName = OperatorName,
    });

    /// <summary>判断当前用户是否拥有本页指定权限。</summary>
    /// <param name="flags">权限位。</param>
    /// <returns>有权限返回 true；取不到用户或菜单时返回 false。</returns>
    protected Boolean HasPermission(PermissionFlags flags)
    {
        var user = ManageProvider.User;
        if (user == null) return false;

        var menu = ManageProvider.CurrentMenu ?? ManageProvider.Menu?.FindByFullName(GetType().FullName);
        if (menu == null) return false;

        return user.Has(menu, flags);
    }

    /// <summary>检查二次确认头。</summary>
    /// <param name="action">动作名，需与请求头值完全一致。</param>
    /// <returns>一致时返回 true。</returns>
    protected Boolean Confirmed(String action)
        => String.Equals(Request.Headers[ConfirmHeader].ToString(), action, StringComparison.Ordinal);

    /// <summary>确认头缺失时的提示。</summary>
    /// <param name="actionName">动作中文名。</param>
    /// <returns>面向运维的提示，含正确写法。</returns>
    protected static String ConfirmHint(String actionName)
        => $"缺少二次确认：请在请求头带上 {ConfirmHeader}: <动作名> 再执行{actionName}";

    /// <summary>统一 JSON 响应：字段名小写，与运维页请求层约定一致。</summary>
    /// <param name="code">业务码，0 表示成功。</param>
    /// <param name="message">提示信息。</param>
    /// <param name="data">附加数据。</param>
    /// <returns>JSON 结果。</returns>
    /// <remarks>Cube 调整 JsonOptions 后仍可直接用 <c>json.code / json.message / json.data</c> 访问。</remarks>
    protected ActionResult Json(Int32 code, String message, Object data = null)
        => new JsonResult(new { code, message, data });
}
