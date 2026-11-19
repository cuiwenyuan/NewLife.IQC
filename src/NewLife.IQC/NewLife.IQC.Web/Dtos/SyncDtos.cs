using System;

namespace NewLife.IQC.Web.Dtos;

/// <summary>拉取模式同步状态（供录入页展示「上次同步时间」与配置是否就绪）。</summary>
/// <remarks>
/// 只暴露「能否拉取」与「上次何时拉取/结果如何」，不暴露上游地址、Token 等敏感配置。
/// </remarks>
public class SyncStatusDto
{
    /// <summary>收货单拉取是否启用定时任务。</summary>
    public Boolean ReceiptSyncEnabled { get; set; }

    /// <summary>收货单拉取是否已配置上游地址（未配置时手动触发只会得到提示）。</summary>
    public Boolean ReceiptSyncConfigured { get; set; }

    /// <summary>收货单上次成功拉取的水位。</summary>
    public DateTime? ReceiptLastSyncTime { get; set; }

    /// <summary>收货单上次拉取结果摘要。</summary>
    public String ReceiptLastSummary { get; set; }

    /// <summary>主数据（供应商/物料）拉取是否启用定时任务。</summary>
    public Boolean MasterDataPullEnabled { get; set; }

    /// <summary>主数据拉取是否已配置上游地址。</summary>
    public Boolean MasterDataPullConfigured { get; set; }

    /// <summary>供应商上次成功拉取的水位。</summary>
    public DateTime? SupplierLastSyncTime { get; set; }

    /// <summary>供应商上次拉取结果摘要。</summary>
    public String SupplierLastSummary { get; set; }

    /// <summary>物料上次成功拉取的水位。</summary>
    public DateTime? ItemMasterLastSyncTime { get; set; }

    /// <summary>物料上次拉取结果摘要。</summary>
    public String ItemMasterLastSummary { get; set; }
}
