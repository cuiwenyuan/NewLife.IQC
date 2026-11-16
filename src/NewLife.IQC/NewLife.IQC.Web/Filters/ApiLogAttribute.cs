using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Security;
using NewLife.Log;

namespace NewLife.IQC.Web.Filters;

/// <summary>
/// 接口日志特性：挂在外部接口控制器上，自动把每次调用写入 <see cref="ApiLog"/>（FR-09-02）。
/// </summary>
/// <remarks>
/// 用 <see cref="TypeFilterAttribute"/> 而不是直接实现过滤器特性，便于后续给过滤器注入依赖（如配置、时钟）。
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class ApiLogAttribute : TypeFilterAttribute
{
    /// <summary>实例化接口日志特性。</summary>
    public ApiLogAttribute() : base(typeof(ApiLogFilter)) { }
}

/// <summary>
/// 接口调用日志过滤器：记录路径、方法、调用方账号、请求体、响应状态、耗时，供追溯与重放。
/// </summary>
/// <remarks>
/// <para>
/// 实现为 <see cref="IAsyncResourceFilter"/> 而非动作过滤器，原因有二：
/// 一是资源过滤器在模型绑定之前执行，此时 <c>EnableBuffering()</c> 才来得及生效，动作过滤器阶段请求体已被读取；
/// 二是它能包住模型绑定异常，失败调用同样能留下日志。
/// </para>
/// <para>
/// **认证失败（401）不写日志**：认证在授权过滤器阶段短路，请求不会进入资源过滤器。
/// 这是有意的——若为未认证请求写库，攻击者可用垃圾请求放大数据库写入；认证稽核应看网关/Cube 登录日志。
/// </para>
/// <para>
/// 只记录 <c>/api/integrations/*</c> 外部接口调用；内部业务 API 的审计走 Cube 操作日志与 <c>ChangeLog</c>。
/// </para>
/// </remarks>
public class ApiLogFilter : IAsyncResourceFilter
{
    /// <summary>完整入参留存上限（字节）。超限不保存原文，该记录将不可重放。</summary>
    private const Int32 MaxReplayPayloadLength = 512 * 1024;

    /// <summary>资源执行前后写入接口日志。</summary>
    /// <param name="context">资源执行上下文。</param>
    /// <param name="next">后续管道。</param>
    /// <returns>异步任务。</returns>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));
        if (next == null) throw new ArgumentNullException(nameof(next));

        var request = context.HttpContext.Request;

        // 必须在模型绑定前开缓冲，否则动作执行后无法回读请求体。
        request.EnableBuffering();

        var watch = Stopwatch.StartNew();
        var executed = await next();
        watch.Stop();

        try
        {
            WriteLog(context, executed, watch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            // 日志写入失败绝不能影响业务响应，记录异常后放行。
            XTrace.WriteException(ex);
        }
    }

    private static void WriteLog(ResourceExecutingContext context, ResourceExecutedContext executed, Int64 elapsedMs)
    {
        var request = context.HttpContext.Request;
        var path = request.Path.Value ?? String.Empty;

        // 只记录外部接口；特性误挂到其他控制器时不产生噪音日志。
        if (!path.StartsWith("/api/integrations", StringComparison.OrdinalIgnoreCase)) return;

        var body = ReadBody(request);
        var failed = executed.Exception != null;
        var status = failed ? ResolveExceptionStatus(executed.Exception) : ResolveStatusCode(executed.Result);

        var log = new ApiLog
        {
            ApiName = ResolveApiName(context),
            RequestPath = Truncate(request.Path + request.QueryString.Value, 300),
            HttpMethod = request.Method,
            AppId = request.Headers[ExternalApiAuthenticator.AppIdHeader].ToString(),
            CallerIp = context.HttpContext.Connection.RemoteIpAddress?.ToString(),
            CallTime = DateTime.Now,
            ElapsedMs = (Int32)elapsedMs,
            Result = failed || status >= 400 ? "Fail" : "Success",
            StatusCode = status,
            RequestBody = Truncate(body, 2000),
            ResponseBody = Truncate(failed ? executed.Exception.Message : null, 2000),
            ReplayPayload = body != null && body.Length <= MaxReplayPayloadLength ? body : null,
            IsReplay = false,
            SourceLogId = 0,
            Operator = null
        };
        log.Insert();
    }

    /// <summary>记录用接口名：以「Integration.动作名」标识，长度稳定且便于分组统计。</summary>
    private static String ResolveApiName(ResourceExecutingContext context)
    {
        if (context.ActionDescriptor is ControllerActionDescriptor descriptor)
            return $"Integration.{descriptor.ActionName}";

        return "Integration.Unknown";
    }

    /// <summary>读取请求体（缓冲流回绕读取，读完复位，避免影响后续绑定）。</summary>
    private static String ReadBody(HttpRequest request)
    {
        var method = request.Method;
        if (!HttpMethods.IsPost(method) && !HttpMethods.IsPut(method) && !HttpMethods.IsPatch(method)) return null;
        if (request.Body == null || !request.Body.CanSeek) return null;
        if (request.ContentLength == 0) return null;

        request.Body.Position = 0;
        using var reader = new StreamReader(request.Body, Encoding.UTF8, false, 4096, leaveOpen: true);
        var text = reader.ReadToEnd();
        request.Body.Position = 0;

        return text;
    }

    /// <summary>从动作结果推断状态码（与默认 IActionResult 行为一致）。</summary>
    private static Int32 ResolveStatusCode(IActionResult result) => result switch
    {
        ObjectResult obj => obj.StatusCode ?? StatusCodes.Status200OK,
        StatusCodeResult code => code.StatusCode,
        JsonResult json => json.StatusCode ?? StatusCodes.Status200OK,
        _ => StatusCodes.Status200OK
    };

    /// <summary>
    /// 从异常推断状态码。映射规则与 <see cref="ApiExceptionFilter"/> 保持一致：
    /// 业务异常 400，其余 500。
    /// </summary>
    private static Int32 ResolveExceptionStatus(Exception exception)
        => exception is IqcBusinessException ? StatusCodes.Status400BadRequest : StatusCodes.Status500InternalServerError;

    private static String Truncate(String text, Int32 max)
    {
        if (String.IsNullOrEmpty(text)) return text;
        if (text.Length <= max) return text;

        return text.Substring(0, max - 3) + "...";
    }
}
