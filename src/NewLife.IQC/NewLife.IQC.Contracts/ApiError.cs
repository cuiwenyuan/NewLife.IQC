using System;

namespace NewLife.IQC.Contracts;

/// <summary>API 统一错误响应体（<c>{"code":400,"message":"..."}</c>）。</summary>
/// <remarks>
/// 服务端由 <c>ApiExceptionFilter</c> 与各控制器统一返回本类型，取数代理按同一类型解析，
/// 保证「错误码 + 可直接展示的文案」两侧口径一致。
/// </remarks>
public class ApiError
{
    /// <summary>错误码（与 HTTP 状态码一致）。</summary>
    public Int32 Code { get; set; }

    /// <summary>错误提示文案（业务异常可直接展示给用户）。</summary>
    public String Message { get; set; }
}
