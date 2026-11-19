using System;

namespace NewLife.IQC.SyncAgent.Iqc;

/// <summary>IQC 接口调用失败。</summary>
/// <remarks>
/// 按「能否重试」把失败分成两类，调度器据此决定是否推进水位：
/// <list type="bullet">
/// <item>数据问题（400/404）：重试也没用，属于单据级失败，记日志后继续处理下一单。</item>
/// <item>凭证/链路问题（401/403/5xx/网络异常）：整批都推不上去，属于链路级失败，本轮终止且不推进水位。</item>
/// </list>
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

    /// <summary>是否链路级失败（凭证问题、服务端错误、网络不通）。数据问题返回 false。</summary>
    public Boolean IsChainFailure => StatusCode == 0 || StatusCode == 401 || StatusCode == 403 || StatusCode >= 500;
}
