using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Dtos;
using NewLife.Log;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 健康检查：存活探针 <c>GET /health</c> 与就绪探针 <c>GET /health/ready</c>。
/// </summary>
/// <remarks>
/// <para>两个端点都匿名可访问——负载均衡与容器编排在登录之前就要探活，套 Cube 会话会永远拿到 302。</para>
/// <para>存活探针不查任何依赖，只证明进程还在处理请求；就绪探针才查数据库。</para>
/// <para>两者分开很重要：数据库短暂抖动时只应摘掉流量，不应重启还在正常服务静态页面的进程。</para>
/// <para>两个端点都回报运行环境名（<see cref="HealthDto.Environment"/>）。环境决定加载哪份
/// <c>appsettings.{Env}.json</c>，却只由服务器侧环境变量决定、从部署包表面看不出来，
/// 是「这站点到底跑在哪个环境」唯一廉价的核对手段（2026-12-09 用户拍板）。</para>
/// </remarks>
[ApiController]
[AllowAnonymous]
[Menu(0, false)]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly IHostEnvironment _environment;

    /// <summary>实例化健康检查控制器。</summary>
    /// <param name="environment">宿主环境，用于回报运行环境名；未注入（单元测试）时回落 <c>Unknown</c>。</param>
    public HealthController(IHostEnvironment environment) => _environment = environment;

    /// <summary>
    /// 数据库探测委托。测试可替换为抛异常的实现以覆盖 503 分支，生产保持默认。
    /// </summary>
    public static Func<Int64> DatabaseProbe { get; set; } = () => InspectionOrder.FindCount();

    /// <summary>
    /// 运行环境名。宿主未注入时回落 <c>Unknown</c>：宁可显式暴露「取不到」，
    /// 也不要伪装成 <c>Production</c> 掩盖部署问题。
    /// </summary>
    private String EnvironmentName => _environment?.EnvironmentName ?? "Unknown";

    /// <summary>存活探针：只回报进程状态与环境名，不碰数据库。</summary>
    [HttpGet]
    public ActionResult<HealthDto> Live() => Ok(new HealthDto
    {
        Status = "ok",
        Environment = EnvironmentName,
        CheckedAt = DateTime.Now,
        Database = "skip",
        Message = "进程存活",
    });

    /// <summary>就绪探针：数据库可查返回 200，否则 503（不泄漏异常细节）。</summary>
    [HttpGet("ready")]
    public ActionResult<HealthDto> Ready()
    {
        try
        {
            _ = DatabaseProbe();
            return Ok(new HealthDto
            {
                Status = "ok",
                Environment = EnvironmentName,
                CheckedAt = DateTime.Now,
                Database = "ok",
                Message = "依赖就绪",
            });
        }
        catch (Exception ex)
        {
            // 监控端只需要知道「不就绪」，连接串/堆栈属于敏感信息，写服务端日志即可。
            XTrace.WriteException(ex);
            return StatusCode(503, new HealthDto
            {
                Status = "degraded",
                Environment = EnvironmentName,
                CheckedAt = DateTime.Now,
                Database = "error",
                Message = "数据库依赖不可用",
            });
        }
    }
}
