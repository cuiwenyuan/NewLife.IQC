using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 外部系统接口认证器：校验 appId + Token，并可选校验客户端 IP 白名单。
/// </summary>
/// <remarks>
/// 纯静态实现，无 HttpContext 依赖，便于单元测试。
/// Token 比较采用固定时间比较，避免通过响应耗时推断令牌内容。
/// IP 白名单支持精确 IPv4 与 CIDR；IPv6 仅支持精确匹配，CIDR 场景请显式列出地址。
/// </remarks>
public static class ExternalApiAuthenticator
{
    /// <summary>appId 请求头名。</summary>
    public const String AppIdHeader = "X-IQC-AppId";

    /// <summary>Token 请求头名。</summary>
    public const String TokenHeader = "X-IQC-Token";

    /// <summary>校验外部接口请求凭证。</summary>
    /// <param name="options">认证配置。</param>
    /// <param name="appId">请求头 X-IQC-AppId 的值。</param>
    /// <param name="token">请求头 X-IQC-Token 的值。</param>
    /// <param name="clientIp">客户端 IP（Proxy 场景为 ForwardedHeaders 解析后的地址）。</param>
    /// <param name="error">校验失败原因；成功时为 null。</param>
    /// <returns>凭证合法返回 true，否则 false。</returns>
    public static Boolean TryAuthenticate(ExternalApiOptions options, String appId, String token, String clientIp, out String error)
    {
        error = null;

        if (options == null || !options.Enabled)
        {
            error = "外部接口认证未启用";
            return false;
        }

        if (String.IsNullOrWhiteSpace(appId) || String.IsNullOrWhiteSpace(token))
        {
            error = $"缺少 {AppIdHeader} 或 {TokenHeader} 请求头";
            return false;
        }

        var accounts = options.Accounts ?? new Dictionary<String, String>();
        if (!accounts.TryGetValue(appId.Trim(), out var expected) || String.IsNullOrEmpty(expected))
        {
            error = $"未登记的外部接口账号：{appId}";
            return false;
        }

        if (!FixedTimeEquals(expected, token.Trim()))
        {
            error = "Token 无效";
            return false;
        }

        if (options.RequireIpWhitelist && !IsIpAllowed(clientIp, options.AllowedIps))
        {
            error = $"客户端 IP 不在白名单：{clientIp ?? "(未知)"}";
            return false;
        }

        return true;
    }

    /// <summary>判断客户端 IP 是否在白名单内。</summary>
    /// <param name="clientIp">客户端 IP 字符串。</param>
    /// <param name="allowedIps">白名单规则集合；null 或空表示不限制。</param>
    /// <returns>命中任一规则返回 true；白名单为空返回 true。</returns>
    public static Boolean IsIpAllowed(String clientIp, IEnumerable<String> allowedIps)
    {
        var rules = allowedIps?.Where(r => !String.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).ToList();
        if (rules == null || rules.Count == 0) return true;
        if (String.IsNullOrWhiteSpace(clientIp)) return false;

        // 反向代理环境须在 Program.cs 启用 ForwardedHeaders，否则这里拿到的是代理 IP。
        if (!IPAddress.TryParse(clientIp, out var address)) return false;

        foreach (var rule in rules)
        {
            if (rule == "*") return true;

            if (!rule.Contains('/'))
            {
                if (IPAddress.TryParse(rule, out var exact) && exact.Equals(address)) return true;
                continue;
            }

            if (TryCidrContains(rule, address)) return true;
        }

        return false;
    }

    private static Boolean TryCidrContains(String cidr, IPAddress address)
    {
        var parts = cidr.Split('/');
        if (parts.Length != 2) return false;
        if (!IPAddress.TryParse(parts[0], out var network)) return false;
        if (!Int32.TryParse(parts[1], out var prefixLength)) return false;

        // CIDR 仅支持 IPv4，避免 IPv6 前缀字节序与掩码实现不一致导致误放行。
        if (address.AddressFamily != AddressFamily.InterNetwork || network.AddressFamily != AddressFamily.InterNetwork)
            return false;
        if (prefixLength < 0 || prefixLength > 32) return false;

        // GetAddressBytes() 返回大端网络序；在小端主机上 BitConverter.ToUInt32 会把字节倒置，
        // 使 CIDR 掩码套到错误字节（如 /24 变成校验后三段）。这里显式按大端组装，跨平台一致。
        var ipValue = ToBigEndianUInt32(address.GetAddressBytes());
        var netValue = ToBigEndianUInt32(network.GetAddressBytes());
        var mask = prefixLength == 0 ? 0u : (0xFFFFFFFFu << (32 - prefixLength));

        return (ipValue & mask) == (netValue & mask);
    }

    private static UInt32 ToBigEndianUInt32(Byte[] bytes)
        => ((UInt32)bytes[0] << 24) | ((UInt32)bytes[1] << 16) | ((UInt32)bytes[2] << 8) | bytes[3];

    private static Boolean FixedTimeEquals(String expected, String actual)
    {
        var left = Encoding.UTF8.GetBytes(expected ?? String.Empty);
        var right = Encoding.UTF8.GetBytes(actual ?? String.Empty);
        return CryptographicOperations.FixedTimeEquals(left, right);
    }
}
