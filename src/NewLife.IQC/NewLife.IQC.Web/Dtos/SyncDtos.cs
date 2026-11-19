using System;

namespace NewLife.IQC.Web.Dtos;

/// <summary>外部对接状态（供录入页展示「上次同步时间」与配置是否就绪）。</summary>
/// <remarks>
/// 只暴露「能否同步」与「上次何时同步/结果如何」，不暴露上游地址、Token 等敏感配置。
/// </remarks>
public class SyncStatusDto
{
    /// <summary>收货单拉取是否启用定时任务。</summary>
    public Boolean ReceiptSyncEnabled { get; set; }

    /// <summary>收货单拉取是否已配置上游地址（未配置时手动触发只会得到提示）。</summary>
    public Boolean ReceiptSyncConfigured { get; set; }

    /// <summary>收货单拉取上次成功水位。</summary>
    public DateTime? ReceiptLastSyncTime { get; set; }

    /// <summary>收货单拉取上次结果摘要。</summary>
    public String ReceiptLastSummary { get; set; }

    /// <summary>检验结果回推是否启用定时任务。</summary>
    public Boolean ResultPushEnabled { get; set; }

    /// <summary>检验结果回推是否已配置上游地址。</summary>
    public Boolean ResultPushConfigured { get; set; }

    /// <summary>检验结果回推上次成功水位。</summary>
    public DateTime? ResultLastPushTime { get; set; }

    /// <summary>检验结果回推上次结果摘要。</summary>
    public String ResultLastSummary { get; set; }
}
