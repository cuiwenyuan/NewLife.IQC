using System;

namespace NewLife.IQC.Entities;

// ★ 业务实体初始默认值：新实体统一 Enable = true、Enabled = 1（2026-11-24）。
//
// 为什么需要：Model.xml 的 DefaultValue="1" 与数据库 DEFAULT 约束只作用于 DDL/裸 SQL；
// XCode 生成代码的属性初始值是 CLR 默认 0，而魔方「新增」表单的实体来自
// EntityFactory.Create(true)（实测不填 DefaultValue），结果是后台新增表单
// 「是否启用（独立于Enable）」初始显示 0 —— 提交后该 0 会被实体绑定器写成显式赋值，
// EnableStamp 的「未赋值才兜底」规则尊重它，落库就是 0。
//
// 在无参构造里补默认值后：新增表单初始显示 1、提交落库 1；程序化路径行为不变
// （构造即赋值，EnableStamp 仍作为保险兜底）；调用方显式赋 0（停用操作）依旧被尊重。
//
// ★ 维护约定：新增实体必须在此补一个 partial 构造（与 Audit/ 钩子、Tests/TestDb.cs、
//   表数量断言同属「新增实体同步清单」）。XCode 生成器不生成构造函数，本文件不会被
//   重新生成覆盖；一个类只能有一个无参构造，若生成器将来开始生成 ctor，需把默认值合并过去。
//   配套显示侧规则（兼容字段表单处理）见 Doc/09 §11：Deleted/Enabled 新增/编辑表单一律移除、
//   Enable 新增移除编辑保留、业务状态字段（如 Gauge.Status）新增移除编辑保留。
//
// 规范见 Doc/03 §1.2、Doc/09 §2。
//
// ★ 注释形状（2026-12-01，复审 S2）：实体工程已打开 GenerateDocumentationFile，CS1591 生效。
//   类上的 <summary> 不会覆盖构造函数，构造必须单独带 <summary>，否则报 CS1591。
//   因此每个类都写成「类摘要 + 构造摘要 + 构造体」三段，不要为了紧凑挤回单行。

/// <summary>初始化供应商实体默认启停值。</summary>
public partial class Supplier
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public Supplier() { Enable = true; Enabled = 1; }
}
/// <summary>初始化供应商联系人实体默认启停值。</summary>
public partial class SupplierContact
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public SupplierContact() { Enable = true; Enabled = 1; }
}
/// <summary>初始化产品族实体默认启停值。</summary>
public partial class ProductFamily
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public ProductFamily() { Enable = true; Enabled = 1; }
}
/// <summary>初始化规格族实体默认启停值。</summary>
public partial class SpecFamily
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public SpecFamily() { Enable = true; Enabled = 1; }
}
/// <summary>初始化物料组映射实体默认启停值。</summary>
public partial class ItemGroupMap
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public ItemGroupMap() { Enable = true; Enabled = 1; }
}
/// <summary>初始化量具台账实体默认启停与状态值（Doc/19）。</summary>
public partial class Gauge
{
    /// <summary>初始化默认值（Enable=true、Enabled=1、Status=InUse）。</summary>
    public Gauge() { Enable = true; Enabled = 1; Status = "InUse"; }
}
/// <summary>初始化物料主数据实体默认启停值。</summary>
public partial class ItemMaster
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public ItemMaster() { Enable = true; Enabled = 1; }
}
/// <summary>初始化检验项目字典实体默认启停值。</summary>
public partial class InspectItem
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public InspectItem() { Enable = true; Enabled = 1; }
}
/// <summary>初始化检验方案实体默认启停值。</summary>
public partial class InspectPlan
{
    /// <summary>初始化默认启停值与类别（Enable=true、Enabled=1、Category="Visual"，兼容历史无 Category 数据）。</summary>
    public InspectPlan() { Enable = true; Enabled = 1; Category = "Visual"; }
}
/// <summary>初始化检验方案明细实体默认启停值。</summary>
public partial class InspectPlanLine
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public InspectPlanLine() { Enable = true; Enabled = 1; }
}
/// <summary>初始化料号尺寸规格实体默认启停值。</summary>
public partial class ItemDimensionSpec
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public ItemDimensionSpec() { Enable = true; Enabled = 1; }
}
/// <summary>初始化收货单实体默认启停值。</summary>
public partial class Receipt
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public Receipt() { Enable = true; Enabled = 1; }
}
/// <summary>初始化收货单行实体默认启停值。</summary>
public partial class ReceiptLine
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public ReceiptLine() { Enable = true; Enabled = 1; }
}
/// <summary>初始化检验单实体默认启停值。</summary>
public partial class InspectionOrder
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public InspectionOrder() { Enable = true; Enabled = 1; }
}
/// <summary>初始化检验单明细实体默认启停值。</summary>
public partial class InspectOrderItem
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public InspectOrderItem() { Enable = true; Enabled = 1; }
}
/// <summary>初始化检验记录实体默认启停值。</summary>
public partial class InspectRecord
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public InspectRecord() { Enable = true; Enabled = 1; }
}
/// <summary>初始化缺陷字典实体默认启停值。</summary>
public partial class Defect
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public Defect() { Enable = true; Enabled = 1; }
}
/// <summary>初始化缺陷记录实体默认启停值。</summary>
public partial class DefectRecord
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public DefectRecord() { Enable = true; Enabled = 1; }
}
/// <summary>初始化缺陷照片实体默认启停值。</summary>
public partial class DefectPhoto
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public DefectPhoto() { Enable = true; Enabled = 1; }
}
/// <summary>初始化检验报告实体默认启停值。</summary>
public partial class InspectReport
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public InspectReport() { Enable = true; Enabled = 1; }
}
/// <summary>初始化发送日志实体默认启停值。</summary>
public partial class SendLog
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public SendLog() { Enable = true; Enabled = 1; }
}
/// <summary>初始化系统参数实体默认启停值。</summary>
public partial class SysParam
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public SysParam() { Enable = true; Enabled = 1; }
}
/// <summary>初始化变更日志实体默认启停值。</summary>
public partial class ChangeLog
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public ChangeLog() { Enable = true; Enabled = 1; }
}
/// <summary>初始化接口日志实体默认启停值。</summary>
public partial class ApiLog
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public ApiLog() { Enable = true; Enabled = 1; }
}
/// <summary>初始化处置记录实体默认启停值。</summary>
public partial class DisposalRecord
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public DisposalRecord() { Enable = true; Enabled = 1; }
}
/// <summary>初始化整改记录实体默认启停值。</summary>
public partial class Rectification
{
    /// <summary>初始化默认启停值（Enable=true、Enabled=1）。</summary>
    public Rectification() { Enable = true; Enabled = 1; }
}
