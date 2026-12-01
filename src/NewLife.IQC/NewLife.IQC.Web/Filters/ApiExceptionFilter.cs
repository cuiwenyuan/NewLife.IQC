using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NewLife.IQC.Contracts;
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

// 错误响应体 ApiError 已收敛到 NewLife.IQC.Contracts（与取数代理共用同一份定义），
// 本文件不再重复定义，避免服务端与 Agent 两侧字段漂移。
