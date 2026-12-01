using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>接口调用日志写入、查询与重放测试（FR-09-02，B1）。</summary>
public class IntegrationLogTests
{
    #region 过滤器：写入
    /// <summary>跑一遍日志过滤器，返回被写入的日志（无写入返回 null）。</summary>
    private static ApiLog RunFilter(String method, String path, String body, IActionResult result, Exception exception = null)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;

        // 路径与查询串必须分开设置：PathString 不会把 '?' 之后的当查询串
        var qIndex = path.IndexOf('?');
        if (qIndex >= 0)
        {
            http.Request.Path = path.Substring(0, qIndex);
            http.Request.QueryString = new QueryString(path.Substring(qIndex));
        }
        else
        {
            http.Request.Path = path;
        }

        http.Request.Headers[NewLife.IQC.Web.Security.ExternalApiAuthenticator.AppIdHeader] = "erp";
        http.Connection.RemoteIpAddress = IPAddress.Loopback;

        if (body != null)
        {
            http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
            http.Request.ContentLength = Encoding.UTF8.GetByteCount(body);
            http.Request.ContentType = "application/json";
        }

        var descriptor = new ControllerActionDescriptor
        {
            ActionName = "Suppliers",
            ControllerName = "Integration",
            ControllerTypeInfo = typeof(IntegrationController).GetTypeInfo()
        };

        var actionContext = new ActionContext(http, new RouteData(), descriptor);
        var filters = new List<IFilterMetadata>();

        var executing = new ResourceExecutingContext(actionContext, filters, new List<IValueProviderFactory>());
        var executed = new ResourceExecutedContext(actionContext, filters)
        {
            Result = result,
            Exception = exception,
            ExceptionHandled = exception != null
        };

        var filter = new ApiLogFilter();
        filter.OnResourceExecutionAsync(executing, () => Task.FromResult(executed)).GetAwaiter().GetResult();

        var all = ApiLog.FindAll();
        return all.Count == 0 ? null : all[0];
    }

    [Fact(DisplayName = "接口日志：成功调用写入路径/账号/状态码/完整入参")]
    public void Filter_Success_WritesLog()
    {
        TestDb.NewDb();

        const String json = "[{\"supplierCode\":\"SUP-L1\"}]";
        var log = RunFilter("POST", "/api/integrations/suppliers", json, new OkObjectResult(new { inserted = 1 }));

        Assert.NotNull(log);
        Assert.Equal("Integration.Suppliers", log.ApiName);
        Assert.Equal("/api/integrations/suppliers", log.RequestPath);
        Assert.Equal("POST", log.HttpMethod);
        Assert.Equal("erp", log.AppId);
        Assert.Equal(200, log.StatusCode);
        Assert.Equal("Success", log.Result);
        Assert.Equal(json, log.ReplayPayload);
        Assert.False(log.IsReplay);
        Assert.Equal(0L, log.SourceLogId);
    }

    [Fact(DisplayName = "接口日志：400 响应记为 Fail")]
    public void Filter_BadRequest_MarksFail()
    {
        TestDb.NewDb();

        var log = RunFilter("POST", "/api/integrations/item-masters", "[]", new BadRequestObjectResult(new { code = 400 }));

        Assert.NotNull(log);
        Assert.Equal(400, log.StatusCode);
        Assert.Equal("Fail", log.Result);
    }

    [Fact(DisplayName = "接口日志：未处理异常记为 500 并保留异常信息")]
    public void Filter_Exception_MarksFail()
    {
        TestDb.NewDb();

        var log = RunFilter("POST", "/api/integrations/receipts/cancel", "{}", null, new InvalidOperationException("数据库不可用"));

        Assert.NotNull(log);
        Assert.Equal(500, log.StatusCode);
        Assert.Equal("Fail", log.Result);
        Assert.Contains("数据库不可用", log.ResponseBody);
    }

    [Fact(DisplayName = "接口日志：非外部接口路径不写日志")]
    public void Filter_OtherPath_NoLog()
    {
        TestDb.NewDb();

        var log = RunFilter("POST", "/api/inspection-order", "{}", new OkObjectResult(new { }));

        Assert.Null(log);
    }

    [Fact(DisplayName = "接口日志：GET 请求不保存入参原文")]
    public void Filter_Get_NoPayload()
    {
        TestDb.NewDb();

        var log = RunFilter("GET", "/api/integrations/results?poNumber=PO1", null, new OkObjectResult(new { total = 0 }));

        Assert.NotNull(log);
        Assert.Null(log.ReplayPayload);
        Assert.Equal("/api/integrations/results?poNumber=PO1", log.RequestPath);
    }
    #endregion

    #region 查询
    [Fact(DisplayName = "接口日志查询：按结果与路径过滤 + 分页")]
    public void SearchPaged_FiltersAndPages()
    {
        TestDb.NewDb();

        for (var i = 1; i <= 3; i++)
        {
            new ApiLog
            {
                ApiName = "Integration.Suppliers",
                RequestPath = "/api/integrations/suppliers",
                HttpMethod = "POST",
                AppId = "erp",
                CallTime = DateTime.Now,
                Result = i == 1 ? "Fail" : "Success",
                StatusCode = i == 1 ? 400 : 200
            }.Insert();
        }

        var page = ApiLog.SearchPaged(null, null, "suppliers", "Success", DateTime.Now.AddDays(-1), DateTime.Now.AddDays(1), null, 1, 1, out var total);
        Assert.Equal(2, total);
        Assert.Single(page);

        var failed = ApiLog.SearchPaged("Integration.Suppliers", "erp", null, "Fail", DateTime.Now.AddDays(-1), DateTime.Now.AddDays(1), false, 1, 20, out var failTotal);
        Assert.Equal(1, failTotal);
        Assert.Equal(400, failed[0].StatusCode);
    }

    [Fact(DisplayName = "接口日志分页：逐页不重复、越界返回空但总数不变（数据库侧分页）")]
    public void SearchPaged_PagesDoNotOverlap()
    {
        TestDb.NewDb();

        for (var i = 1; i <= 5; i++)
        {
            new ApiLog
            {
                ApiName = "Integration.Suppliers",
                RequestPath = "/api/integrations/suppliers",
                HttpMethod = "POST",
                AppId = "erp",
                CallTime = DateTime.Now,
                Result = "Success",
                StatusCode = 200
            }.Insert();
        }

        DateTime start = DateTime.Now.AddDays(-1), end = DateTime.Now.AddDays(1);

        var first = ApiLog.SearchPaged("Integration.Suppliers", null, null, "Success", start, end, null, 1, 2, out var total1);
        var second = ApiLog.SearchPaged("Integration.Suppliers", null, null, "Success", start, end, null, 2, 2, out var total2);
        var beyond = ApiLog.SearchPaged("Integration.Suppliers", null, null, "Success", start, end, null, 9, 2, out var total3);

        // 总数每次都从 FindCount 拿，不随当前页内容变化
        Assert.Equal(5, total1);
        Assert.Equal(5, total2);
        Assert.Equal(5, total3);
        Assert.Equal(2, first.Count);
        Assert.Equal(2, second.Count);
        Assert.Empty(beyond);
        Assert.Empty(first.Select(e => e.Id).Intersect(second.Select(e => e.Id)));
    }

    [Fact(DisplayName = "接口日志控制器：区间超 90 天被拒绝")]
    public void Controller_Get_RangeTooLong_Rejected()
    {
        TestDb.NewDb();

        var action = new IntegrationLogController().Get(new IntegrationLogQueryDto
        {
            DateFrom = DateTime.Now.AddDays(-200),
            DateTo = DateTime.Now
        });

        var bad = Assert.IsType<BadRequestObjectResult>(action.Result);
        Assert.Equal(400, bad.StatusCode);
    }

    [Fact(DisplayName = "接口日志控制器：查询返回分页结果")]
    public void Controller_Get_ReturnsPaged()
    {
        TestDb.NewDb();

        new ApiLog
        {
            ApiName = "Integration.Results",
            RequestPath = "/api/integrations/results?poNumber=PO1",
            HttpMethod = "GET",
            AppId = "erp",
            CallTime = DateTime.Now,
            Result = "Success",
            StatusCode = 200
        }.Insert();

        var action = new IntegrationLogController().Get(new IntegrationLogQueryDto());

        var ok = Assert.IsType<OkObjectResult>(action.Result);
        var paged = Assert.IsType<PagedResult<IntegrationLogItemDto>>(ok.Value);
        Assert.Equal(1, paged.Total);
        Assert.True(paged.Items[0].CanReplay);
    }
    #endregion

    #region 重放
    private static ApiLog SeedSourceLog(String path, String method, String payload, String apiName = "Integration.Suppliers")
    {
        var log = new ApiLog
        {
            ApiName = apiName,
            RequestPath = path,
            HttpMethod = method,
            AppId = "erp",
            CallerIp = "10.0.0.9",
            CallTime = DateTime.Now.AddMinutes(-5),
            ElapsedMs = 12,
            Result = "Success",
            StatusCode = 200,
            RequestBody = payload,
            ReplayPayload = payload
        };
        log.Insert();
        return log;
    }

    [Fact(DisplayName = "重放：供应商同步重新执行业务并写重放链日志")]
    public void Replay_Suppliers_AppliesAndLogsChain()
    {
        TestDb.NewDb();

        var source = SeedSourceLog("/api/integrations/suppliers", "POST",
            "[{\"supplierCode\":\"SUP-RP1\",\"name\":\"重放供应商\"}]");

        var outcome = new IntegrationReplayService().Replay(source, "admin");

        Assert.True(outcome.Success);
        Assert.Equal(200, outcome.StatusCode);
        Assert.NotNull(Supplier.FindBySupplierCode("SUP-RP1"));

        var replays = ApiLog.FindReplays(source.Id);
        Assert.Single(replays);
        Assert.True(replays[0].IsReplay);
        Assert.Equal(source.Id, replays[0].SourceLogId);
        Assert.Equal("admin", replays[0].Operator);
        Assert.Equal(outcome.NewLogId, replays[0].Id);
    }

    [Fact(DisplayName = "重放：已成功调用允许再次重放，形成多条重放链")]
    public void Replay_SuccessTwice_KeepsChain()
    {
        TestDb.NewDb();

        var source = SeedSourceLog("/api/integrations/item-masters", "POST",
            "[{\"itemCode\":\"M-RP1\",\"itemName\":\"重放物料\"}]", "Integration.ItemMasters");
        var service = new IntegrationReplayService();

        var first = service.Replay(source, "admin");
        var second = service.Replay(source, "admin");

        Assert.True(first.Success);
        Assert.True(second.Success);
        Assert.Equal(2, ApiLog.FindReplays(source.Id).Count);
        // 幂等：物料编码唯一，重放两次仍只有一条
        Assert.NotNull(ItemMaster.FindByItemCode("M-RP1"));
    }

    [Fact(DisplayName = "重放：无完整入参的 POST 日志返回 409 不可重放")]
    public void Replay_NoPayload_NotReplayable()
    {
        TestDb.NewDb();

        var source = SeedSourceLog("/api/integrations/receipts/cancel", "POST", null);
        source.ReplayPayload = null;
        source.Update();

        var outcome = new IntegrationReplayService().Replay(source, "admin");

        Assert.False(outcome.Success);
        Assert.Equal(409, outcome.StatusCode);
        Assert.Contains("无法重放", outcome.Message);
    }

    [Fact(DisplayName = "重放：未知路径返回 400")]
    public void Replay_UnknownPath_Rejected()
    {
        TestDb.NewDb();

        var source = SeedSourceLog("/api/integrations/unknown", "POST", "{}");

        var outcome = new IntegrationReplayService().Replay(source, "admin");

        Assert.False(outcome.Success);
        Assert.Equal(400, outcome.StatusCode);
        Assert.Contains("不支持重放", outcome.Message);
    }

    [Fact(DisplayName = "重放：收货单不存在返回 404 并落失败日志")]
    public void Replay_CancelMissingReceipt_Returns404()
    {
        TestDb.NewDb();

        var source = SeedSourceLog("/api/integrations/receipts/cancel", "POST",
            "{\"rcNumber\":\"RC-NOT-EXIST\"}", "Integration.CancelReceipt");

        var outcome = new IntegrationReplayService().Replay(source, "admin");

        Assert.False(outcome.Success);
        Assert.Equal(404, outcome.StatusCode);

        var replay = ApiLog.FindReplays(source.Id)[0];
        Assert.Equal("Fail", replay.Result);
        Assert.Equal(404, replay.StatusCode);
    }

    [Fact(DisplayName = "重放：结果查询复现原查询串并命中")]
    public void Replay_Results_ReparsesQuery()
    {
        TestDb.NewDb();

        new InspectionOrder
        {
            OrderNo = "IQC-RP-Q1",
            RCNumber = "RC-RP",
            RCLineNo = 1,
            PONumber = "PO-RP",
            POLineNo = "10",
            SequenceNo = 1,
            InspectCount = 1,
            ItemCode = "M001",
            SupplierCode = "SUP1",
            Status = "Completed",
            Disposition = "Accept",
            IsLocked = true,
            CreateUserName = "tester",
            CreateTime = DateTime.Now
        }.Insert();

        var source = SeedSourceLog("/api/integrations/results?poNumber=PO-RP&pageIndex=1&pageSize=10", "GET", null, "Integration.Results");

        var outcome = new IntegrationReplayService().Replay(source, "admin");

        Assert.True(outcome.Success);
        Assert.Contains("命中 1 条", outcome.Message);
    }

    [Fact(DisplayName = "重放控制器：不存在的日志返回 404")]
    public void Controller_Replay_MissingLog_Returns404()
    {
        TestDb.NewDb();

        var action = new IntegrationLogController().Replay(999999);

        Assert.IsType<NotFoundObjectResult>(action.Result);
    }

    [Fact(DisplayName = "重放辅助：路径归一化与查询串解析")]
    public void Helpers_NormalizePathAndParseQuery()
    {
        Assert.Equal("/api/integrations/results", IntegrationReplayService.GetPath("/api/integrations/results/?poNumber=PO1"));
        Assert.Equal("/api/integrations/suppliers", IntegrationReplayService.GetPath("/API/Integrations/Suppliers/"));

        var query = IntegrationReplayService.ParseQuery("/api/integrations/results?poNumber=PO1&supplierCode=SUP%201");
        Assert.Equal("PO1", query["poNumber"]);
        Assert.Equal("SUP 1", query["supplierCode"]);
        // 键忽略大小写
        Assert.Equal("PO1", query["PONUMBER"]);
    }
    #endregion
}
