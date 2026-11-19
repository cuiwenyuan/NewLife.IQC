using System;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 收货单拉取同步配置。对应 appsettings 节点 <c>Iqc:ReceiptSync</c>。
/// </summary>
/// <remarks>
/// 对接形态有两条：**推送模式**（ERP/OA 调 IQC 的 API-00 推收货单）与 **拉取模式**（本配置，IQC 调 ERP/OA 的接口取收货单）。
/// 本类只负责拉取模式：本系统按水位主动 <c>GET</c> 上游分页取收货单，
/// 逐单交给 <see cref="ReceiptService"/> 生成检验单（Pending，等检验员「继续检验」）。
/// <para>
/// 默认 <see cref="Enabled"/>=false：不做定时拉取，只保留手动触发（前端「同步收货单」按钮 / API）。
/// 未配置 <see cref="BaseUrl"/> 时手动触发会明确报「未配置」，不会静默返回 0 条。
/// </para>
/// <para>
/// 设计取向是「宁可重拉，不可漏单」：水位每次回退 <see cref="OverlapMinutes"/> 分钟，
/// 重叠部分靠 <c>ExternalReceiptId</c> / 收货单号幂等去重。
/// </para>
/// </remarks>
public class ReceiptSyncOptions
{
    /// <summary>appsettings 配置节点名。</summary>
    public const String SectionName = "Iqc:ReceiptSync";

    /// <summary>是否启用定时拉取。默认 false。</summary>
    public Boolean Enabled { get; set; }

    /// <summary>上游基地址，如 <c>http://erp-host:8080</c>。为空表示未对接，手动/定时触发均直接返回提示。</summary>
    public String BaseUrl { get; set; }

    /// <summary>拉取路径（相对 <see cref="BaseUrl"/>）。</summary>
    public String PullPath { get; set; } = "/api/iqc/receipts";

    /// <summary>调用上游时出示的 appId（上游校验用，方向与 <c>Iqc:ExternalApi</c> 相反）。</summary>
    public String AppId { get; set; }

    /// <summary>调用上游时出示的 Token（明文配置，部署须限制 appsettings 权限）。</summary>
    public String Token { get; set; }

    /// <summary>每页条数。默认 50。</summary>
    public Int32 PageSize { get; set; } = 50;

    /// <summary>首次同步（无水位）时向前回溯的天数。默认 7 天。</summary>
    public Int32 InitialSinceDays { get; set; } = 7;

    /// <summary>水位回退的重叠窗口（分钟），用于抵消两边时钟偏差与上游事务延迟。默认 10。</summary>
    public Int32 OverlapMinutes { get; set; } = 10;

    /// <summary>定时拉取间隔（分钟）。默认 30。</summary>
    public Int32 IntervalMinutes { get; set; } = 30;

    /// <summary>HTTP 超时（秒）。默认 30。</summary>
    public Int32 TimeoutSeconds { get; set; } = 30;

    /// <summary>抽样件数上限，与 API-00 建单保持同一口径。默认 10。</summary>
    public Int32 MaxSampleCount { get; set; } = 10;

    /// <summary>单次同步最多翻页数（防上游分页异常导致死循环）。默认 200。</summary>
    public Int32 MaxPages { get; set; } = 200;

    /// <summary>是否已配置上游地址。未配置时手动触发返回明确提示而非空结果。</summary>
    public Boolean IsConfigured => !String.IsNullOrWhiteSpace(BaseUrl);
}
