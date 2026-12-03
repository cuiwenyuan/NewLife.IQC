using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 量具台账与校准有效期约束（Doc/27，C-6）。
/// </summary>
/// <remarks>
/// 覆盖三层：<see cref="GaugeService"/> 的状态解析/下拉数据源/统计条、
/// <see cref="InspectionOrderSubmitService"/> 的提交端硬拦截与警告、
/// 以及 <c>GaugeCode</c> 快照落库与复检带出。
/// </remarks>
public class GaugeTests
{
    #region 夹具
    /// <summary>登记一把量具。注意 XCode 不产可空值类型：next 不传时保持 MinValue（DB NULL 语义）。</summary>
    private static Gauge NewGauge(String code, String name = "卡尺", DateTime? next = null,
        String status = "InUse", Boolean enable = true, Int32 cycleMonths = 12)
    {
        var gauge = new Gauge
        {
            GaugeCode = code,
            Name = name,
            Type = "卡尺",
            Range = "0-150mm",
            CalibrationCycleMonths = cycleMonths,
            Status = status,
            Enable = enable
        };
        if (next.HasValue) gauge.NextCalibrationDate = next.Value;
        gauge.Insert();

        return gauge;
    }

    /// <summary>构造一个最小可提交 DTO（外观自定义项，可挂量具编号）。</summary>
    private static InspectionOrderSubmitDto BuildDto(String rc, String gaugeCode = null) => new()
    {
        ItemCode = "M001",
        RCNumber = rc,
        RCLineNo = 1,
        SampleMode = SamplingService.ModeUnified,
        Items = new List<OrderItemSubmitDto>
        {
            new OrderItemSubmitDto
            {
                ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                Equipment = gaugeCode == null ? "目视" : "卡尺",
                GaugeCode = gaugeCode,
                Pieces = new List<PieceValueDto>
                {
                    new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Pass }
                }
            }
        }
    };
    #endregion

    #region 状态解析与查询
    [Fact(DisplayName = "量具·校准状态解析：过期/临期/正常/未登记四态口径")]
    public void ResolveCalState_FourStates()
    {
        var today = new DateTime(2026, 12, 3);

        Assert.Equal("expired", GaugeService.ResolveCalState(today.AddDays(-1), today));
        Assert.Equal("expiring", GaugeService.ResolveCalState(today, today));
        Assert.Equal("expiring", GaugeService.ResolveCalState(today.AddDays(GaugeService.ExpiringDays), today));
        Assert.Equal("valid", GaugeService.ResolveCalState(today.AddDays(GaugeService.ExpiringDays + 1), today));
        Assert.Equal("none", GaugeService.ResolveCalState(null, today));
    }

    [Fact(DisplayName = "量具·下拉数据源：只含启用且在用的量具，带校准状态")]
    public void GetOptions_FiltersEnabledInUse()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            NewGauge("G-001", next: DateTime.Today.AddDays(60));                  // valid
            NewGauge("G-002", next: DateTime.Today.AddDays(-5));                  // expired，但在用启用 → 保留（前端标红）
            NewGauge("G-003", status: "Repair");                                  // 维修中 → 不出现
            NewGauge("G-004", enable: false);                                     // 停用 → 不出现

            var options = new GaugeService().GetOptions();

            var codes = options.Select(o => o.GaugeCode).ToList();
            Assert.Equal(new[] { "G-001", "G-002" }, codes);
            Assert.Equal("valid", options[0].CalState);
            Assert.Equal("expired", options[1].CalState);
            Assert.Equal("卡尺", options[0].Name);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "量具·统计条：在用/临期/过期计数，维修与停用不计")]
    public void GetStats_CountsInUseExpiringExpired()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            NewGauge("G-V", next: DateTime.Today.AddDays(90));                    // 在用·正常
            NewGauge("G-E", next: DateTime.Today.AddDays(10));                    // 在用·临期
            NewGauge("G-X", next: DateTime.Today.AddDays(-7));                    // 在用·过期
            NewGauge("G-N");                                                      // 在用·未登记到期日
            NewGauge("G-R", next: DateTime.Today.AddDays(-1), status: "Repair");  // 维修中·过期 → 不计
            NewGauge("G-D", next: DateTime.Today.AddDays(-1), enable: false);     // 停用 → 不计

            var stats = new GaugeService().GetStats();

            Assert.Equal(4, stats.InUse);
            Assert.Equal(1, stats.Expiring30);
            Assert.Equal(1, stats.Expired);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region 提交端硬拦截与警告
    [Fact(DisplayName = "量具·提交：校准已过期的量具返回 Invalid，不落库")]
    public void Submit_ExpiredGauge_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            NewGauge("G-EXP", next: DateTime.Today.AddDays(-1));

            var result = new InspectionOrderSubmitService().Submit(BuildDto("RC-GAUGE-1", "G-EXP"));

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains("校准已过期", result.Message);
            Assert.Contains("G-EXP", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "量具·提交：编号不在台账返回 Invalid 并指引")]
    public void Submit_UnknownGaugeCode_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var result = new InspectionOrderSubmitService().Submit(BuildDto("RC-GAUGE-2", "G-404"));

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains("不在量具台账", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "量具·提交：维修中/停用的量具返回 Invalid")]
    public void Submit_NotInUseGauge_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            NewGauge("G-REP", status: "Repair");

            var result = new InspectionOrderSubmitService().Submit(BuildDto("RC-GAUGE-3", "G-REP"));

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains("非在用", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "量具·提交：未登记校准到期日放行，结果带一条警告")]
    public void Submit_MissingCalibrationDate_SucceedsWithWarning()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            NewGauge("G-NONE");

            var result = new InspectionOrderSubmitService().Submit(BuildDto("RC-GAUGE-4", "G-NONE"));

            Assert.True(result.IsSuccess, result.Message);
            var warning = Assert.Single(result.Value.Warnings);
            Assert.Contains("未登记校准到期日", warning);
            Assert.Contains("G-NONE", warning);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "量具·提交：手输检具（不带量具编号）行为不变，无警告")]
    public void Submit_NoGaugeCode_UnchangedNoWarning()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var result = new InspectionOrderSubmitService().Submit(BuildDto("RC-GAUGE-5"));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Empty(result.Value.Warnings);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region 快照与复检
    [Fact(DisplayName = "量具·提交：GaugeCode 随单据快照落库，校准有效期内的量具正常提交")]
    public void Submit_ValidGauge_SnapshotsGaugeCode()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            NewGauge("G-OK", next: DateTime.Today.AddDays(200));

            var result = new InspectionOrderSubmitService().Submit(BuildDto("RC-GAUGE-6", "G-OK"));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Empty(result.Value.Warnings);

            var item = Assert.Single(InspectOrderItem.FindAllByOrderId(result.Value.OrderId));
            Assert.Equal("G-OK", item.GaugeCode);
            Assert.Equal("卡尺", item.Equipment);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "量具·复检：复检单逐项带出原单所选量具编号")]
    public void Recheck_CopiesGaugeCode()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            NewGauge("G-RK", next: DateTime.Today.AddDays(200));

            var submit = new InspectionOrderSubmitService().Submit(BuildDto("RC-GAUGE-7", "G-RK"));
            Assert.True(submit.IsSuccess, submit.Message);

            var reviewed = new DispositionService().Review(submit.Value.OrderId,
                new DispositionReviewDto { Disposition = "Accept", Approver = "张三" });
            Assert.True(reviewed.IsSuccess, reviewed.Message);

            var recheck = new RecheckService().Recheck(submit.Value.OrderId);
            Assert.True(recheck.IsSuccess, recheck.Message);

            var items = InspectOrderItem.FindAllByOrderId(recheck.Value.OrderId);
            var item = Assert.Single(items);
            Assert.Equal("G-RK", item.GaugeCode);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion
}
