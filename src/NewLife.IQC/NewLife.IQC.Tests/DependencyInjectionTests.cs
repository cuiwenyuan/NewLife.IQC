using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Web.Controllers.Api;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// DI 契约测试：防止「控制器注入了容器里不存在的类型」这类只有运行时才炸的问题。
/// </summary>
/// <remarks>
/// 背景（2026-11-23）：`SyncController` 曾把 <c>ReceiptSyncOptions</c>（裸 Options 类型）写进构造函数，
/// 而 `Program.cs` 只注册了 <c>Configure&lt;T&gt;()</c>（即 <c>IOptionsMonitor&lt;T&gt;</c> / <c>IOptions&lt;T&gt;</c>），
/// 从未注册 T 本身。当时页面探测 `GET /api/sync/status`（现为 `GET /api/Basics/DataPull/Status`），
/// 控制器无法被激活 → `InvalidOperationException: Unable to resolve service ...` → 500，
/// 用户看到的是「服务器内部错误，请联系管理员」。
/// 这里用反射把这条约定钉死：Options 配置一律通过 IOptions* 注入，不再出现裸类型参数。
/// </remarks>
public class DependencyInjectionTests
{
    [Fact(DisplayName = "DI：控制器构造函数不得直接注入裸 Options 类型（须走 IOptions / IOptionsMonitor）")]
    public void Controllers_MustNotInjectRawOptions()
    {
        var parameters = typeof(InspectionOrderController).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Select(p => new { Controller = t.Name, Parameter = p.ParameterType }))
            .ToList();

        // 防「测试形同虚设」：确认反射真的扫到了控制器构造函数参数
        Assert.True(parameters.Count > 0, "未扫描到任何控制器构造函数参数，反射条件可能已失效");

        var offenders = parameters
            .Where(x => x.Parameter.Name.EndsWith("Options", StringComparison.Ordinal))
            .Select(x => $"{x.Controller} → {x.Parameter.Name}")
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        Assert.True(offenders.Count == 0,
            "以下控制器注入了裸 Options 类型，容器里只有 IOptions<T>，运行时会 500：" +
            Environment.NewLine + String.Join(Environment.NewLine, offenders) +
            Environment.NewLine + "改法：构造函数改注入 IOptionsMonitor<T>，动作里取 .CurrentValue。");
    }
}
