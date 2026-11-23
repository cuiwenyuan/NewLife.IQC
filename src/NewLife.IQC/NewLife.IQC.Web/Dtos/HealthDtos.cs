using System;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 健康检查响应。存活探针只看进程，就绪探针才检查数据库依赖。
/// </summary>
/// <remarks>
/// 刻意不返回版本号、连接串或异常堆栈：探活端点通常暴露在反向代理与监控系统中，
/// 信息越少越不容易被当成攻击面。
/// </remarks>
public class HealthDto
{
    /// <summary>整体状态：ok / degraded。</summary>
    public String Status { get; set; }

    /// <summary>检查时刻（服务端时间）。</summary>
    public DateTime CheckedAt { get; set; }

    /// <summary>数据库依赖状态：ok / skip / error。</summary>
    public String Database { get; set; }

    /// <summary>可直接展示给人看的简短说明，不含异常堆栈。</summary>
    public String Message { get; set; }
}
