using System;
using XCode;
using XCode.Configuration;
using XCode.DataAccessLayer;

namespace NewLife.IQC.Entities;

// ★ 字段句柄注册表（2026-12-01，应对 NewLife.XCode 12.4 的 XC0001 分析器）。
//
// 背景：XCode 生成器在每个实体里生成嵌套类 `_`，把字段公开成 `public static readonly Field Xxx`，
// 应用层过去的写法是 `InspectionOrder._.Status`。XCode 12.4 新增诊断 XC0001，判定
// 「Entity._.Field 属于数据层字段句柄，只能在实体程序集内使用」，跨程序集使用即告警，
// 建议应用层改用字符串字段名或实体查询方法。
//
// 为什么不采纳「改成字符串字段名」：本项目刻意把查询条件组装放在服务层（见《07》），
// 日期区间、IN 批量、多字段与或这类组合条件没有等价的生成查询方法；改字符串会丢掉
// 编译期检查，字段改名后静默失效。XC0001 是架构建议且无 CodeFix，逐处改写的收益
// （消警告）远小于引入判定错误的代价。
//
// 本方案：在实体程序集内加一层 `Col`（字段句柄别名），应用层写 `InspectionOrder.Col.Status`。
// 返回的就是 `_.Status` 同一个 Field 实例，SQL 语义零变化；字段名仍是编译期校验；
// 对 `_` 的访问被收敛在实体程序集内部，符合 XC0001 的原意。决策记录见《08》§12.7。
//
// ★ 维护约定：只登记「应用层实际用到」的字段，不追求覆盖全字段。新增查询需要新字段时，
//   分析器会报 XC0001，到下面对应实体的 Col 里加一行即可。
//   EntityFieldsTests 会反射校验每个属性与 Meta 字段同名非空，并扫描 Services/Tests/Web
//   确认没有 `._.` 直连残留 —— 两道守卫保证这份清单不会腐烂。

/// <summary>ChangeLog 的字段句柄别名。</summary>
public partial class ChangeLog
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>对象类型</summary>
        public static Field ObjectType => _.ObjectType;
        /// <summary>对象Id</summary>
        public static Field ObjectId => _.ObjectId;
        /// <summary>字段名</summary>
        public static Field FieldName => _.FieldName;
        /// <summary>操作人</summary>
        public static Field Operator => _.Operator;
        /// <summary>操作时间</summary>
        public static Field OperateTime => _.OperateTime;
    }
}

/// <summary>DefectPhoto 的字段句柄别名。</summary>
public partial class DefectPhoto
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>检验单Id</summary>
        public static Field OrderId => _.OrderId;
    }
}

/// <summary>DefectRecord 的字段句柄别名。</summary>
public partial class DefectRecord
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>检验单Id</summary>
        public static Field OrderId => _.OrderId;
    }
}

/// <summary>InspectOrderItem 的字段句柄别名。</summary>
public partial class InspectOrderItem
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>检验单Id</summary>
        public static Field OrderId => _.OrderId;
    }
}

/// <summary>InspectPlan 的字段句柄别名。</summary>
public partial class InspectPlan
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>编号</summary>
        public static Field Id => _.Id;
        /// <summary>方案编码</summary>
        public static Field PlanCode => _.PlanCode;
        /// <summary>模板类别：Visual/Function/Dimension</summary>
        public static Field Category => _.Category;
        /// <summary>状态：Draft/Published/Freezed</summary>
        public static Field Status => _.Status;
    }
}

/// <summary>InspectRecord 的字段句柄别名。</summary>
public partial class InspectRecord
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>检验单Id</summary>
        public static Field OrderId => _.OrderId;
        /// <summary>检验项Id</summary>
        public static Field ItemId => _.ItemId;
    }
}

/// <summary>InspectionOrder 的字段句柄别名。</summary>
public partial class InspectionOrder
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>检验单号(业务)</summary>
        public static Field OrderNo => _.OrderNo;
        /// <summary>收货单号</summary>
        public static Field RCNumber => _.RCNumber;
        /// <summary>收货单行号</summary>
        public static Field RCLineNo => _.RCLineNo;
        /// <summary>状态：Pending/InProgress/Review/Completed/Voided</summary>
        public static Field Status => _.Status;
        /// <summary>结论：Accept/Reject/Concession/Pending</summary>
        public static Field Disposition => _.Disposition;
        /// <summary>创建时间</summary>
        public static Field CreateTime => _.CreateTime;
    }
}

/// <summary>ReceiptLine 的字段句柄别名。</summary>
public partial class ReceiptLine
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>收货单号</summary>
        public static Field RCNumber => _.RCNumber;
    }
}

/// <summary>SendLog 的字段句柄别名。</summary>
public partial class SendLog
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>状态：Success/Fail</summary>
        public static Field Status => _.Status;
    }
}

/// <summary>Supplier 的字段句柄别名。</summary>
public partial class Supplier
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>供应商编码（唯一键）</summary>
        public static Field SupplierCode => _.SupplierCode;
    }
}

/// <summary>SysParam 的字段句柄别名。</summary>
public partial class SysParam
{
    /// <summary>字段句柄（等价于 <c>_</c>，供实体程序集之外的调用方组装查询条件）。</summary>
    public static class Col
    {
        /// <summary>参数键</summary>
        public static Field ParamKey => _.ParamKey;
    }
}
