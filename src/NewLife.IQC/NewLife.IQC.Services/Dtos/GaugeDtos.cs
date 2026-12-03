using System;
using System.Collections.Generic;

namespace NewLife.IQC.Services.Dtos;

/// <summary>量具下拉选项（Doc/27，检验录入页检具列数据源）。</summary>
public class GaugeOptionDto
{
    /// <summary>量具编号（企业资产编号，台账唯一键；提交时随 <c>GaugeCode</c> 回传做校准校验）。</summary>
    public String GaugeCode { get; set; }

    /// <summary>量具名称（下拉显示「名称 (编号)」）。</summary>
    public String Name { get; set; }

    /// <summary>量程（如 0-150mm；可空）。</summary>
    public String Range { get; set; }

    /// <summary>下次校准到期日（空 = 未登记校准，对应 <c>calState=none</c>）。</summary>
    public DateTime? NextCalibrationDate { get; set; }

    /// <summary>校准状态：valid 正常 / expiring 30 天内到期（标黄）/ expired 已过期（标红）/ none 未登记。</summary>
    public String CalState { get; set; }
}

/// <summary>量具台账统计（Doc/27 决议③）。</summary>
public class GaugeStatsDto
{
    /// <summary>启用且在用（Status=InUse）的量具数。</summary>
    public Int32 InUse { get; set; }

    /// <summary>30 天内到期的在用量具数（含今天；未登记到期日的不计）。</summary>
    public Int32 Expiring30 { get; set; }

    /// <summary>校准已过期的在用量具数（提交硬拦截口径）。</summary>
    public Int32 Expired { get; set; }
}
