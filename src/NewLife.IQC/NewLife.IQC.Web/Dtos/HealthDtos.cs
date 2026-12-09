using System;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 健康检查响应。存活探针只看进程，就绪探针才检查数据库依赖。
/// </summary>
/// <remarks>
/// 刻意不返回版本号、连接串或异常堆栈：探活端点通常暴露在反向代理与监控系统中，
/// 信息越少越不容易被当成攻击面。
/// <para>唯一例外是运行环境名（<see cref="Environment"/>）：它是「这台机器到底跑在哪个环境」的唯一廉价判据——
/// 环境决定加载哪份 <c>appsettings.{Env}.json</c>（开发版把外部接口 IP 白名单关掉了），
/// 却完全取决于服务器侧环境变量，从包表面看不出来。只回环境名，不回任何配置值。</para>
/// </remarks>
public class HealthDto
{
    /// <summary>整体状态：ok / degraded。</summary>
    public String Status { get; set; }

    /// <summary>
    /// 运行环境名：<c>Production</c> / <c>Development</c> / <c>Test</c> 等，取自 <c>ASPNETCORE_ENVIRONMENT</c>；
    /// 未设置时是框架默认值 <c>Production</c>。
    /// </summary>
    public String Environment { get; set; }

    /// <summary>检查时刻（服务端时间）。</summary>
    public DateTime CheckedAt { get; set; }

    /// <summary>数据库依赖状态：ok / skip / error。</summary>
    public String Database { get; set; }

    /// <summary>可直接展示给人看的简短说明，不含异常堆栈。</summary>
    public String Message { get; set; }
}
