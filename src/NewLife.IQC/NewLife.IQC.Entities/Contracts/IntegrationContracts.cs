using System;

namespace NewLife.IQC.Entities.Contracts;

/// <summary>收货单取消请求（外部接口 API-05 输入契约）。</summary>
/// <remarks>
/// 放在实体工程而非 Web 层：接口重放服务（<c>IntegrationReplayService</c>）需要用同一契约反序列化
/// 历史入参并复用同一段业务逻辑，若定义在 Web 层会导致 Services 反向依赖 Web。
/// <para>仅保留收货单号：<c>Receipt</c> 无备注字段，取消原因暂不落库，由接口日志（<c>ApiLog</c>）留存调用上下文。</para>
/// </remarks>
public class ReceiptCancelRequest
{
    /// <summary>收货单号（必填）。</summary>
    public String RCNumber { get; set; }
}
