using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>接口日志查询条件（内部管理员，FR-09-02）。</summary>
public class IntegrationLogQueryDto
{
    /// <summary>接口名（精确，如 Integration.Suppliers）。</summary>
    public String ApiName { get; set; }

    /// <summary>调用方账号（精确）。</summary>
    public String AppId { get; set; }

    /// <summary>请求路径（模糊匹配）。</summary>
    public String Path { get; set; }

    /// <summary>结果：Success / Fail。</summary>
    public String Result { get; set; }

    /// <summary>调用时间起（含）。</summary>
    public DateTime? DateFrom { get; set; }

    /// <summary>调用时间止（不含）。</summary>
    public DateTime? DateTo { get; set; }

    /// <summary>是否只看重放调用；null 表示不限。</summary>
    public Boolean? IsReplay { get; set; }

    /// <summary>页码，从 1 开始。</summary>
    public Int32 PageIndex { get; set; } = 1;

    /// <summary>每页条数，默认 20，上限 200。</summary>
    public Int32 PageSize { get; set; } = 20;
}

/// <summary>接口日志列表项。</summary>
public class IntegrationLogItemDto
{
    /// <summary>日志编号。</summary>
    public Int64 Id { get; set; }

    /// <summary>接口名。</summary>
    public String ApiName { get; set; }

    /// <summary>请求路径（含查询串）。</summary>
    public String RequestPath { get; set; }

    /// <summary>HTTP 方法。</summary>
    public String HttpMethod { get; set; }

    /// <summary>调用方账号。</summary>
    public String AppId { get; set; }

    /// <summary>调用方 IP。</summary>
    public String CallerIp { get; set; }

    /// <summary>调用时间。</summary>
    public DateTime CallTime { get; set; }

    /// <summary>耗时（毫秒）。</summary>
    public Int32 ElapsedMs { get; set; }

    /// <summary>结果：Success / Fail。</summary>
    public String Result { get; set; }

    /// <summary>响应状态码。</summary>
    public Int32 StatusCode { get; set; }

    /// <summary>是否重放调用。</summary>
    public Boolean IsReplay { get; set; }

    /// <summary>重放源日志编号（0 表示原始调用）。</summary>
    public Int64 SourceLogId { get; set; }

    /// <summary>重放操作人。</summary>
    public String Operator { get; set; }

    /// <summary>入参（脱敏截断，仅展示用）。</summary>
    public String RequestBody { get; set; }

    /// <summary>出参摘要 / 异常信息。</summary>
    public String ResponseBody { get; set; }

    /// <summary>是否保存了完整入参，可重放。</summary>
    public Boolean CanReplay { get; set; }

    /// <summary>该记录的重放次数（仅原始调用记录统计）。</summary>
    public Int32 ReplayCount { get; set; }
}

/// <summary>接口日志重放结果。</summary>
public class IntegrationLogReplayResultDto
{
    /// <summary>原始日志编号。</summary>
    public Int64 SourceLogId { get; set; }

    /// <summary>本次重放新写入的日志编号。</summary>
    public Int64 NewLogId { get; set; }

    /// <summary>业务是否成功。</summary>
    public Boolean Success { get; set; }

    /// <summary>本次重放对应的状态码。</summary>
    public Int32 StatusCode { get; set; }

    /// <summary>结果说明。</summary>
    public String Message { get; set; }
}

/// <summary>接口日志详情（含重放链）。</summary>
public class IntegrationLogDetailDto
{
    /// <summary>日志主体。</summary>
    public IntegrationLogItemDto Log { get; set; }

    /// <summary>该日志的重放记录（按时间倒序）。</summary>
    public IList<IntegrationLogItemDto> Replays { get; set; } = new List<IntegrationLogItemDto>();
}
