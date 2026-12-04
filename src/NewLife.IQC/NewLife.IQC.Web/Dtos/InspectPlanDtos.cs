using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 物料默认检验方案（已发布）及其适用项，对应 Doc/04 端点 <c>GET /api/inspect-plan?itemCode=</c>。
/// 供前端“检验项动态配置”阶段预载默认勾选项。
/// </summary>
/// <remarks>缺规格测量项不阻塞（Doc/18 P2）：清单在 <see cref="MissingSpecs"/>，前端就地补录。</remarks>
public class InspectPlanDto
{
    /// <summary>物料编码。</summary>
    public String ItemCode { get; set; }

    /// <summary>方案编码。</summary>
    public String PlanCode { get; set; }

    /// <summary>方案版本号（冻结快照引用）。</summary>
    public Int32 Version { get; set; }

    /// <summary>适用检验项（已排除物料级 N/A；缺规格的测量项不在此列，见 MissingSpecs）。</summary>
    public List<InspectPlanLineDto> Items { get; set; } = new List<InspectPlanLineDto>();

    /// <summary>缺规格的测量项清单（空 = 全部就绪；非空时前端尺寸区显示「规格待补」并就地补录）。</summary>
    public List<MissingSpecDto> MissingSpecs { get; set; } = new List<MissingSpecDto>();

    /// <summary>料号当前规格族 Id（0=未归属；就地补录面板的「归入规格族」预选值）。</summary>
    public Int32 SpecFamilyId { get; set; }
}

/// <summary>缺规格的单个测量项（就地补录面板的待补行）。</summary>
public class MissingSpecDto
{
    /// <summary>检验项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称（取字典，缺字典回落编码）。</summary>
    public String ItemName { get; set; }

    /// <summary>字典默认检具（可空，补录面板预填）。</summary>
    public String Equipment { get; set; }
}

/// <summary>
/// 检验方案明细（对外暴露，去掉实体依赖）。
/// </summary>
public class InspectPlanLineDto
{
    /// <summary>项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>检验类别：Visual / Dimension / Function。</summary>
    public String Category { get; set; }

    /// <summary>检具。</summary>
    public String Equipment { get; set; }

    /// <summary>标准值。</summary>
    public Decimal? StdValue { get; set; }

    /// <summary>上限（换算后）。</summary>
    public Decimal? UpperLimit { get; set; }

    /// <summary>下限（换算后）。</summary>
    public Decimal? LowerLimit { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>小数位数（判定前四舍五入）。</summary>
    public Int32 DecimalPlaces { get; set; }

    /// <summary>上限含边界。</summary>
    public Boolean IncludeUpper { get; set; }

    /// <summary>下限含边界。</summary>
    public Boolean IncludeLower { get; set; }

    /// <summary>允收不良数（Ac）。</summary>
    public Int32 Ac { get; set; }

    /// <summary>是否关键项。</summary>
    public Boolean IsKeyItem { get; set; }

    /// <summary>禁止让步接收。</summary>
    public Boolean ForbidConcession { get; set; }

    /// <summary>默认抽检数。</summary>
    public Int32 DefaultSampleCount { get; set; }

    /// <summary>参考值（性能测试用）。</summary>
    public String ReferenceValue { get; set; }

    /// <summary>关键项依据（图纸号 / 规范条款 / 客诉单，方案里维护）。</summary>
    public String Basis { get; set; }
}
