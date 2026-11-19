using System;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 检验结果回推配置。对应 appsettings 节点 <c>Iqc:ResultPush</c>。
/// </summary>
/// <remarks>
/// 出向链路（本系统 → ERP/OA）：把已判定（<c>Review</c>）或已审核完成（<c>Completed</c>）的检验单
/// 批量 <c>POST</c> 给上游，让 ERP 拿到处置结论。
/// <para>
/// 与入向一致，默认 <see cref="Enabled"/>=false，只保留手动触发。
/// 增量靠水位（<c>SysParam.ResultPush.LastTime</c>）比对 <c>UpdateTime</c>，
/// 因此「审核完成后又改处置」也会被下次增量带上。
/// </para>
/// </remarks>
public class ResultPushOptions
{
    /// <summary>appsettings 配置节点名。</summary>
    public const String SectionName = "Iqc:ResultPush";

    /// <summary>是否启用定时回推。默认 false。</summary>
    public Boolean Enabled { get; set; }

    /// <summary>上游基地址，如 <c>http://erp-host:8080</c>。为空表示未对接。</summary>
    public String BaseUrl { get; set; }

    /// <summary>回推路径（相对 <see cref="BaseUrl"/>）。</summary>
    public String PushPath { get; set; } = "/api/iqc/inspection-results";

    /// <summary>调用上游时出示的 appId。</summary>
    public String AppId { get; set; }

    /// <summary>调用上游时出示的 Token。</summary>
    public String Token { get; set; }

    /// <summary>每批条数。默认 50。</summary>
    public Int32 BatchSize { get; set; } = 50;

    /// <summary>首次回推（无水位）时向前回溯的天数。默认 7 天。</summary>
    public Int32 InitialSinceDays { get; set; } = 7;

    /// <summary>水位回退的重叠窗口（分钟），抵消审核事务提交延迟。默认 10。</summary>
    public Int32 OverlapMinutes { get; set; } = 10;

    /// <summary>定时回推间隔（分钟）。默认 30。</summary>
    public Int32 IntervalMinutes { get; set; } = 30;

    /// <summary>HTTP 超时（秒）。默认 30。</summary>
    public Int32 TimeoutSeconds { get; set; } = 30;

    /// <summary>是否已配置上游地址。</summary>
    public Boolean IsConfigured => !String.IsNullOrWhiteSpace(BaseUrl);
}
