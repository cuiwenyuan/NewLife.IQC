using System;
using System.Collections.Generic;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// InspectionJudger 判定引擎单测（纯逻辑，无 IO）。
/// 覆盖 FR-04 三级判定：边界含/不含、单边、未录默认、N/A、Ac 允收、关键项一票否决。
/// </summary>
/// <remarks>
/// 约定（与数据模型 InspectRecord.PassFail 对齐）：
/// 数值/性能型记录的 <c>PassFail == None</c> 表示“未录入”，判定走未录默认策略；
/// 一旦录入实测值，保存流程须将 PassFail 置为 <c>Pass</c>（仅作“已录入”标记，实际合格性由数值比较决定）。
/// 故本测试为“已录入数值”构造记录时统一使用 <see cref="InspectionJudger.Pass"/> 作为 PassFail，
/// 仅“未录默认”用例保留 <see cref="InspectionJudger.None"/>。
/// </remarks>
public class JudgerTests
{
    #region 辅助：构造标准快照与逐件记录
    private static InspectOrderItem MakeSpec(Decimal lower, Decimal upper, Int32 decimalPlaces, Boolean includeLower, Boolean includeUpper, Int32 ac)
        => new InspectOrderItem
        {
            LowerLimit = lower,
            UpperLimit = upper,
            DecimalPlaces = decimalPlaces,
            IncludeLower = includeLower,
            IncludeUpper = includeUpper,
            Ac = ac
        };

    /// <summary>
    /// 构造逐件记录。valueType 为“数值/性能”且已录入时，passFail 应使用 Pass（已录入标记）；
    /// 未录入用例传 InspectionJudger.None。目视型直接传 Pass/Fail/NA。
    /// </summary>
    private static InspectRecord MakeRecord(String valueType, Decimal? measure, String passFail, Boolean isNa = false)
        => new InspectRecord
        {
            ValueType = valueType,
            MeasureValue = measure ?? 0m,
            PassFail = passFail,
            IsNa = isNa
        };

    /// <summary>已录入数值型记录的便捷构造（PassFail=Pass，仅作已录入标记）。</summary>
    private static InspectRecord MakeNumeric(Decimal value)
        => MakeRecord(InspectionJudger.ValueTypeNumeric, value, InspectionJudger.Pass);
    #endregion

    #region L1 单件判定
    [Fact(DisplayName = "L1 数值·含上界：边界值合格、越界不合格")]
    public void L1_Numeric_InclusiveBoundary()
    {
        var spec = MakeSpec(49.90m, 50.10m, 2, true, true, 0);
        // 含边界：50.10 合格，50.11 不合格
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeNumeric(50.10m), spec));
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeNumeric(50.11m), spec));
        // 含边界：49.90 合格，49.89 不合格
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeNumeric(49.90m), spec));
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeNumeric(49.89m), spec));
    }

    [Fact(DisplayName = "L1 数值·不含上界：x<USL 才合格")]
    public void L1_Numeric_ExclusiveBoundary()
    {
        var spec = MakeSpec(0m, 100m, 2, true, false, 0); // 不含上界
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeNumeric(100m), spec));
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeNumeric(99.99m), spec));
    }

    [Fact(DisplayName = "L1 数值·单边（仅上限，下限未配置=0 跳过）")]
    public void L1_Numeric_SingleSide()
    {
        var spec = MakeSpec(0m, 100m, 2, false, true, 0); // 仅上限 100（含）
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeNumeric(100m), spec));
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeNumeric(100.01m), spec));
        // 任意下限值都应合格（下限未配置）
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeNumeric(-50m), spec));
    }

    [Fact(DisplayName = "L1 数值·四舍五入后再比较（小数位精度）")]
    public void L1_Numeric_RoundBeforeCompare()
    {
        var spec = MakeSpec(0m, 10m, 0, true, true, 0); // 0 位小数
        // 10.4 四舍五入为 10 → 合格；10.5 四舍五入为 11 → 不合格（避免浮点误判）
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeNumeric(10.4m), spec));
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeNumeric(10.5m), spec));
    }

    [Fact(DisplayName = "L1 未录默认判定：None 按策略映射 Pass/Fail/Pending")]
    public void L1_NoValue_Defaults()
    {
        var spec = MakeSpec(0m, 0m, 2, true, true, 0);
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeNumeric, null, InspectionJudger.None), spec, InspectionJudger.NoValueJudgment.Pass));
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeNumeric, null, InspectionJudger.None), spec, InspectionJudger.NoValueJudgment.Fail));
        Assert.Equal(InspectionJudger.Pending, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeNumeric, null, InspectionJudger.None), spec, InspectionJudger.NoValueJudgment.Pending));
    }

    [Fact(DisplayName = "L1 目视型：直接采用录入判定")]
    public void L1_Visual_TrustEntry()
    {
        var spec = MakeSpec(0m, 0m, 2, true, true, 0);
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeVisual, null, InspectionJudger.Fail), spec));
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeVisual, null, InspectionJudger.Pass), spec));
    }

    [Fact(DisplayName = "L1 性能型：直接采用录入判定（与目视同权，不按数值比较）— P0-1 修复")]
    public void L1_Function_TrustEntry()
    {
        var spec = MakeSpec(0m, 0m, 2, true, true, 0);
        // 性能型标记不合格 → 必须判 Fail（修复前误入数值分支，MeasureValue=0 会被 InTolerance 判合格）
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeFunction, null, InspectionJudger.Fail), spec));
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeFunction, null, InspectionJudger.Pass), spec));
    }

    [Fact(DisplayName = "L1 逐件级 N/A：无论数值或目视均返回 NA")]
    public void L1_PieceNa_Wins()
    {
        var spec = MakeSpec(0m, 0m, 2, true, true, 0);
        Assert.Equal(InspectionJudger.NA, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeNumeric, 999m, InspectionJudger.None, isNa: true), spec));
        Assert.Equal(InspectionJudger.NA, InspectionJudger.JudgePiece(MakeRecord(InspectionJudger.ValueTypeVisual, null, InspectionJudger.Pass, isNa: true), spec));
    }
    #endregion

    #region L2 单项判定
    [Fact(DisplayName = "L2 单项：NG 件数≤Ac 合格，否则不合格")]
    public void L2_Item_AcRule()
    {
        var spec = MakeSpec(0m, 100m, 2, true, true, 0);
        var allPass = new List<InspectRecord>
        {
            MakeNumeric(50m),
            MakeNumeric(60m),
            MakeNumeric(70m)
        };
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgeItem(allPass, spec));

        var oneFail = new List<InspectRecord>(allPass) { MakeNumeric(101m) };
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgeItem(oneFail, spec)); // Ac=0

        var ac1 = MakeSpec(0m, 100m, 2, true, true, 1);
        Assert.Equal(InspectionJudger.Pass, InspectionJudger.JudgeItem(oneFail, ac1)); // 1 个 NG，Ac=1
    }

    [Fact(DisplayName = "L2 单项：N/A 件不计入分母")]
    public void L2_Item_NaExcluded()
    {
        var spec = MakeSpec(0m, 100m, 2, true, true, 0);
        // 1 件不合格 + 1 件 N/A，Applicable=1，NG=1 > Ac=0 → 仍不合格（N/A 不稀释）
        var records = new List<InspectRecord>
        {
            MakeNumeric(101m),
            MakeRecord(InspectionJudger.ValueTypeNumeric, 50m, InspectionJudger.None, isNa: true)
        };
        Assert.Equal(InspectionJudger.Fail, InspectionJudger.JudgeItem(records, spec));

        // 全部 N/A → 无判定分母 → NA
        var allNa = new List<InspectRecord> { MakeRecord(InspectionJudger.ValueTypeNumeric, 50m, InspectionJudger.None, isNa: true) };
        Assert.Equal(InspectionJudger.NA, InspectionJudger.JudgeItem(allNa, spec));
    }
    #endregion

    #region L3 整批判定
    [Fact(DisplayName = "L3 整批：有关键项不合格则一票否决")]
    public void L3_Batch_KeyItemVeto()
    {
        var normalFail = new InspectionJudger.ItemL2Result { ItemResult = InspectionJudger.Fail, IsKeyItem = false, ForbidConcession = false };
        var keyFail = new InspectionJudger.ItemL2Result { ItemResult = InspectionJudger.Fail, IsKeyItem = true, ForbidConcession = true };

        var j1 = InspectionJudger.JudgeBatch(new[] { normalFail });
        Assert.Equal("Reject", j1.Disposition);
        Assert.False(j1.HasKeyItemFail);
        Assert.False(j1.ForbidConcession);

        var j2 = InspectionJudger.JudgeBatch(new[] { keyFail });
        Assert.Equal("Reject", j2.Disposition);
        Assert.True(j2.HasKeyItemFail);
        Assert.True(j2.ForbidConcession); // 禁止让步项不合格 → 不可特采

        var ok = InspectionJudger.JudgeBatch(new[]
        {
            new InspectionJudger.ItemL2Result { ItemResult = InspectionJudger.Pass, IsKeyItem = false, ForbidConcession = false }
        });
        Assert.Equal("Accept", ok.Disposition);
    }
    #endregion
}
