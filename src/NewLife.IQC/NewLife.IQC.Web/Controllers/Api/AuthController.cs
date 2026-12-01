using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;
using XCode.Membership;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 当前用户与权限接口（SPA 启动时取一次，用于按钮显隐）。
/// </summary>
/// <remarks>
/// <para>权限来源是 Cube：<see cref="IqcPermissionCatalog"/> 把每个业务权限点映射成一条隐藏菜单，
/// 角色授权写在 Cube 后台「角色管理」里。本端点只是把解析结果下发给前端，不做任何判断。</para>
/// <para>不标 <c>[IqcPermission]</c>：登录即可读自己的权限，没有权限的人也要知道自己是「没权限」而不是「接口坏了」。</para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    /// <summary>取当前登录用户与业务权限点。</summary>
    /// <returns>用户快照 + 权限点名称集合；未登录返回 401。</returns>
    [HttpGet("me")]
    public ActionResult<AuthMeDto> Me()
    {
        var user = CurrentUserAccessor.Get(HttpContext);
        if (user == null) return Unauthorized(new ApiError { Code = 401, Message = "未登录或会话已过期" });

        return Ok(new AuthMeDto
        {
            Id = user.Id,
            Name = user.Name,
            DisplayName = user.DisplayName,
            Roles = [.. user.Roles.Where(e => !String.IsNullOrWhiteSpace(e))],
            Permissions = [.. user.Permissions.Select(e => e.ToString())],
            PermissionsResolved = user.PermissionsResolved,
            IsSupplier = user.IsSupplier,
            SupplierCode = user.SupplierCode,
        });
    }
}
