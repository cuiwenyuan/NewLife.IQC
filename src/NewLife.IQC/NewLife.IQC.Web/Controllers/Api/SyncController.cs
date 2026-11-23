using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NewLife.Cube;
using NewLife.IQC.Services.Integration;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 拉取模式同步接口（内部入口）：供 SPA 按钮与运维手动触发 IQC 去 ERP/OA 取数。
/// </summary>
/// <remarks>
/// <para>
/// 对接形态两条，这里只承担**拉取模式**（IQC 主动调上游取数）；
/// **推送模式**（ERP/OA 调 IQC）由 <c>/api/receipt</c> 与 <c>/api/integrations/*</c> 的推送端点承担。
/// </para>
/// <para>
/// 与 <c>/api/integrations/*</c> 的分工：那边是**给外部系统调用**（appId + Token + IP 白名单），
/// 这边是**内部登录用户调用**（Cube 会话 + <see cref="IqcPermission"/>），两者共用同一套服务实现。
/// </para>
/// <para>
/// 界面按钮走内部接口的原因：SPA 持有的是登录态 Cookie，没有外部接口的 appId/Token，
/// 让前端保存一套外部凭证既不安全也没必要。
/// </para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/sync")]
public class SyncController : ControllerBase
{
    private readonly ReceiptSyncService _receiptSync;
    private readonly MasterDataPullService _masterPull;
    private readonly IOptionsMonitor<ReceiptSyncOptions> _receiptOptions;
    private readonly IOptionsMonitor<MasterDataPullOptions> _masterOptions;

    /// <summary>实例化同步控制器。</summary>
    /// <param name="receiptSync">收货单拉取服务。</param>
    /// <param name="masterPull">主数据拉取服务。</param>
    /// <param name="receiptOptions">收货单拉取配置（IOptionsMonitor：随 appsettings 热更新，与各 Service 取值口径一致）。</param>
    /// <param name="masterOptions">主数据拉取配置（同上）。</param>
    /// <remarks>
    /// 这里必须注入 <see cref="IOptionsMonitor{TOptions}"/> 而不是裸的 Options 类型：
    /// Program.cs 只注册了 <c>Configure&lt;T&gt;()</c>，并未注册 T 本身；
    /// 之前注入裸类型会让 DI 无法激活控制器，`GET /api/sync/status` 直接 500（2026-11-23 修复）。
    /// </remarks>
    public SyncController(ReceiptSyncService receiptSync, MasterDataPullService masterPull,
        IOptionsMonitor<ReceiptSyncOptions> receiptOptions, IOptionsMonitor<MasterDataPullOptions> masterOptions)
    {
        _receiptSync = receiptSync;
        _masterPull = masterPull;
        _receiptOptions = receiptOptions;
        _masterOptions = masterOptions;
    }

    /// <summary>手动拉取 ERP/OA 收货单并生成检验单（Pending）。</summary>
    /// <param name="since">可选：显式起点，补拉历史用；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>同步统计（拉取/新建/跳过/失败 + 失败明细）。</returns>
    [HttpPost("receipts")]
    [IqcPermission(IqcPermission.CreateOrder)]
    public async Task<ActionResult<ReceiptSyncService.SyncResult>> PullReceipts([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _receiptSync.SyncAsync(since, cancellationToken);
        return Ok(result);
    }

    /// <summary>手动拉取供应商主数据（自然键 Upsert，不覆盖本地联系人）。</summary>
    /// <param name="since">可选：显式起点；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>拉取统计（新增/更新/跳过）。</returns>
    [HttpPost("suppliers")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public async Task<ActionResult<MasterDataPullService.PullResult>> PullSuppliers([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _masterPull.PullSuppliersAsync(since, cancellationToken);
        return Ok(result);
    }

    /// <summary>手动拉取物料主数据（自然键 Upsert，不覆盖本地质量字段）。</summary>
    /// <param name="since">可选：显式起点；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>拉取统计（新增/更新/跳过）。</returns>
    [HttpPost("item-masters")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public async Task<ActionResult<MasterDataPullService.PullResult>> PullItemMasters([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _masterPull.PullItemMastersAsync(since, cancellationToken);
        return Ok(result);
    }

    /// <summary>查询拉取同步状态（配置是否就绪 + 各链路上次水位与摘要）。</summary>
    /// <returns>同步状态。</returns>
    [HttpGet("status")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<SyncStatusDto> Status()
    {
        var receipt = _receiptOptions.CurrentValue;
        var master = _masterOptions.CurrentValue;
        return Ok(new SyncStatusDto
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
}
