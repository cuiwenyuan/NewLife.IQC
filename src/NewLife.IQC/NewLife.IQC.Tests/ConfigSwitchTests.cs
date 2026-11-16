using System;
using System.IO;
using System.Text.Json;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 配置契约测试：默认（含 Development）与生产均使用 SQL Server，连接串双写一致。
/// 对应 testing-strategy 中的配置级契约测试，锁定「默认 MSSQL」这一需求不被回归破坏。
/// </summary>
public class ConfigSwitchTests
{
    // 测试输出目录形如 src/NewLife.IQC/NewLife.IQC.Tests/bin/Debug/net8.0/，
    // 需向上四级（net8.0→Debug→bin→NewLife.IQC.Tests→src/NewLife.IQC）再进入 Web 工程目录。
    private static String WebProjectDir() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "NewLife.IQC.Web"));

    private static String ReadConnString(String environment)
    {
        using var doc = ReadConfig(environment);
        return doc.RootElement
            .GetProperty("ConnectionStrings")
            .GetProperty("Default")
            .GetString()!;
    }

    private static JsonDocument ReadConfig(String environment)
    {
        var fileName = String.IsNullOrEmpty(environment) ? "appsettings.json" : $"appsettings.{environment}.json";
        var file = Path.Combine(WebProjectDir(), fileName);
        Assert.True(File.Exists(file), $"缺失配置文件：{file}");

        return JsonDocument.Parse(File.ReadAllText(file));
    }

    [Fact(DisplayName = "开发环境(Development)连接串须指向 SQL Server")]
    public void Dev_ShouldUseSqlServer()
    {
        var conn = ReadConnString("Development");

        Assert.Contains("initial catalog", conn, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("iqc", conn, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("App_Data", conn, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "生产环境(Production)连接串须指向 SQL Server")]
    public void Prod_ShouldUseSqlServer()
    {
        var conn = ReadConnString("Production");

        Assert.Contains("initial catalog", conn, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("iqc", conn, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "基础配置(appsettings.json)默认指向 SQL Server（单一事实源）")]
    public void Base_DefaultsToSqlServer()
    {
        var conn = ReadConnString("");

        Assert.Contains("initial catalog", conn, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "Cube 系统库(Membership/Log)连接串须指向 SQL Server")]
    public void CubeSystem_ShouldUseSqlServer()
    {
        foreach (var env in new[] { "", "Development", "Production" })
        {
            using var doc = ReadConfig(env);
            var section = doc.RootElement.GetProperty("ConnectionStrings");
            foreach (var name in new[] { "Membership", "Log" })
            {
                var conn = section.GetProperty(name).GetString();
                Assert.NotNull(conn);
                Assert.Contains("initial catalog", conn!, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact(DisplayName = "XCode 双写连接串 NewLife:Data:* 与 ConnectionStrings:* 必须一致")]
    public void XCodeNativeConfig_ShouldMatchConnectionStrings()
    {
        foreach (var env in new[] { "", "Development", "Production" })
        {
            using var doc = ReadConfig(env);
            var standard = doc.RootElement.GetProperty("ConnectionStrings");
            var native = doc.RootElement.GetProperty("NewLife").GetProperty("Data");
            foreach (var name in new[] { "Default", "Membership", "Log" })
                Assert.Equal(standard.GetProperty(name).GetString(), native.GetProperty(name).GetString());
        }
    }
}
