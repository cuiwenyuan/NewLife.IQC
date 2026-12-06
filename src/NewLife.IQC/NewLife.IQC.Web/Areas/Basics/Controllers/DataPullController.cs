using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NewLife.Cube;
using NewLife.IQC.Services.Integration;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>主数据拉取运维页（Cube 后台，拉取模式的手动入口）。</summary>
/// <remarks>
/// <para>页面由 IQC 自建皮肤承载（Doc/21）：本控制器只提供菜单入口跳转与 JSON 动作，不再输出内联 HTML。</para>
/// <para>权限沿用迁移前口径：登录态由 <see cref="EntityAuthorizeAttribute"/> 负责，动作细粒度由
/// <see cref="IqcPermissionAttribute"/> 负责——收货建单 <see cref="IqcPermission.CreateOrder"/>、
/// 主数据配置 <see cref="IqcPermission.ConfigurePlan"/>、状态查看 <see cref="IqcPermission.EnterResult"/>。
/// 这三者与旧 <c>/api/sync/*</c> 完全一致，换成粗粒度菜单位会改变授权语义。</para>
/// </remarks>
[BasicsArea]
[Menu(65, true, Icon = "fa-cloud-download")]
[DisplayName("主数据拉取")]
public class DataPullController : IqcOpsController
{
    private readonly ReceiptSyncService _receiptSync;
    private readonly MasterDataPullService _masterPull;
    private readonly IOptionsMonitor<ReceiptSyncOptions> _receiptOptions;
    private readonly IOptionsMonitor<MasterDataPullOptions> _masterOptions;

    /// <summary>实例化拉取控制器。</summary>
    /// <param name="receiptSync">收货单拉取服务。</param>
    /// <param name="masterPull">主数据拉取服务。</param>
    /// <param name="receiptOptions">收货单拉取配置。</param>
    /// <param name="masterOptions">主数据拉取配置。</param>
    /// <remarks>必须注入 IOptionsMonitor：Program 只注册 Configure&lt;T&gt;()，裸 T 无法从 DI 解析。</remarks>
    public DataPullController(ReceiptSyncService receiptSync, MasterDataPullService masterPull,
        IOptionsMonitor<ReceiptSyncOptions> receiptOptions, IOptionsMonitor<MasterDataPullOptions> masterOptions)
    {
        _receiptSync = receiptSync;
        _masterPull = masterPull;
        _receiptOptions = receiptOptions;
        _masterOptions = masterOptions;
    }

    /// <summary>本页写操作涉及的业务权限点：建单与主数据配置是两条独立授权。</summary>
    protected override IqcPermission[] WritePermissions => [IqcPermission.CreateOrder, IqcPermission.ConfigurePlan];

    /// <summary>菜单入口：跳到皮肤 SPA 同名路由。</summary>
    /// <returns>重定向到 /Basics/DataPull。</returns>
    [HttpGet]
    [EntityAuthorize]
    public ActionResult Index() => Redirect("/Basics/DataPull");

    /// <summary>查询拉取同步状态（配置是否就绪 + 各链路上次水位与摘要）。</summary>
    /// <returns>同步状态。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Status()
    {
        var receipt = _receiptOptions.CurrentValue;
        var master = _masterOptions.CurrentValue;
        return Json(0, null, new SyncStatusDto
        {
            ReceiptSyncEnabled = receipt.Enabled,
            ReceiptSyncConfigured = receipt.IsConfigured,
            ReceiptLastSyncTime = IntegrationState.GetTime(IntegrationState.ReceiptLastSyncKey),
            ReceiptLastSummary = IntegrationState.Get(IntegrationState.ReceiptLastSummaryKey),
            MasterDataPullEnabled = master.Enabled,
            MasterDataPullConfigured = master.IsConfigured,
            SupplierLastSyncTime = IntegrationState.GetTime(IntegrationState.SupplierLastSyncKey),
            SupplierLastSummary = IntegrationState.Get(IntegrationState.SupplierLastSummaryKey),
            ItemMasterLastSyncTime = IntegrationState.GetTime(IntegrationState.ItemMasterLastSyncKey),
            ItemMasterLastSummary = IntegrationState.Get(IntegrationState.ItemMasterLastSummaryKey)
        });
    }

    /// <summary>手动拉取 ERP/OA 收货单并生成检验单（Pending）。</summary>
    /// <param name="since">可选起点；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>同步统计。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.CreateOrder)]
    public async Task<ActionResult> PullReceipts([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _receiptSync.SyncAsync(since, cancellationToken);
        return Json(0, $"收货单同步完成：新建 {result.Created} / 重复 {result.Duplicated} / 失败 {result.Failed}", result);
    }

    /// <summary>手动拉取供应商主数据。</summary>
    /// <param name="since">可选起点；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>拉取统计。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public async Task<ActionResult> PullSuppliers([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _masterPull.PullSuppliersAsync(since, cancellationToken);
        return Json(0, $"供应商同步完成：新增 {result.Inserted} / 更新 {result.Updated} / 跳过 {result.Skipped}", result);
    }

    /// <summary>手动拉取物料主数据。</summary>
    /// <param name="since">可选起点；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>拉取统计。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public async Task<ActionResult> PullItemMasters([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _masterPull.PullItemMastersAsync(since, cancellationToken);
        return Json(0, $"物料同步完成：新增 {result.Inserted} / 更新 {result.Updated} / 跳过 {result.Skipped}", result);
    }
}
