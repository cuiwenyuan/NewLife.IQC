using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// HTTP 层冒烟：用 <see cref="WebApplicationFactory{TEntryPoint}"/> 在进程内起**真实宿主**，
/// 走完整的中间件、过滤器、路由与 JSON 序列化——补上「直接调 action 方法」覆盖不到的那一段。
/// </summary>
/// <remarks>
/// <para>为什么之前没有（2026-12-09 规范审计）：424 项测试全是服务层/控制器直接调用，
/// <c>[ExternalApiAuth]</c>、<c>[IqcPermission]</c>、<c>[ApiLog]</c>、模型绑定、序列化、
/// 中间件顺序这些只在真实管线里才成立的约束，全靠人工 curl 冒烟。</para>
/// <para>为什么能跑：<c>Program.cs</c> 的驱动名改成从 <c>Iqc:DbProvider</c> 读（默认 SqlServer），
/// 这里注入临时 SQLite 文件，既不碰本机 SQL Server，也不需要预建库。</para>
/// <para>只做冒烟不做业务断言：链路通了就够，业务口径由服务层测试负责。</para>
/// </remarks>
public class HttpSmokeTests : IClassFixture<HttpSmokeTests.IqcHost>
{
    private readonly IqcHost _host;

    /// <summary>注入进程内宿主。</summary>
    /// <param name="host">真实宿主工厂。</param>
    public HttpSmokeTests(IqcHost host) => _host = host;

    /// <summary>进程内宿主：临时 SQLite + Testing 环境，测试结束删库。</summary>
    public sealed class IqcHost : WebApplicationFactory<Program>
    {
        private readonly String _dbPath = Path.Combine(Path.GetTempPath(), $"iqc_e2e_{Guid.NewGuid():N}.db");

        /// <summary>测试注入的临时 SQLite 库路径（用于断言配置覆盖真的生效）。</summary>
        public String DbPath => _dbPath;

        /// <summary>覆盖配置：只改驱动与连接串，其余按 appsettings.json 原样跑。</summary>
        /// <param name="builder">宿主构建器。</param>
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<String, String>
            {
                ["ConnectionStrings:Default"] = $"Data Source={_dbPath};Pooling=false;",
                ["Iqc:DbProvider"] = "Sqlite",
            }));
        }

        /// <summary>释放宿主并清理临时库。</summary>
        /// <param name="disposing">是否释放托管资源。</param>
        protected override void Dispose(Boolean disposing)
        {
            base.Dispose(disposing);
            if (disposing) TestDb.Cleanup(_dbPath);
        }
    }

    [Fact(DisplayName = "HTTP 冒烟：/health 匿名可达且回报真实环境名")]
    public async Task Health_Live_IsAnonymousAndReportsEnvironment()
    {
        var client = _host.CreateClient();

        // 配置覆盖必须真的生效：否则会静默连到 appsettings 里的 SQL Server（本机有库时测试假绿，
        // CI Ubuntu 无 SQL Server 时 UseCube 初始化实体直接失败）。临时 SQLite 文件存在即证明走了测试配置。
        Assert.True(File.Exists(_host.DbPath), "HTTP 冒烟宿主未使用测试注入的 SQLite 库，ConfigureAppConfiguration 覆盖未生效");

        var resp = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        Assert.Equal("ok", doc.RootElement.GetProperty("status").GetString());
        // 环境名取自 IHostEnvironment：这是「部署后跑在哪个环境」唯一的廉价核对手段
        Assert.Equal("Testing", doc.RootElement.GetProperty("environment").GetString());
        Assert.Equal("skip", doc.RootElement.GetProperty("database").GetString());
    }

    [Theory(DisplayName = "HTTP 冒烟：业务 API 与运维 API 未带令牌一律 401（过滤器真的在管线里）")]
    [InlineData("/api/workbench/summary")]
    [InlineData("/api/integration-log")]
    [InlineData("/api/inspection-order")]
    [InlineData("/api/Basics/ItemMaster/Board")]
    [InlineData("/api/Basics/DimensionSpecImport/Stats")]
    public async Task BusinessApi_WithoutToken_Returns401(String path)
    {
        var client = _host.CreateClient();

        var resp = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact(DisplayName = "HTTP 冒烟：外部接口无凭证 401，不会漏到控制器")]
    public async Task ExternalApi_WithoutToken_Returns401()
    {
        var client = _host.CreateClient();
        using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var resp = await client.PostAsync("/api/integrations/suppliers", content);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }
}
