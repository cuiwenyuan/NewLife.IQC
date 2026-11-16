using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 外部系统接口认证配置。对应 appsettings 节点 <c>Iqc:ExternalApi</c>。
/// </summary>
/// <remarks>
/// 与 Cube 内置 Membership 会话认证相互独立：内部 API（/api/*）走 Cube 登录态，
/// 外部系统接口（/api/integrations/*）走本配置的 appId + Token + IP 白名单。
/// Token 为明文配置值，部署时须限制 appsettings 文件权限（内网私有化环境）。
/// </remarks>
public class ExternalApiOptions
{
    /// <summary>appsettings 配置节点名。</summary>
    public const String SectionName = "Iqc:ExternalApi";

    /// <summary>是否启用外部接口认证。默认 true；关闭后所有外部接口请求返回 401。</summary>
    public Boolean Enabled { get; set; } = true;

    /// <summary>是否强制校验客户端 IP 白名单。内部开发环境可关，生产必须开启。</summary>
    public Boolean RequireIpWhitelist { get; set; } = true;

    /// <summary>客户端 IP 白名单。支持精确 IPv4（192.168.1.10）与 CIDR（192.168.1.0/24），"*" 表示不限。</summary>
    public IList<String> AllowedIps { get; set; } = new List<String>();

    /// <summary>接口账号字典：键为 appId，值为共享 Token。</summary>
    public IDictionary<String, String> Accounts { get; set; } = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
}
