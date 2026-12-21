using System;

namespace NewLife.IQC.Services;

/// <summary>应用服务结果的业务状态（与 HTTP 状态码解耦：由 Web 层决定映射到哪个状态码）。</summary>
public enum ServiceStatus
{
    /// <summary>成功。</summary>
    Success = 0,

    /// <summary>入参不合法（Web 层映射 400）。</summary>
    Invalid = 1,

    /// <summary>目标不存在（Web 层映射 404）。</summary>
    NotFound = 2,

    /// <summary>与当前状态冲突（Web 层映射 409）。</summary>
    Conflict = 3,
}

/// <summary>
/// 应用服务结果包装：状态 + 可直接展示给用户的提示 + 返回值。
/// </summary>
/// <typeparam name="T">返回值类型。</typeparam>
/// <remarks>
/// 为什么不用抛异常表达「不存在 / 冲突」：这三类是**预期内的业务分支**，不是异常。
/// 用结果对象表达，服务层不必知道 HTTP 语义，控制器也不必用 try/catch 猜状态码；
/// 真正的意外（数据库异常等）继续向上抛，由 <c>ApiExceptionFilter</c> 统一处理。
/// </remarks>
/// <example>
/// 控制器薄壳的标准写法——服务给结果，控制器只做状态码映射：
/// <code>
/// var result = _service.Create(dto);
/// if (!result.IsSuccess) return BadRequest(new ApiError { Code = (Int32)result.Status, Message = result.Message });
/// return Ok(result.Value);
/// </code>
/// </example>
public class ServiceResult<T>
{
    /// <summary>业务状态。</summary>
    public ServiceStatus Status { get; init; }

    /// <summary>失败提示（成功时为空）。文案可直接展示给用户。</summary>
    public String Message { get; init; }

    /// <summary>返回值（仅成功时有意义）。</summary>
    public T Value { get; init; }

    /// <summary>是否成功。</summary>
    public Boolean IsSuccess => Status == ServiceStatus.Success;

    /// <summary>构造成功结果。</summary>
    /// <param name="value">返回值。</param>
    /// <returns>成功结果。</returns>
    public static ServiceResult<T> Ok(T value) => new() { Status = ServiceStatus.Success, Value = value };

    /// <summary>构造入参不合法结果。</summary>
    /// <param name="message">失败原因。</param>
    /// <returns>结果。</returns>
    public static ServiceResult<T> Invalid(String message) => new() { Status = ServiceStatus.Invalid, Message = message };

    /// <summary>构造「不存在」结果。</summary>
    /// <param name="message">失败原因。</param>
    /// <returns>结果。</returns>
    public static ServiceResult<T> NotFound(String message) => new() { Status = ServiceStatus.NotFound, Message = message };

    /// <summary>构造「状态冲突」结果。</summary>
    /// <param name="message">失败原因。</param>
    /// <returns>结果。</returns>
    public static ServiceResult<T> Conflict(String message) => new() { Status = ServiceStatus.Conflict, Message = message };
}
