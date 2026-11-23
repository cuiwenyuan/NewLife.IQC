using System;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>健康检查端点：匿名可访问、存活不查库、就绪失败只报 503。</summary>
public class HealthControllerTests
{
    [Fact(DisplayName = "存活探针：返回 ok 且明确标注未检查数据库")]
    public void Live_ReturnsOkWithoutDbCheck()
    {
        var result = new HealthController().Live();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<HealthDto>(ok.Value);
        Assert.Equal("ok", dto.Status);
        Assert.Equal("skip", dto.Database);
        Assert.NotEqual(default, dto.CheckedAt);
    }

    [Fact(DisplayName = "就绪探针：数据库可查时返回 ok")]
    public void Ready_WithDatabase_ReturnsOk()
    {
        TestDb.NewDb();

        var result = new HealthController().Ready();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<HealthDto>(ok.Value);
        Assert.Equal("ok", dto.Status);
        Assert.Equal("ok", dto.Database);
        Assert.DoesNotContain("Exception", dto.Message);
    }

    [Fact(DisplayName = "就绪探针：数据库异常返回 503 且不泄漏堆栈")]
    public void Ready_WithBrokenDatabase_Returns503()
    {
        var original = HealthController.DatabaseProbe;
        HealthController.DatabaseProbe = () => throw new InvalidOperationException("connection string secret");
        try
        {
            var result = new HealthController().Ready();

            var bad = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(503, bad.StatusCode);
            var dto = Assert.IsType<HealthDto>(bad.Value);
            Assert.Equal("degraded", dto.Status);
            Assert.Equal("error", dto.Database);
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
