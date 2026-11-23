using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 当前登录用户与业务权限（GET /api/auth/me）。
/// </summary>
/// <remarks>
/// 前端用它决定「审核 / 删除 / 整改 / 发送报告」等按钮是否出现。
/// 后端仍是权威：前端隐藏按钮只是少给一个错误入口，绕过前端直接调接口照样会被 403 拦下。
/// </remarks>
public class AuthMeDto
{
    /// <summary>用户编号。</summary>
    public Int32 Id { get; set; }

    /// <summary>登录名。</summary>
    public String Name { get; set; }

    /// <summary>显示名（昵称）。</summary>
    public String DisplayName { get; set; }

    /// <summary>角色名集合（Cube 角色）。</summary>
    public List<String> Roles { get; set; } = [];

    /// <summary>业务权限点名称集合，如 <c>ReviewDisposition</c>、<c>DeleteOrder</c>。</summary>
    public List<String> Permissions { get; set; } = [];

    /// <summary>
    /// 权限是否由 Cube 授权体系解析。
    /// </summary>
    /// <remarks>
    /// false 表示权限资源菜单尚未登记，后端正在回退角色名映射（见《14》/《08》权限章节）。
    /// 前端不需要区分，按 <see cref="Permissions"/> 判断即可；此字段只用于运维排查。
    /// </remarks>
    public Boolean PermissionsResolved { get; set; }

    /// <summary>是否供应商账号。</summary>
    public Boolean IsSupplier { get; set; }

    /// <summary>供应商编码（部门名）；非供应商账号为 null。</summary>
    public String SupplierCode { get; set; }
}
