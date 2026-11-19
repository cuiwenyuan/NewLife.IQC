using System;
using System.Collections.Generic;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 主数据拉取配置（供应商 / 物料）。对应 appsettings 节点 <c>Iqc:MasterDataPull</c>。
/// </summary>
/// <remarks>
/// 与收货单拉取（<see cref="ReceiptSyncOptions"/>）同构：**推送模式**是 ERP 调 API-02/03 推主数据，
/// **拉取模式**是本配置，IQC 调上游接口取主数据后复用 <see cref="MasterDataSyncService"/> 做 Upsert。
/// <para>
/// 默认 <see cref="Enabled"/>=false，只保留手动触发；未配置 <see cref="BaseUrl"/> 时手动触发明确报「未配置」。
/// </para>
/// <para>
/// 主数据的量级远小于收货单（供应商几百、物料几千），所以默认页大小 100、首次回溯 7 天、
/// 定时间隔 60 分钟——主数据变更不频繁，拉太勤没有收益。
/// </para>
/// </remarks>
public class MasterDataPullOptions
{
    /// <summary>appsettings 配置节点名。</summary>
    public const String SectionName = "Iqc:MasterDataPull";

    /// <summary>是否启用定时拉取。默认 false。</summary>
    public Boolean Enabled { get; set; }

    /// <summary>上游基地址，如 <c>http://erp-host:8080</c>。为空表示未对接。</summary>
    public String BaseUrl { get; set; }

    /// <summary>供应商拉取路径（相对 <see cref="BaseUrl"/>）。</summary>
    public String SupplierPath { get; set; } = "/api/iqc/suppliers";

    /// <summary>物料拉取路径（相对 <see cref="BaseUrl"/>）。</summary>
    public String ItemMasterPath { get; set; } = "/api/iqc/item-masters";

    /// <summary>调用上游时出示的 appId。</summary>
    public String AppId { get; set; }

    /// <summary>调用上游时出示的 Token（明文配置，部署须限制 appsettings 权限）。</summary>
    public String Token { get; set; }

    /// <summary>每页条数。默认 100。</summary>
    public Int32 PageSize { get; set; } = 100;

    /// <summary>首次拉取（无水位）时向前回溯的天数。默认 7 天。</summary>
    public Int32 InitialSinceDays { get; set; } = 7;

    /// <summary>水位回退的重叠窗口（分钟）。默认 10。</summary>
    public Int32 OverlapMinutes { get; set; } = 10;

    /// <summary>定时拉取间隔（分钟）。默认 60。</summary>
    public Int32 IntervalMinutes { get; set; } = 60;

    /// <summary>HTTP 超时（秒）。默认 30。</summary>
    public Int32 TimeoutSeconds { get; set; } = 30;

    /// <summary>单次同步最多翻页数（防上游分页异常导致死循环）。默认 100。</summary>
    public Int32 MaxPages { get; set; } = 100;

    /// <summary>是否已配置上游地址。</summary>
    public Boolean IsConfigured => !String.IsNullOrWhiteSpace(BaseUrl);
}
