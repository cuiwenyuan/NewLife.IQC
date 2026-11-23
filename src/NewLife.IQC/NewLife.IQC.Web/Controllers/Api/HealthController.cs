using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
/// </remarks>
[ApiController]
[AllowAnonymous]
[Menu(0, false)]
[Route("health")]
public class HealthController : ControllerBase
{
    /// <summary>
    /// 数据库探测委托。测试可替换为抛异常的实现以覆盖 503 分支，生产保持默认。
    /// </summary>
    public static Func<Int64> DatabaseProbe { get; set; } = () => InspectionOrder.FindCount();

    /// <summary>存活探针：只回报进程状态，不碰数据库。</summary>
    [HttpGet]
    public ActionResult<HealthDto> Live() => Ok(new HealthDto
    {
        Status = "ok",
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
                CheckedAt = DateTime.Now,
                Database = "error",
                Message = "数据库依赖不可用",
            });
        }
    }
}
