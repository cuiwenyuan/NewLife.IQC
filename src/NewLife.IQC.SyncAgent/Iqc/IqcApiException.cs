using System;

namespace NewLife.IQC.SyncAgent.Iqc;

/// <summary>IQC 接口调用失败。</summary>
/// <remarks>
/// 按「能否重试」把失败分成两类，调度器据此决定是否推进水位：
/// <list type="bullet">
/// <item>数据问题（400/404 等 4xx）：重试也没用，属于单据级失败，记日志后继续处理下一单。</item>
/// <item>凭证/链路问题（401/403/408/429/5xx/网络异常）：整批都推不上去，属于链路级失败，本轮终止且不推进水位。</item>
/// </list>
/// <para>
/// 408（请求超时）与 429（限流）是**临时性**故障：服务端明确要求稍后重试，当前单据并未被判为数据错误。
/// 旧实现把它们当单据级失败并推进水位，会让这张单永久丢失（下轮不再推送）。据此归入链路级失败。
/// </para>
/// </remarks>
public class IqcApiException : Exception
{
    /// <summary>HTTP 状态码；网络层异常（连不上/超时）为 0。</summary>
    public Int32 StatusCode { get; }

    /// <summary>服务端返回的原始响应体，排错时看这个。</summary>
    public String Body { get; }

    /// <summary>实例化。</summary>
    /// <param name="statusCode">HTTP 状态码，网络异常传 0。</param>
    /// <param name="message">错误说明。</param>
    /// <param name="body">原始响应体。</param>
    /// <param name="inner">内部异常。</param>
    public IqcApiException(Int32 statusCode, String message, String body = null, Exception inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        Body = body;
    }

    /// <summary>
    /// 是否链路级失败（凭证问题、请求超时、限流、服务端错误、网络不通）。
    /// 408/429 属临时性链路故障，重试有意义，不能当单据级失败推进水位；数据问题返回 false。
    /// </summary>
    public Boolean IsChainFailure => StatusCode == 0 || StatusCode == 401 || StatusCode == 403
        || StatusCode == 408 || StatusCode == 429 || StatusCode >= 500;
}
