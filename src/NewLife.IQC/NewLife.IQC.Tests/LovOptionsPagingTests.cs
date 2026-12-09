using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.Cube.Services;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Controllers.Api;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 远程值集守卫：方案 / 检验项目 / 检具的下拉必须真分页（服务端过滤 + 只回当页），
/// 且 LovList 声明必须被 Cube 注册表扫描到，否则前端拿不到值集元数据。
/// </summary>
public class LovOptionsPagingTests
{
    [Fact(DisplayName = "远程值集：三个 LovCode 都能被 Cube 注册表发现，且声明了同源分页地址")]
    public void LovRegistry_DiscoversCodes()
    {
        var scan = typeof(LovRegistry).GetMethod("TryScan",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.NotNull(scan);
        scan!.Invoke(null, null);

        var expected = new (String Code, String Url)[]
        {
            ("List.IQC.InspectPlan", "/api/lov-options/inspect-plans"),
            ("List.IQC.InspectItem", "/api/lov-options/inspect-items"),
            ("List.IQC.Gauge", "/api/lov-options/gauges")
        };
        foreach (var item in expected)
        {
            var descriptor = LovRegistry.FindList(item.Code);
            Assert.NotNull(descriptor);
            Assert.Equal(item.Url, descriptor!.Config?.RequestUrl);
            Assert.True(descriptor.Config?.Pageable);
            Assert.True(descriptor.SearchFields?.Count > 0);
        }
    }

    [Fact(DisplayName = "远程值集：方案分页只回当页，关键字过滤且总数随过滤重算")]
    public void InspectPlan_SearchPaged()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            for (var i = 1; i <= 120; i++)
                new InspectPlan { PlanCode = $"PV-{i:D3}", Category = InspectPlan.CategoryVisual, Version = 1 }.Insert();

            var p1 = InspectPlan.Finder.SearchPaged(null, 1, 50, out var total1);
            var p3 = InspectPlan.Finder.SearchPaged(null, 3, 50, out var total3);
            Assert.Equal(120, total1);
            Assert.Equal(50, p1.Count);
            Assert.Equal("PV-001", p1[0].PlanCode);
            Assert.Equal(20, p3.Count);
            Assert.Equal(120, total3);

            var hit = InspectPlan.Finder.SearchPaged("pv-011", 1, 50, out var totalHit);
            Assert.Equal(1, totalHit);
            Assert.Equal("PV-011", hit[0].PlanCode);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "远程值集：检验项目与检具分页过滤停用项")]
    public void InspectItemAndGauge_SearchPaged()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            for (var i = 1; i <= 120; i++)
            {
                new InspectItem { InspectItemCode = $"IT-{i:D3}", ItemName = $"项目{i:D3}", Enable = true }.Insert();
                new Gauge { GaugeCode = $"G-{i:D3}", Name = $"卡尺{i:D3}", Enable = true }.Insert();
            }
            new InspectItem { InspectItemCode = "IT-OFF", ItemName = "停用项目", Enable = false }.Insert();
            new Gauge { GaugeCode = "G-OFF", Name = "停用检具", Enable = false }.Insert();

            var items = InspectItem.Finder.SearchPaged(null, 1, 50, out var itemTotal);
            Assert.Equal(120, itemTotal);
            Assert.Equal(50, items.Count);
            Assert.Equal("IT-001", items[0].InspectItemCode);
            Assert.All(items, e => Assert.True(e.Enable));

            var gauges = Gauge.Finder.SearchPaged(null, 3, 50, out var gaugeTotal);
            Assert.Equal(120, gaugeTotal);
            Assert.Equal(20, gauges.Count);
            Assert.Equal("G-101", gauges[0].GaugeCode);

            var byName = Gauge.Finder.SearchPaged("卡尺1", 1, 50, out var nameTotal);
            Assert.True(nameTotal > 0);
            Assert.All(byName, e => Assert.Contains("卡尺1", e.Name));

            Assert.Empty(InspectItem.Finder.SearchPaged("停用项目", 1, 50, out var offTotal));
            Assert.Equal(0, offTotal);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "远程值集：直连响应必须是统一外层包装，否则 LOV 弹窗永远空表")]
    public void LovOptions_ResponseShape()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new InspectPlan { PlanCode = "PV-001", Category = InspectPlan.CategoryVisual, Version = 1 }.Insert();

            var controller = new LovOptionsController
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
            var result = Assert.IsType<OkObjectResult>(controller.InspectPlans(null, 1, 10));

            var envelope = result.Value!;
            var envelopeType = envelope.GetType();
            Assert.Equal(0, (Int32)envelopeType.GetProperty("code")!.GetValue(envelope)!);

            var inner = envelopeType.GetProperty("data")!.GetValue(envelope)!;
            var innerType = inner.GetType();
            var rows = (IEnumerable)innerType.GetProperty("data")!.GetValue(inner)!;
            var total = (Int32)innerType.GetProperty("total")!.GetValue(inner)!;

            Assert.Equal(1, total);
            Assert.Single(rows);
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
