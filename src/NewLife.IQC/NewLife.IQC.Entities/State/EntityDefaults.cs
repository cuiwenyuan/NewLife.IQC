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
//
// 规范见 Doc/03 §1.2、Doc/14 §2。

public partial class Supplier { public Supplier() { Enable = true; Enabled = 1; } }
public partial class SupplierContact { public SupplierContact() { Enable = true; Enabled = 1; } }
public partial class ProductFamily { public ProductFamily() { Enable = true; Enabled = 1; } }
public partial class SpecFamily { public SpecFamily() { Enable = true; Enabled = 1; } }
public partial class ItemMaster { public ItemMaster() { Enable = true; Enabled = 1; } }
public partial class InspectItemDict { public InspectItemDict() { Enable = true; Enabled = 1; } }
// 分类模板：新建方案默认外观类（历史单/旧种子未带 Category 时按外观兼容）
public partial class InspectPlan { public InspectPlan() { Enable = true; Enabled = 1; Category = "Visual"; } }
public partial class InspectPlanItem { public InspectPlanItem() { Enable = true; Enabled = 1; } }
public partial class ItemDimensionSpec { public ItemDimensionSpec() { Enable = true; Enabled = 1; } }
public partial class Receipt { public Receipt() { Enable = true; Enabled = 1; } }
public partial class ReceiptLine { public ReceiptLine() { Enable = true; Enabled = 1; } }
public partial class InspectionOrder { public InspectionOrder() { Enable = true; Enabled = 1; } }
public partial class InspectOrderItem { public InspectOrderItem() { Enable = true; Enabled = 1; } }
public partial class InspectRecord { public InspectRecord() { Enable = true; Enabled = 1; } }
public partial class DefectDict { public DefectDict() { Enable = true; Enabled = 1; } }
public partial class DefectRecord { public DefectRecord() { Enable = true; Enabled = 1; } }
public partial class DefectPhoto { public DefectPhoto() { Enable = true; Enabled = 1; } }
public partial class InspectReport { public InspectReport() { Enable = true; Enabled = 1; } }
public partial class SendLog { public SendLog() { Enable = true; Enabled = 1; } }
public partial class SysParam { public SysParam() { Enable = true; Enabled = 1; } }
public partial class ChangeLog { public ChangeLog() { Enable = true; Enabled = 1; } }
public partial class ApiLog { public ApiLog() { Enable = true; Enabled = 1; } }
public partial class DisposalRecord { public DisposalRecord() { Enable = true; Enabled = 1; } }
public partial class Rectification { public Rectification() { Enable = true; Enabled = 1; } }
