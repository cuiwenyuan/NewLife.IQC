using System;
using XCode;
using XCode.Configuration;
using XCode.DataAccessLayer;

namespace NewLife.IQC.Entities;

// ★ 字段句柄别名（2026-12-01，应对 NewLife.XCode 12.4 的 XC0001 分析器）。
//
// 背景：XCode 生成器在每个实体里生成嵌套类 `_`，把字段公开成 `public static readonly Field Xxx`。
// XCode 12.4 新增诊断 XC0001：`Entity._.Field` 属于数据层字段句柄，只能在实体程序集内使用；
// 应用层请改用实体查询方法（Search/FindAllByXxx），字段名或排序用字符串。
//
// 分工（两层，别混用）：
//   - Queries/EntityQueries.cs 的 Finder —— 给 Services / Web 用：拼条件的逻辑收在实体程序集内；
//   - 本文件的 Col                        —— 只给单元测试用：测试要「随便挑个字段查一下」断言落库结果，
//                                            这类需求没有实体方法可表达，改字符串又会丢掉编译期检查。
//
// 为什么不能改用生成方法：生成器只对索引字段产出 FindAllByXxx，且它们会先命中实体缓存
// （Meta.Session.Count < MaxCacheCount 时读 Meta.Cache）；日期区间、IN 批量、多字段与或
// 这类组合条件更没有等价方法。字符串字段名在字段改名后会静默失效，风险高于收益。
//
// 也不建议把 Finder 改叫 Query：会遮蔽基类的 IQueryable Query 属性（CS0108），
// 把人引向那条会静默丢条件的 LINQ 通道（详见 Queries/EntityQueries.cs 顶部说明）。
//
// ★ 维护约定：只登记「测试实际用到」的字段，不追求覆盖全字段。测试需要新字段时，
//   到下面对应实体的 Col 里加一行，并把 EntityFieldsTests.ExpectedFieldCount 同步 +1。
//   EntityFieldsTests 会反射校验每个别名与 Meta 字段同名非空，并扫描 Services/Web 确认
//   没有 `._.` 与 `.Col.` 残留 —— 三道守卫保证这份清单不会腐烂。

/// <summary>ChangeLog 的字段句柄别名（测试专用）。</summary>
public partial class ChangeLog
{
    /// <summary>字段句柄（等价于 <c>_</c>，仅供单元测试断言使用）。</summary>
    public static class Col
    {
        /// <summary>对象类型</summary>
        public static Field ObjectType => _.ObjectType;
        /// <summary>对象Id</summary>
        public static Field ObjectId => _.ObjectId;
        /// <summary>字段名</summary>
        public static Field FieldName => _.FieldName;
    }
}

/// <summary>DefectRecord 的字段句柄别名（测试专用）。</summary>
public partial class DefectRecord
{
    /// <summary>字段句柄（等价于 <c>_</c>，仅供单元测试断言使用）。</summary>
    public static class Col
    {
        /// <summary>检验单Id</summary>
        public static Field OrderId => _.OrderId;
    }
}

/// <summary>InspectOrderItem 的字段句柄别名（测试专用）。</summary>
public partial class InspectOrderItem
{
    /// <summary>字段句柄（等价于 <c>_</c>，仅供单元测试断言使用）。</summary>
    public static class Col
    {
        /// <summary>检验单Id</summary>
        public static Field OrderId => _.OrderId;
    }
}

/// <summary>InspectRecord 的字段句柄别名（测试专用）。</summary>
public partial class InspectRecord
{
    /// <summary>字段句柄（等价于 <c>_</c>，仅供单元测试断言使用）。</summary>
    public static class Col
    {
        /// <summary>检验单Id</summary>
        public static Field OrderId => _.OrderId;
        /// <summary>检验项Id</summary>
        public static Field ItemId => _.ItemId;
    }
}

/// <summary>InspectionOrder 的字段句柄别名（测试专用）。</summary>
public partial class InspectionOrder
{
    /// <summary>字段句柄（等价于 <c>_</c>，仅供单元测试断言使用）。</summary>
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
    }
}

/// <summary>ReceiptLine 的字段句柄别名（测试专用）。</summary>
public partial class ReceiptLine
{
    /// <summary>字段句柄（等价于 <c>_</c>，仅供单元测试断言使用）。</summary>
    public static class Col
    {
        /// <summary>收货单号</summary>
        public static Field RCNumber => _.RCNumber;
    }
}

/// <summary>Supplier 的字段句柄别名（测试专用）。</summary>
public partial class Supplier
{
    /// <summary>字段句柄（等价于 <c>_</c>，仅供单元测试断言使用）。</summary>
    public static class Col
    {
        /// <summary>供应商编码（唯一键）</summary>
        public static Field SupplierCode => _.SupplierCode;
    }
}
