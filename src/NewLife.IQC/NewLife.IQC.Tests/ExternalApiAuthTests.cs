using System;
using System.Collections.Generic;
using NewLife.IQC.Web.Security;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>外部系统接口认证测试：appId + Token + IP 白名单。</summary>
public class ExternalApiAuthTests
{
    private static ExternalApiOptions CreateOptions() => new()
    {
        Enabled = true,
        RequireIpWhitelist = true,
        AllowedIps = new List<String> { "192.168.1.10", "10.0.0.0/8" },
        Accounts = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase)
        {
            ["erp"] = "s3cret-token"
        }
    };

    [Fact(DisplayName = "外部接口认证：合法 appId + Token + 白名单 IP 通过")]
    public void ExternalApi_ValidCredential_Passes()
    {
        var ok = ExternalApiAuthenticator.TryAuthenticate(CreateOptions(), "erp", "s3cret-token", "192.168.1.10", out var error);

        Assert.True(ok);
        Assert.Null(error);
    }

    [Fact(DisplayName = "外部接口认证：错误 Token 拒绝")]
    public void ExternalApi_WrongToken_Rejected()
    {
        var ok = ExternalApiAuthenticator.TryAuthenticate(CreateOptions(), "erp", "wrong", "192.168.1.10", out var error);

        Assert.False(ok);
        Assert.Equal("Token 无效", error);
    }

    [Fact(DisplayName = "外部接口认证：未登记 appId 拒绝")]
    public void ExternalApi_UnknownAppId_Rejected()
    {
        var ok = ExternalApiAuthenticator.TryAuthenticate(CreateOptions(), "unknown", "s3cret-token", "192.168.1.10", out var error);

        Assert.False(ok);
        Assert.Contains("未登记", error);
    }

    [Fact(DisplayName = "外部接口认证：IP 不在白名单拒绝")]
    public void ExternalApi_IpNotAllowed_Rejected()
    {
        var ok = ExternalApiAuthenticator.TryAuthenticate(CreateOptions(), "erp", "s3cret-token", "172.16.0.5", out var error);

        Assert.False(ok);
        Assert.Contains("白名单", error);
    }

    [Fact(DisplayName = "外部接口认证：CIDR 网段命中")]
    public void ExternalApi_CidrRange_Allowed()
    {
        var ok = ExternalApiAuthenticator.TryAuthenticate(CreateOptions(), "erp", "s3cret-token", "10.23.45.67", out _);

        Assert.True(ok);
    }

    [Fact(DisplayName = "外部接口认证：关闭 IP 校验后任意 IP 通过")]
    public void ExternalApi_IpCheckDisabled_Passes()
    {
        var options = CreateOptions();
        options.RequireIpWhitelist = false;

        var ok = ExternalApiAuthenticator.TryAuthenticate(options, "erp", "s3cret-token", "172.16.0.5", out _);

        Assert.True(ok);
    }

    [Fact(DisplayName = "外部接口认证：白名单通配符允许任意 IP")]
    public void ExternalApi_WildcardIp_Allowed()
    {
        var options = CreateOptions();
        options.AllowedIps = new List<String> { "*" };

        var ok = ExternalApiAuthenticator.TryAuthenticate(options, "erp", "s3cret-token", "8.8.8.8", out _);

        Assert.True(ok);
    }

    [Fact(DisplayName = "外部接口认证：配置禁用时拒绝全部请求")]
    public void ExternalApi_Disabled_Rejected()
    {
        var options = CreateOptions();
        options.Enabled = false;

        var ok = ExternalApiAuthenticator.TryAuthenticate(options, "erp", "s3cret-token", "192.168.1.10", out var error);

        Assert.False(ok);
        Assert.Contains("未启用", error);
    }

    [Fact(DisplayName = "外部接口认证：缺少请求头拒绝")]
    public void ExternalApi_MissingHeaders_Rejected()
    {
        var ok = ExternalApiAuthenticator.TryAuthenticate(CreateOptions(), "", "", "192.168.1.10", out var error);

        Assert.False(ok);
        Assert.Contains("缺少", error);
    }
}
