using System;

namespace NewLife.IQC.Services;

/// <summary>
/// 实测值来源词表（落 <c>InspectRecord.ValueSource</c>）。
/// </summary>
/// <remarks>
/// <para>
/// 解决一个具体问题：录入页开启「默认填标准值」后，库里会出现大量「实测值 == 标准值」的记录，
/// 而这类记录既可能是现场真测出来恰好等于标准值，也可能是根本没测、直接放行。
/// 两者在质量意义上完全不同，事后追查必须能分开，所以逐件落一个来源标记。
/// </para>
/// <para>
/// 未录（<c>PassFail=None</c>）与历史数据不标来源，保持 <c>null</c>——编造来源比留空更危险。
/// </para>
/// </remarks>
public static class MeasureValueSource
{
    /// <summary>默认填：录入页按该项标准值预填，检验员未改动。</summary>
    public const String Default = "Default";

    /// <summary>人工录入：检验员在单元格里输入/改过（含改成与标准值相同）。</summary>
    public const String Manual = "Manual";
}
