using System;
using XCode;

namespace NewLife.IQC.Entities;

/// <summary>检验方案的展示用扩展属性（不落库）。</summary>
/// <remarks>
/// <para>方案是模板库，一个版本对外最好认的标识是「编码 + 版本号」，而实体上它们是两个字段、彼此还可能有同编码多版本。</para>
/// <para>本属性供后台列表、下拉数据源与日志文案统一取用，避免各处自行拼接成 "P-A v1" / "P-A(1)" 等不同写法。</para>
/// </remarks>
public partial class InspectPlan
{
    /// <summary>方案展示标题，形如 <c>P-MOTOR v2</c>。</summary>
    /// <remarks>不参与持久化，也不参与查询条件；未填编码时退化为 <c>方案#{Id} v{Version}</c>，便于排错时定位。</remarks>
    public String Title => PlanCode.IsNullOrEmpty() ? $"方案#{Id} v{Version}" : $"{PlanCode} v{Version}";

    /// <summary>已重载。返回方案标题。</summary>
    /// <remarks>
    /// 关联字段（如 <c>ItemMaster.DefaultPlan</c>）在后台列表里的兜底文案取 <c>ToString()</c>，
    /// 不重载会显示成类型全名。与 <see cref="Title"/> 同源，保证列表、下拉与日志里的写法一致。
    /// </remarks>
    public override String ToString() => Title;
}
