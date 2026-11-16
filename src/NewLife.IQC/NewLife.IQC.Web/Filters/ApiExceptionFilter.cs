using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NewLife.IQC.Services;
using NewLife.Log;

namespace NewLife.IQC.Web.Filters;

/// <summary>
/// API 统一异常处理过滤器。
/// </summary>
/// <remarks>
/// <para>
/// 仅作用于路径以 <c>/api/</c> 开头的请求，避免干扰 NewLife.Cube 后台的 MVC 页面
/// （Cube 页面有自己的错误页与异常处理链路）。
/// </para>
/// <para>映射规则：</para>
/// <list type="bullet">
/// <item><description><see cref="IqcBusinessException"/>（预期业务中断，如缺检验方案）⇒ HTTP 400，返回业务提示文案；</description></item>
/// <item><description>其余未捕获异常 ⇒ HTTP 500，仅返回通用提示并记录日志，不向调用方泄露堆栈。</description></item>
/// </list>
/// </remarks>
public class ApiExceptionFilter : IExceptionFilter
{
    /// <summary>处理动作执行期间抛出的异常。</summary>
    /// <param name="context">异常上下文。</param>
    public void OnException(ExceptionContext context)
    {
        var path = context.HttpContext.Request.Path.Value;
        if (path == null || !path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) return;

        if (context.Exception is IqcBusinessException bex)
        {
            // 预期内的业务中断：400 + 可直接展示给用户的文案
            context.Result = new ObjectResult(new ApiError { Code = 400, Message = bex.Message })
            {
                StatusCode = 400
            };
            context.ExceptionHandled = true;
            return;
        }

        // 非预期异常：记录完整堆栈，对外只给通用提示
        XTrace.WriteException(context.Exception);
        context.Result = new ObjectResult(new ApiError { Code = 500, Message = "服务器内部错误，请联系管理员" })
        {
            StatusCode = 500
        };
        context.ExceptionHandled = true;
    }
}

/// <summary>API 统一错误响应体。</summary>
public class ApiError
{
    /// <summary>错误码（与 HTTP 状态码一致）。</summary>
    public Int32 Code { get; set; }

    /// <summary>错误提示文案（业务异常可直接展示给用户）。</summary>
    public String Message { get; set; }
}
