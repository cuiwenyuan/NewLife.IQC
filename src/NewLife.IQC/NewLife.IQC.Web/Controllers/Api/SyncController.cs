using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Services.Integration;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 收货单拉取同步接口（内部入口）：供 SPA「同步收货单」按钮与运维手动触发。
/// </summary>
/// <remarks>
/// <para>
/// 对接形态两条，这里只承担**拉取模式**（IQC 主动调 ERP/OA 取数）；
/// **推送模式**（ERP/OA 调 IQC）由 <c>/api/integrations/*</c> 与 <c>/api/receipt</c> 承担。
/// </para>
/// <para>
/// 与 <c>/api/integrations/*</c> 的分工：那边是**给外部系统调用**（appId + Token + IP 白名单），
/// 这边是**内部登录用户调用**（Cube 会话 + <see cref="IqcPermission"/>），两者共用同一套服务实现，
/// 不存在两套同步逻辑。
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
    private readonly ReceiptSyncOptions _receiptOptions;

    /// <summary>实例化同步控制器。</summary>
    /// <param name="receiptSync">收货单拉取服务。</param>
    /// <param name="receiptOptions">收货单拉取配置。</param>
    public SyncController(ReceiptSyncService receiptSync, ReceiptSyncOptions receiptOptions)
    {
        _receiptSync = receiptSync;
        _receiptOptions = receiptOptions;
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

    /// <summary>查询拉取同步状态（配置是否就绪 + 上次水位与摘要）。</summary>
    /// <returns>同步状态。</returns>
    [HttpGet("status")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<SyncStatusDto> Status()
    {
        return Ok(new SyncStatusDto
        {
            ReceiptSyncEnabled = _receiptOptions.Enabled,
            ReceiptSyncConfigured = _receiptOptions.IsConfigured,
            ReceiptLastSyncTime = IntegrationState.GetTime(IntegrationState.ReceiptLastSyncKey),
            ReceiptLastSummary = IntegrationState.Get(IntegrationState.ReceiptLastSummaryKey)
        });
    }
}
