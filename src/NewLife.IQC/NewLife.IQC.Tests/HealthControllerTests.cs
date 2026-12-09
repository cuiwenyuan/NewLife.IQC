using System;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>健康检查端点：匿名可访问、存活不查库、就绪失败只报 503、两个探针都回报运行环境名。</summary>
public class HealthControllerTests
{
    /// <summary>
    /// 最小宿主环境替身：只为读 <see cref="IHostEnvironment.EnvironmentName"/>，其余成员给无害默认值，
    /// 不启动真实宿主。生产由 DI 注入真实的 <c>IWebHostEnvironment</c>。
    /// </summary>
    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public String EnvironmentName { get; set; } = "Production";

        public String ApplicationName { get; set; } = "NewLife.IQC.Web";

        public String ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static HealthController Create(String environmentName = "Production") =>
        new(new StubHostEnvironment { EnvironmentName = environmentName });

    [Fact(DisplayName = "存活探针：返回 ok 且明确标注未检查数据库")]
    public void Live_ReturnsOkWithoutDbCheck()
    {
        var result = Create().Live();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<HealthDto>(ok.Value);
        Assert.Equal("ok", dto.Status);
        Assert.Equal("skip", dto.Database);
        Assert.NotEqual(default, dto.CheckedAt);
    }

    [Fact(DisplayName = "存活探针：回报注入的运行环境名")]
    public void Live_ReportsEnvironmentName()
    {
        var ok = Assert.IsType<OkObjectResult>(Create("Production").Live().Result);
        var dto = Assert.IsType<HealthDto>(ok.Value);

        Assert.Equal("Production", dto.Environment);
    }

    [Fact(DisplayName = "就绪探针：数据库可查时返回 ok")]
    public void Ready_WithDatabase_ReturnsOk()
    {
        TestDb.NewDb();

        var result = Create().Ready();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<HealthDto>(ok.Value);
        Assert.Equal("ok", dto.Status);
        Assert.Equal("ok", dto.Database);
        Assert.Equal("Production", dto.Environment);
        Assert.DoesNotContain("Exception", dto.Message);
    }

    [Fact(DisplayName = "就绪探针：数据库异常返回 503 且不泄漏堆栈")]
    public void Ready_WithBrokenDatabase_Returns503()
    {
        var original = HealthController.DatabaseProbe;
        HealthController.DatabaseProbe = () => throw new InvalidOperationException("connection string secret");
        try
        {
            var result = Create("Staging").Ready();

            var bad = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(503, bad.StatusCode);
            var dto = Assert.IsType<HealthDto>(bad.Value);
            Assert.Equal("degraded", dto.Status);
            Assert.Equal("error", dto.Database);
            // 降级响应同样带环境名：环境不对时连排障方向都是错的。
            Assert.Equal("Staging", dto.Environment);
            Assert.DoesNotContain("secret", dto.Message);
            Assert.DoesNotContain("Exception", dto.Message);
        }
        finally
        {
            HealthController.DatabaseProbe = original;
        }
    }

    [Fact(DisplayName = "健康检查控制器：显式允许匿名访问")]
    public void HealthController_AllowsAnonymous()
    {
        var attrs = typeof(HealthController).GetCustomAttributes(typeof(AllowAnonymousAttribute), true);

        Assert.True(attrs.Any());
    }
}
