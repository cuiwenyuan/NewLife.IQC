#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using NewLife;
using XCode;
using XCode.DataAccessLayer;

namespace NewLife.IQC.Entities;

// ★ 数据层查询方法（2026-12-01，配合 NewLife.XCode 12.4 的 XC0001 规则）。
//
// 背景：XCode 12.4 新增分析器 XC0001「禁止在实体程序集之外使用实体字段句柄」，
// 规则原话是「应用层请调用实体查询方法（Search/FindAllByXxx），字段名或排序请使用字符串」。
// 也就是说，拼 WhereExpression 这件事按设计只该发生在实体程序集内。
//
// 本文件就是把原先散落在 Services 层的组合条件收进实体程序集，用嵌套的 Finder 类统一暴露：
//   - Col    —— 字段句柄（给单元测试断言用，见 Fields/EntityFields.cs）
//   - Finder —— 查询方法（给 Services / Web 用，应用层不再碰 Field）
//
// 为什么不直接用基类自带的 Entity<T>.Query（IQueryable，强类型 lambda）？
//   1) 它的翻译器 LinqExpressionVisitor 只认 =、<>、>、>=、<、<=、AndAlso、OrElse、Not
//      以及字段上的 Contains/StartsWith/EndsWith；日期运算、In 等会翻不出来；
//   2) 更关键的是**翻不出来时它静默丢条件**：TranslateBinary 在 GetFieldItem 为空时返回 null，
//      TranslateLogical 遇到单边 null 就直接返回另一侧。统计口径的「排除作废」「区间右开」
//      一旦被丢掉，结果只会多算、不会报错，属于最难发现的一类缺陷；
//   3) 因此这里用 Field 运算符显式拼 WhereExpression，形态与原 Services 代码逐字一致，
//      编译期可查、语义可控。
//
// 维护约定：
//   1) 本文件属手写区（生成器只覆盖根目录的 {Entity}.cs / {Entity}.Biz.cs），可放心手改；
//   2) Finder 里的方法**一律直接查库、不读实体缓存**。生成器产出的 FindAllByXxx/FindByXxx
//      在 Meta.Session.Count < MaxCacheCount 时会改读 Meta.Cache，而 SysParam（同步水位）等
//      数据由 SyncAgent 另进程写入，读缓存会拿到旧值。需要缓存语义时请显式调用生成方法；
//   3) 类名不能叫 Query —— 会遮蔽基类的 IQueryable Query 属性（CS0108），把人引向有缺陷的 LINQ 通道；
//   4) 新增方法请在 EntityFieldsTests 里补守卫，避免 Finder 与生成方法命名打架。

/// <summary>检验单的数据层查询（应用层拼条件的唯一入口）。</summary>
/// <example>
/// 应用层只认 <c>Finder</c>，不直调生成方法：
/// <code>
/// var list = InspectionOrder.Finder.FindAllInRange(start, end);   // 恒查库，不读实体缓存
/// var count = InspectionOrder.Finder.CountByStatus("Draft");
/// </code>
/// </example>
public partial class InspectionOrder
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>取创建时间落在区间内的检验单，排除作废单。</summary>
        /// <remarks>区间为左闭右开：<paramref name="start"/>（含）到 <paramref name="end"/> 次日零点（不含），
        /// 与统计页按天归一的既有口径一致。</remarks>
        /// <param name="start">起始日期（含）。</param>
        /// <param name="end">截止日期（含当天，内部换算为次日零点）。</param>
        /// <returns>区间内的非作废检验单。</returns>
        public static IList<InspectionOrder> FindAllInRange(DateTime start, DateTime end)
            => FindAll(_.CreateTime >= start
                & _.CreateTime < end.AddDays(1)
                & _.Status != "Voided");

        /// <summary>统计某时间点之后判为拒收的批次数（排除作废）。</summary>
        /// <param name="since">起始时间（含）。</param>
        /// <returns>拒收批次数。</returns>
        public static Int32 CountRejectedSince(DateTime since)
            => (Int32)FindCount(_.Disposition == "Reject"
                & _.CreateTime >= since
                & _.Status != "Voided");

        /// <summary>取所有已完成的检验单（工作台「待发送报告」口径）。</summary>
        /// <returns>已完成的检验单。</returns>
        public static IList<InspectionOrder> FindAllCompleted()
            => FindAll(_.Status == "Completed");

        /// <summary>只取已完成检验单的单号列（工作台差集用，避免把整批实体拉进内存）。</summary>
        /// <returns>已完成单号列表。</returns>
        public static IList<String> FindCompletedOrderNos()
            => FindAll(_.Status == "Completed", null, "Id,OrderNo", 0, 0)?
                .Select(e => e.OrderNo).Where(e => !e.IsNullOrEmpty()).ToList() ?? [];

        /// <summary>按状态计数。</summary>
        /// <param name="status">单状态。</param>
        /// <returns>该状态的单据数量。</returns>
        public static Int32 CountByStatus(String status)
            => (Int32)FindCount(_.Status == status);

        /// <summary>取当日同前缀的最后一个单号（按单号倒序，只取一行），供流水号生成用。</summary>
        /// <remarks>
        /// 不用 Count+1：删草稿/作废会让计数变小，复用已出现过的单号。
        /// 本方法恒查库、只回传 OrderNo 一列，单号多时不会把整批实体拉进内存。
        /// </remarks>
        /// <param name="prefix">单号前缀，如 IQC-20261221-。</param>
        /// <returns>最大的同前缀单号；无匹配返回 null。</returns>
        public static String FindLastOrderNo(String prefix)
        {
            if (String.IsNullOrEmpty(prefix)) return null;

            var rows = FindAll(_.OrderNo.StartsWith(prefix), "OrderNo Desc", "Id,OrderNo", 0, 1);
            return rows?.FirstOrDefault()?.OrderNo;
        }

        /// <summary>按收货单号集合批量取检验单（收货单查询页标注「行已有检验单」用，避免逐行查询）。</summary>
        /// <param name="rcNumbers">收货单号集合（一页最多几十个）。</param>
        /// <returns>命中的检验单；空集合返回空列表。</returns>
        public static IList<InspectionOrder> FindAllByRCNumbers(IList<String> rcNumbers)
        {
            if (rcNumbers == null || rcNumbers.Count == 0) return [];

            return FindAll(_.RCNumber.In(rcNumbers)) ?? [];
        }

        /// <summary>按收货单号 + 行号取同 RC 行的全部检验单（复检链判断用）。</summary>
        /// <remarks>与生成方法 <c>FindAllByRCNumberAndRCLineNo</c> 的区别：本方法恒查库，不读实体缓存。
        /// 复检判断紧跟在插入之后，读缓存会拿到插入前的旧集合。</remarks>
        /// <param name="rcNumber">收货单号。</param>
        /// <param name="rcLineNo">收货单行号。</param>
        /// <returns>该行下的检验单（含历史复检单），无匹配返回空列表。</returns>
        public static IList<InspectionOrder> FindAllByRCNumberAndRCLineNo(String rcNumber, Int32 rcLineNo)
        {
            if (rcNumber.IsNullOrEmpty()) return [];

            return FindAll(_.RCNumber == rcNumber & _.RCLineNo == rcLineNo) ?? [];
        }

        /// <summary>按供应商编码取检验单（供应商报告按 PO 行分组用）。</summary>
        /// <remarks>与生成方法 <c>FindAllBySupplierCode</c> 的区别：本方法恒查库，不读实体缓存。</remarks>
        /// <param name="supplierCode">供应商编码。</param>
        /// <returns>该供应商的检验单，无匹配返回空列表。</returns>
        public static IList<InspectionOrder> FindAllBySupplierCode(String supplierCode)
        {
            if (supplierCode.IsNullOrEmpty()) return [];

            return FindAll(_.SupplierCode == supplierCode) ?? [];
        }
    }
}

/// <summary>变更日志的数据层查询。</summary>
public partial class ChangeLog
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>分页查询变更日志（按编号倒序）。</summary>
        /// <remarks>数据库侧分页（LIMIT/OFFSET），不用 PageParameter —— 它在临时 SQLite 下 TotalCount 恒 0。</remarks>
        /// <param name="objectType">对象类型（精确，可空）。</param>
        /// <param name="objectId">对象 Id（精确，可空）。</param>
        /// <param name="fieldName">字段名（精确，可空）。</param>
        /// <param name="operatorName">操作人（模糊，可空）。</param>
        /// <param name="start">操作时间起（含）。</param>
        /// <param name="end">操作时间止（不含）。</param>
        /// <param name="pageIndex">页码，从 1 开始。</param>
        /// <param name="pageSize">页大小（调用方钳制上限）。</param>
        /// <param name="total">符合条件的总行数。</param>
        /// <returns>当前页日志。</returns>
        public static IList<ChangeLog> SearchPaged(String objectType, String objectId, String fieldName, String operatorName,
            DateTime start, DateTime end, Int32 pageIndex, Int32 pageSize, out Int32 total)
        {
            var exp = new WhereExpression();

            if (!objectType.IsNullOrEmpty()) exp &= _.ObjectType == objectType;
            if (!objectId.IsNullOrEmpty()) exp &= _.ObjectId == objectId;
            if (!fieldName.IsNullOrEmpty()) exp &= _.FieldName == fieldName;
            if (!operatorName.IsNullOrEmpty()) exp &= _.Operator.Contains(operatorName.Trim());
            exp &= _.OperateTime >= start & _.OperateTime < end;

            total = (Int32)FindCount(exp, null, null, 0, 0);
            if (total == 0) return [];

            var skip = (pageIndex - 1) * pageSize;
            if (skip >= total) return [];

            return FindAll(exp, "Id Desc", null, skip, pageSize) ?? [];
        }

        /// <summary>取某对象的变更历史（按编号倒序），用于详情页追溯。</summary>
        /// <param name="objectType">对象类型。</param>
        /// <param name="objectId">对象主键。</param>
        /// <param name="take">最多取多少条，&lt;=0 按 50 处理。</param>
        /// <returns>变更记录。</returns>
        public static IList<ChangeLog> FindHistory(String objectType, String objectId, Int32 take)
            => FindAll(_.ObjectType == objectType & _.ObjectId == objectId,
                "Id Desc", null, 0, take <= 0 ? 50 : take) ?? [];
    }
}

/// <summary>缺陷类型字典的数据层查询。</summary>
public partial class Defect
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按缺陷编码集合批量取字典（Pareto 统计名称映射用，避免整表读取）。</summary>
        /// <param name="codes">缺陷编码集合；空集合直接返回空。</param>
        /// <returns>命中的缺陷类型（仅 Id,DefectCode,DefectName,Category）。</returns>
        public static IList<Defect> FindByCodes(IList<String> codes)
        {
            if (codes == null || codes.Count == 0) return [];

            return FindAll(_.DefectCode.In(codes), null, "Id,DefectCode,DefectName,Category", 0, 0) ?? [];
        }
    }
}

/// <summary>不合格描述的数据层查询。</summary>
public partial class DefectRecord
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按检验单取不合格描述。</summary>
        /// <remarks>与生成方法 <c>FindAllByOrderId</c> 的区别：本方法恒查库，不读实体缓存。</remarks>
        /// <param name="orderId">检验单 Id。</param>
        /// <returns>不合格描述列表。</returns>
        public static IList<DefectRecord> FindAllByOrderId(Int32 orderId)
            => FindAll(_.OrderId == orderId);

        /// <summary>按多个检验单批量取不合格描述（统计用，调用方自行分批避免参数上限）。</summary>
        /// <param name="orderIds">检验单 Id 集合。</param>
        /// <returns>不合格描述列表。</returns>
        public static IList<DefectRecord> FindAllByOrderIds(IList<Int32> orderIds)
        {
            if (orderIds == null || orderIds.Count == 0) return [];

            return FindAll(_.OrderId.In(orderIds));
        }
    }
}

/// <summary>不合格照片的数据层查询。</summary>
public partial class DefectPhoto
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按检验单取不合格照片。</summary>
        /// <remarks>与生成方法 <c>FindAllByOrderId</c> 的区别：本方法恒查库，不读实体缓存。</remarks>
        /// <param name="orderId">检验单 Id。</param>
        /// <returns>照片列表。</returns>
        public static IList<DefectPhoto> FindAllByOrderId(Int32 orderId)
            => FindAll(_.OrderId == orderId);
    }
}

/// <summary>检验项快照的数据层查询。</summary>
public partial class InspectOrderItem
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按多个检验单批量取检验项（统计用，调用方自行分批避免参数上限）。</summary>
        /// <param name="orderIds">检验单 Id 集合。</param>
        /// <returns>检验项列表。</returns>
        public static IList<InspectOrderItem> FindAllByOrderIds(IList<Int32> orderIds)
        {
            if (orderIds == null || orderIds.Count == 0) return [];

            return FindAll(_.OrderId.In(orderIds));
        }

        /// <summary>按检验单取检验项快照（按 Id 升序，与录入/报告的条目顺序一致）。</summary>
        /// <remarks>与生成方法 <c>FindAllByOrderId</c> 的区别：本方法恒查库，不读实体缓存。</remarks>
        /// <param name="orderId">检验单 Id。</param>
        /// <returns>该单的检验项，无匹配返回空列表。</returns>
        public static IList<InspectOrderItem> FindAllByOrderId(Int32 orderId)
        {
            if (orderId <= 0) return [];

            return FindAll(_.OrderId == orderId, "Id Asc", null, 0, 0) ?? [];
        }

        /// <summary>按 Id 批量取检验项名称（照片列表回填用，避免逐张照片查一次库）。</summary>
        /// <param name="ids">检验项 Id 集合。</param>
        /// <returns>Id → ItemName 字典；空集合返回空字典。</returns>
        public static IDictionary<Int32, String> FindNamesByIds(IList<Int32> ids)
        {
            var result = new Dictionary<Int32, String>();
            if (ids == null || ids.Count == 0) return result;

            var rows = FindAll(_.Id.In(ids), null, "Id,ItemName", 0, 0);
            if (rows == null) return result;

            foreach (var row in rows) result[row.Id] = row.ItemName;
            return result;
        }
    }
}

/// <summary>系统参数的数据层查询。</summary>
public partial class SysParam
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按键取值；不存在返回 <c>null</c>。</summary>
        /// <remarks>同步水位由 SyncAgent 另进程写入，必须查库而不是读实体缓存，否则会拿到旧水位。</remarks>
        /// <param name="key">参数键。</param>
        /// <returns>参数实体。</returns>
        public static SysParam FindByKey(String key)
        {
            if (key.IsNullOrEmpty()) return null;

            return Find(_.ParamKey == key);
        }
    }
}

/// <summary>供应商主数据的数据层查询。</summary>
public partial class Supplier
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按供应商编码查找（精确）。</summary>
        /// <remarks>主数据由同步程序写入，必须查库；生成方法 <c>FindBySupplierCode</c> 会先命中实体缓存。</remarks>
        /// <param name="code">供应商编码。</param>
        /// <returns>供应商实体。</returns>
        public static Supplier FindByCode(String code)
        {
            if (code.IsNullOrEmpty()) return null;

            return Find(_.SupplierCode == code);
        }

        /// <summary>供应商联系人页左侧列表的服务端分页（关键字按编码 / 名称模糊，下沉 SQL）。</summary>
        /// <remarks>真·分页：FindCount 取总数 + FindAll 按 skip/take 取当页；不把整表读进浏览器。</remarks>
        /// <param name="keyword">关键字（模糊，可空）。</param>
        /// <param name="pageIndex">页码，从 1 开始。</param>
        /// <param name="pageSize">页大小（调用方钳制上限）。</param>
        /// <param name="total">符合条件的总行数。</param>
        /// <returns>当前页供应商，按编码升序。</returns>
        public static IList<Supplier> SearchPaged(String keyword, Int32 pageIndex, Int32 pageSize, out Int32 total)
        {
            var exp = new WhereExpression();
            exp &= _.SupplierCode != null & _.SupplierCode != "";
            if (!keyword.IsNullOrEmpty())
            {
                var key = keyword.Trim();
                exp &= (_.SupplierCode.Contains(key) | _.Name.Contains(key));
            }

            total = (Int32)FindCount(exp);
            if (total == 0) return [];

            var skip = (pageIndex - 1) * pageSize;
            if (skip >= total) return [];

            return FindAll(exp, "SupplierCode Asc", "Id,SupplierCode,Name,Enable", skip, pageSize) ?? [];
        }

        /// <summary>按供应商编码集合批量取（统计排行名称映射用，避免整表读取）。</summary>
        /// <param name="codes">供应商编码集合；空集合直接返回空。</param>
        /// <returns>命中的供应商（仅 Id,SupplierCode,Name）。</returns>
        public static IList<Supplier> FindByCodes(IList<String> codes)
        {
            if (codes == null || codes.Count == 0) return [];

            return FindAll(_.SupplierCode.In(codes), null, "Id,SupplierCode,Name", 0, 0) ?? [];
        }
    }
}

/// <summary>发送日志的数据层查询。</summary>
public partial class SendLog
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>取所有发送成功的日志（工作台「待发送报告」口径）。</summary>
        /// <returns>发送成功的日志。</returns>
        public static IList<SendLog> FindAllSucceeded()
            => FindAll(_.Status == "Success");

        /// <summary>只取发送成功日志的单号列（工作台差集用）。</summary>
        /// <returns>成功发送过的单号列表。</returns>
        public static IList<String> FindSucceededOrderNos()
            => FindAll(_.Status == "Success", null, "Id,OrderNo", 0, 0)?
                .Select(e => e.OrderNo).Where(e => !e.IsNullOrEmpty()).ToList() ?? [];
    }
}

/// <summary>检验方案的数据层查询。</summary>
public partial class InspectPlan
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>取同方案码、同类别、已发布的其他版本（发布新版本时要一并冻结）。</summary>
        /// <param name="planCode">方案码。</param>
        /// <param name="category">检验类别。</param>
        /// <param name="excludeId">要排除的方案 Id（通常是本次发布的那个）。</param>
        /// <returns>兄弟方案列表。</returns>
        public static IList<InspectPlan> FindAllPublishedSiblings(String planCode, String category, Int32 excludeId)
            => FindAll(_.PlanCode == planCode
                & _.Category == category
                & _.Status == "Published"
                & _.Id != excludeId);

        /// <summary>LOV 远程搜索：按方案编码分页取方案（明细表单的「所属方案」下拉）。</summary>
        /// <param name="keyword">方案编码关键字。</param>
        /// <param name="pageIndex">页码，从 1 开始。</param>
        /// <param name="pageSize">页大小。</param>
        /// <param name="total">命中总数。</param>
        /// <returns>当前页方案。</returns>
        public static IList<InspectPlan> SearchPaged(String keyword, Int32 pageIndex, Int32 pageSize, out Int32 total)
        {
            var exp = new WhereExpression();
            if (!keyword.IsNullOrEmpty()) exp &= _.PlanCode.Contains(keyword.Trim());
            total = (Int32)FindCount(exp);
            if (total == 0) return [];

            var skip = (pageIndex - 1) * pageSize;
            if (skip >= total) return [];

            return FindAll(exp, "PlanCode Asc", "Id,PlanCode,Category,Version,Status", skip, pageSize) ?? [];
        }
    }
}

/// <summary>收货单的数据层查询。</summary>
public partial class Receipt
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按收货单号精确查找（业务自然键；直查库不读缓存）。</summary>
        /// <remarks>
        /// 收货建单的幂等判定必须用它：ERP 侧 <c>ExternalReceiptId</c> 可能随推送批次变化，
        /// 只按外部标识判重会漏判，导致同一张 RC 被重复建单并撞检验单唯一索引（2026-12-08 现场）。
        /// </remarks>
        /// <param name="rcNumber">收货单号（大小写与前后空格不敏感）。</param>
        /// <returns>收货单；不存在返回 null。</returns>
        public static Receipt FindByRCNumber(String rcNumber)
        {
            if (rcNumber.IsNullOrEmpty()) return null;

            // 用带条件的 FindAll（直查库）而不是 Entity.Find/生成方法——后者在缓存阈值内会读 Meta.Cache，
            // 幂等判定拿旧缓存会漏判或误判。
            var list = FindAll(_.RCNumber == rcNumber.Trim(), null, null, 0, 1);

            return list == null || list.Count == 0 ? null : list[0];
        }

        /// <summary>收货单查询页主查询：收货单号/供应商编码模糊 + 料号（经收货单行）过滤，分页。</summary>
        /// <remarks>
        /// 料号不在收货单抬头，而在收货单行上——先查命中料号的行的 ReceiptId 集合，再用 In 过滤抬头。
        /// 查询页是全员的只读入口，用 FindCount + 按页取的真·分页（与 ChangeLog.SearchPaged 同款），
        /// 不做「整表读进内存再 Skip/Take」。
        /// </remarks>
        /// <param name="rcNumber">收货单号（模糊，可空）。</param>
        /// <param name="supplierCode">供应商编码（模糊，可空）。</param>
        /// <param name="itemCode">料号（模糊，可空；经收货单行过滤）。</param>
        /// <param name="pageIndex">页码，从 1 开始。</param>
        /// <param name="pageSize">页大小（调用方钳制上限）。</param>
        /// <param name="total">符合条件的总行数。</param>
        /// <returns>当前页收货单，按编号倒序（近似创建倒序）。</returns>
        public static IList<Receipt> SearchForQuery(String rcNumber, String supplierCode, String itemCode,
            Int32 pageIndex, Int32 pageSize, out Int32 total)
        {
            var exp = new WhereExpression();

            if (!rcNumber.IsNullOrEmpty()) exp &= _.RCNumber.Contains(rcNumber.Trim());
            if (!supplierCode.IsNullOrEmpty()) exp &= _.SupplierCode.Contains(supplierCode.Trim());

            if (!itemCode.IsNullOrEmpty())
            {
                // 料号过滤下沉到收货单行：先取命中行的 ReceiptId 集合，再用 In 过滤抬头。
                // 集合为空说明没有任何行含该料号 → 直接短路返回，避免无谓的抬头查询。
                var receiptIds = ReceiptLine.Finder.FindReceiptIdsByItemCode(itemCode);
                if (receiptIds.Count == 0)
                {
                    total = 0;
                    return [];
                }
                exp &= _.Id.In(receiptIds);
            }

            total = (Int32)FindCount(exp, null, null, 0, 0);
            if (total == 0) return [];

            var skip = (pageIndex - 1) * pageSize;
            if (skip >= total) return [];

            return FindAll(exp, "Id Desc", null, skip, pageSize) ?? [];
        }
    }
}

/// <summary>收货单行的数据层查询。</summary>
public partial class ReceiptLine
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>查含指定料号（模糊）的收货单行的 ReceiptId 去重集合（收货单查询页的料号过滤用）。</summary>
        /// <param name="itemCode">料号（模糊匹配）。</param>
        /// <returns>去重后的 ReceiptId 集合；无命中返回空集合。</returns>
        public static IList<Int32> FindReceiptIdsByItemCode(String itemCode)
        {
            if (itemCode.IsNullOrEmpty()) return [];

            return FindAll(_.ItemCode.Contains(itemCode.Trim()))
                .Select(l => l.ReceiptId)
                .Distinct()
                .ToList();
        }

        /// <summary>按收货单 Id 集合批量取收货单行（收货单查询页展示行明细用，避免逐单查询）。</summary>
        /// <param name="receiptIds">收货单 Id 集合（一页最多几十个）。</param>
        /// <returns>命中的收货单行；空集合返回空列表。</returns>
        public static IList<ReceiptLine> FindAllByReceiptIds(IList<Int32> receiptIds)
        {
            if (receiptIds == null || receiptIds.Count == 0) return [];

            return FindAll(_.ReceiptId.In(receiptIds)) ?? [];
        }

        /// <summary>按收货单号取收货单行（RC 快速带入用，扫完即查不读缓存）。</summary>
        /// <remarks>与生成方法 <c>FindAllByRCNumber</c> 的区别：本方法恒查库，不读实体缓存。
        /// ERP 推送刚落库的收货单行，读缓存会拿到空集合，表现为「扫了单却带不出行」。</remarks>
        /// <param name="rcNumber">收货单号。</param>
        /// <returns>该收货单下的行，无匹配返回空列表。</returns>
        public static IList<ReceiptLine> FindAllByRCNumber(String rcNumber)
        {
            if (rcNumber.IsNullOrEmpty()) return [];

            return FindAll(_.RCNumber == rcNumber, "RCLineNo Asc", null, 0, 0) ?? [];
        }
    }
}

/// <summary>产品分类的数据层查询（Doc/13 v2.0）。</summary>
public partial class ItemCategory
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按分类名称精确查（名称即业务码，唯一索引）。直查库，不读缓存。</summary>
        /// <param name="name">分类名称。</param>
        /// <returns>命中的分类；未找到返回 null。</returns>
        public static ItemCategory FindByName(String name)
        {
            if (name.IsNullOrEmpty()) return null;

            var list = FindAll(_.Name == name.Trim(), null, null, 0, 1);
            return list == null || list.Count == 0 ? null : list[0];
        }

        /// <summary>取全部启用的分类（含未删除），按名称升序。</summary>
        /// <returns>启用分类列表；无数据返回空列表。</returns>
        public static IList<ItemCategory> FindAllEnabled()
            => FindAll(_.Enable == true & _.Deleted == 0, "Name Asc", null, 0, 0) ?? [];
    }
}

/// <summary>物料主数据的数据层查询（应用层拼条件的唯一入口）。</summary>
public partial class ItemMaster
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按料号精确查，直查库不读缓存（ERP 同步写入后必须立即读到）。</summary>
        /// <param name="itemCode">料号。</param>
        /// <returns>命中的料号；未找到返回 null。</returns>
        public static ItemMaster FindByCode(String itemCode)
        {
            if (itemCode.IsNullOrEmpty()) return null;

            var list = FindAll(_.ItemCode == itemCode.Trim(), null, null, 0, 1);
            return list == null || list.Count == 0 ? null : list[0];
        }

        /// <summary>按料号集合批量查（收货建单一次预载多行料号、统计名称映射，避免逐行/整表读取）。</summary>
        /// <param name="itemCodes">料号集合；空集合直接返回空。</param>
        /// <returns>命中的料号（取方案解析与名称映射所需字段）。</returns>
        public static IList<ItemMaster> FindByCodes(IList<String> itemCodes)
        {
            if (itemCodes == null || itemCodes.Count == 0) return [];

            return FindAll(_.ItemCode.In(itemCodes), null,
                "Id,ItemCode,ItemName,CategoryId,CategoryName,DefaultVisualPlanId,DefaultDimensionPlanId,DefaultFunctionPlanId", 0, 0) ?? [];
        }

        /// <summary>按产品分类取料号，直查库不读缓存。</summary>
        /// <param name="categoryId">分类 Id；0 = 未分类。</param>
        /// <returns>该分类下的料号列表。</returns>
        public static IList<ItemMaster> FindAllByCategoryId(Int32 categoryId)
            => FindAll(_.CategoryId == categoryId, "ItemCode Asc", null, 0, 0) ?? [];

        /// <summary>统计某分类下的料号数（产品分类页展示用）。</summary>
        /// <param name="categoryId">分类 Id。</param>
        /// <returns>料号数。</returns>
        public static Int32 CountByCategoryId(Int32 categoryId)
            => (Int32)FindCount(_.CategoryId == categoryId);

        /// <summary>料号维护 / 方案绑定页的料号分页查询（关键字按 料号 / 名称 / 分类名 模糊）。</summary>
        /// <remarks>
        /// <para>真·分页：<c>FindCount</c> 取总数、<c>FindAll</c> 按 skip/take 取当页，<b>不</b>把整表读进内存再 Skip/Take。
        /// 料号已到数千条，整表返回会让浏览器渲染上万行 DOM 直接卡死（2026-12-09 线上反馈「页面无响应」）。</para>
        /// <para>不用 <c>PageParameter</c>：临时 SQLite 下它的 <c>TotalCount</c> 恒 0（见 ChangeLog.SearchPaged 的同款注释）。</para>
        /// </remarks>
        /// <param name="keyword">关键字（模糊，可空）。</param>
        /// <param name="onlyUncategorized">只看未分类（<c>CategoryId &lt;= 0</c>）。</param>
        /// <param name="onlyMissingVisual">只看缺外观模板（<c>DefaultVisualPlanId &lt;= 0</c>）。</param>
        /// <param name="categoryId">限定产品分类；0 = 不限。</param>
        /// <param name="pageIndex">页码，从 1 开始。</param>
        /// <param name="pageSize">页大小（调用方钳制上限）。</param>
        /// <param name="total">符合条件的总行数。</param>
        /// <returns>当前页料号，按料号升序。</returns>
        public static IList<ItemMaster> SearchPaged(String keyword, Boolean onlyUncategorized, Boolean onlyMissingVisual,
            Int32 categoryId, Int32 pageIndex, Int32 pageSize, out Int32 total)
        {
            var exp = new WhereExpression();

            if (!keyword.IsNullOrEmpty())
            {
                var key = keyword.Trim();
                exp &= (_.ItemCode.Contains(key) | _.ItemName.Contains(key)) | _.CategoryName.Contains(key);
            }
            if (onlyUncategorized) exp &= _.CategoryId <= 0;
            if (onlyMissingVisual) exp &= _.DefaultVisualPlanId <= 0;
            if (categoryId > 0) exp &= _.CategoryId == categoryId;

            total = (Int32)FindCount(exp);
            if (total == 0) return [];

            var skip = (pageIndex - 1) * pageSize;
            if (skip >= total) return [];

            return FindAll(exp, "ItemCode Asc", null, skip, pageSize) ?? [];
        }

        /// <summary>统计未分类的料号数（页面筛选按钮上的角标）。</summary>
        /// <returns>未分类料号数。</returns>
        public static Int32 CountUncategorized() => (Int32)FindCount(_.CategoryId <= 0);

        /// <summary>统计缺外观模板的料号数（外观是必检项，缺失说明分类默认也没配）。</summary>
        /// <returns>缺外观模板的料号数。</returns>
        public static Int32 CountMissingVisual() => (Int32)FindCount(_.DefaultVisualPlanId <= 0);

        /// <summary>统计启用中的料号数（尺寸规格统计卡片用）。</summary>
        /// <returns>启用料号数。</returns>
        public static Int32 CountEnabled() => (Int32)FindCount(_.Enable == true);

        /// <summary>统计已配产品分类的启用料号数（尺寸规格统计卡片用）。</summary>
        /// <returns>已分类的启用料号数。</returns>
        public static Int32 CountEnabledWithCategory() => (Int32)FindCount(_.Enable == true & _.CategoryId > 0);

        /// <summary>
        /// 取「已分类 + 有尺寸模板可对照」的启用料号，供统计规格缺口。
        /// </summary>
        /// <remarks>
        /// 三张表全表读进内存再 GroupBy 是 2026-12-09 巡检发现的旧写法；这里把筛选下沉到 SQL，
        /// 只把真正需要对照的料号读出来，且只取四个字段。分类默认指针通过 <paramref name="categoryIdsWithPlan"/>
        /// 转成 IN 条件，避免「先取全部料号再逐条解析模板」。
        /// </remarks>
        /// <param name="categoryIdsWithPlan">已配默认尺寸模板的产品分类 Id 集合；空集合表示只看料号自己的例外指针。</param>
        /// <returns>待对照的启用料号。</returns>
        public static IList<ItemMaster> FindDimensionCandidates(IList<Int32> categoryIdsWithPlan)
        {
            var exp = _.Enable == true & _.CategoryId > 0 & _.DefaultDimensionPlanId > 0;
            if (categoryIdsWithPlan != null && categoryIdsWithPlan.Count > 0)
                exp |= _.Enable == true & _.CategoryId > 0 & _.DefaultDimensionPlanId <= 0 & _.CategoryId.In(categoryIdsWithPlan);

            return FindAll(exp, "ItemCode Asc", "Id,ItemCode,CategoryId,DefaultDimensionPlanId,Enable", 0, 0) ?? [];
        }
    }
}

/// <summary>尺寸规格的数据层查询。</summary>
public partial class ItemDimensionSpec
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按料号集合统计启用规格行（尺寸规格统计卡片用，避免整表 GroupBy）。</summary>        /// <param name="itemCodes">料号集合；空集合直接返回空字典。</param>
        /// <returns>键为料号（不区分大小写），值为启用规格行数。</returns>
        public static IDictionary<String, Int32> CountEnabledByItemCodes(IList<String> itemCodes)
        {
            if (itemCodes == null || itemCodes.Count == 0) return new Dictionary<String, Int32>(StringComparer.OrdinalIgnoreCase);

            var list = FindAll(_.Enable != false & _.ItemCode.In(itemCodes), null, "Id,ItemCode,Enable", 0, 0);
            var result = new Dictionary<String, Int32>(StringComparer.OrdinalIgnoreCase);
            if (list == null) return result;
            foreach (var item in list)
            {
                if (item.ItemCode.IsNullOrEmpty()) continue;
                result.TryGetValue(item.ItemCode, out var count);
                result[item.ItemCode] = count + 1;
            }
            return result;
        }

        /// <summary>按料号取全部尺寸规格行（建单解析测量项标准值用，含停用行由调用方再筛）。</summary>
        /// <remarks>与生成方法 <c>FindAllByItemCode</c> 的区别：本方法恒查库，不读实体缓存。
        /// 规格导入与复制服务写完立即回读，读缓存会拿到导入前的旧行。</remarks>
        /// <param name="itemCode">料号。</param>
        /// <returns>该料号的规格行，无匹配返回空列表。</returns>
        public static IList<ItemDimensionSpec> FindAllByItemCode(String itemCode)
        {
            if (itemCode.IsNullOrEmpty()) return [];

            return FindAll(_.ItemCode == itemCode) ?? [];
        }
    }
}

/// <summary>检验方案明细的数据层查询。</summary>
public partial class InspectPlanLine
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按方案集合统计适用的尺寸测量项数（尺寸规格统计卡片用，避免整表 GroupBy）。</summary>
        /// <param name="planIds">方案 Id 集合；空集合直接返回空字典。</param>
        /// <returns>键为方案 Id，值为适用测量项数。</returns>
        public static IDictionary<Int32, Int32> CountApplicableDimensionByPlans(IList<Int32> planIds)
        {
            var result = new Dictionary<Int32, Int32>();
            if (planIds == null || planIds.Count == 0) return result;

            var list = FindAll(_.IsApplicable != false & _.Category == InspectPlan.CategoryDimension & _.PlanId.In(planIds),
                null, "Id,PlanId,Category,IsApplicable", 0, 0);
            if (list == null) return result;
            foreach (var line in list)
            {
                result.TryGetValue(line.PlanId, out var count);
                result[line.PlanId] = count + 1;
            }
            return result;
        }

        /// <summary>按方案取全部明细行（绑定校验、发布查重与建单下发用）。</summary>
        /// <remarks>与生成方法 <c>FindAllByPlanId</c> 的区别：本方法恒查库，不读实体缓存。
        /// 方案明细刚在后台改完就回读，读缓存会拿到改前的行。</remarks>
        /// <param name="planId">方案 Id。</param>
        /// <returns>该方案的明细行，无匹配返回空列表。</returns>
        public static IList<InspectPlanLine> FindAllByPlanId(Int32 planId)
        {
            if (planId <= 0) return [];

            return FindAll(_.PlanId == planId) ?? [];
        }

        /// <summary>按方案取适用明细行（恒查库，不读实体缓存）。</summary>
        /// <remarks>
        /// 与生成方法 <c>FindAllApplicable</c> 的区别：后者在表行数小于 MaxCacheCount 时返回缓存中的实体引用，
        /// 调用方一旦改写字段（如建单时把模板行的标准值覆盖为料号规格）就会污染缓存，串到别的料号。
        /// 建单解析必须用本方法拿独立实体，不碰缓存。
        /// </remarks>
        /// <param name="planId">方案 Id。</param>
        /// <returns>该方案的适用明细行，无匹配返回空列表。</returns>
        public static IList<InspectPlanLine> FindApplicableByPlanId(Int32 planId)
        {
            if (planId <= 0) return [];

            return FindAll(_.PlanId == planId & _.IsApplicable == true) ?? [];
        }
    }
}

/// <summary>供应商联系人的数据层查询。</summary>
public partial class SupplierContact
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按供应商编码集合取联系人（统计卡片用，只查当前页供应商）。</summary>
        /// <param name="supplierCodes">供应商编码集合；空集合直接返回空列表。</param>
        /// <returns>这些供应商下的全部联系人。</returns>
        public static IList<SupplierContact> FindAllBySupplierCodes(IList<String> supplierCodes)
        {
            if (supplierCodes == null || supplierCodes.Count == 0) return [];

            return FindAll(_.SupplierCode.In(supplierCodes), null, "Id,SupplierCode,ContactName,Email,IsPrimary,Enable", 0, 0) ?? [];
        }

        /// <summary>按供应商编码取联系人（报告收件人、主联系人唯一性判断用）。</summary>
        /// <remarks>与生成方法 <c>FindAllBySupplierCode</c> 的区别：本方法恒查库，不读实体缓存。
        /// 主联系人移交写完立即回读，读缓存会看到两个主联系人。</remarks>
        /// <param name="supplierCode">供应商编码。</param>
        /// <returns>该供应商下的联系人，无匹配返回空列表。</returns>
        public static IList<SupplierContact> FindAllBySupplierCode(String supplierCode)
        {
            if (supplierCode.IsNullOrEmpty()) return [];

            return FindAll(_.SupplierCode == supplierCode) ?? [];
        }
    }
}

/// <summary>检验项目字典的数据层查询。</summary>
public partial class InspectItem
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>LOV 远程搜索：按编码 / 名称分页取检验项目（明细表单的「检验项目」下拉）。</summary>
        /// <param name="keyword">编码或名称关键字。</param>
        /// <param name="pageIndex">页码，从 1 开始。</param>
        /// <param name="pageSize">页大小。</param>
        /// <param name="total">命中总数。</param>
        /// <returns>当前页检验项目。</returns>
        public static IList<InspectItem> SearchPaged(String keyword, Int32 pageIndex, Int32 pageSize, out Int32 total)
        {
            var exp = new WhereExpression();
            exp &= _.Enable != false;
            if (!keyword.IsNullOrEmpty())
            {
                var key = keyword.Trim();
                exp &= (_.InspectItemCode.Contains(key) | _.ItemName.Contains(key));
            }
            total = (Int32)FindCount(exp);
            if (total == 0) return [];

            var skip = (pageIndex - 1) * pageSize;
            if (skip >= total) return [];

            return FindAll(exp, "InspectItemCode Asc", "Id,InspectItemCode,ItemName,Category,Enable", skip, pageSize) ?? [];
        }
    }
}

/// <summary>量具台账的数据层查询。</summary>
public partial class Gauge
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按量具编号批量取台账行（提交校验/软提示共用，恒查库不读实体缓存）。</summary>
        /// <param name="codes">量具编号集合（已 Trim）。</param>
        /// <returns>命中的量具；未命中的编号不在结果中，由调用方按编号判断。</returns>
        public static IList<Gauge> FindByGaugeCodes(IList<String> codes)
        {
            if (codes == null || codes.Count == 0) return [];

            return FindAll(_.GaugeCode.In(codes), null, "Id,GaugeCode,Name,Enable,Status,NextCalibrationDate", 0, 0) ?? [];
        }

        /// <summary>LOV 远程搜索：按编号 / 名称分页取检具（明细表单的「工具」下拉）。</summary>
        /// <param name="keyword">编号或名称关键字。</param>
        /// <param name="pageIndex">页码，从 1 开始。</param>
        /// <param name="pageSize">页大小。</param>
        /// <param name="total">命中总数。</param>
        /// <returns>当前页检具。</returns>
        public static IList<Gauge> SearchPaged(String keyword, Int32 pageIndex, Int32 pageSize, out Int32 total)
        {
            var exp = new WhereExpression();
            exp &= _.Enable != false;
            if (!keyword.IsNullOrEmpty())
            {
                var key = keyword.Trim();
                exp &= (_.GaugeCode.Contains(key) | _.Name.Contains(key));
            }
            total = (Int32)FindCount(exp);
            if (total == 0) return [];

            var skip = (pageIndex - 1) * pageSize;
            if (skip >= total) return [];

            return FindAll(exp, "GaugeCode Asc", "Id,GaugeCode,Name,Type,Enable", skip, pageSize) ?? [];
        }
    }
}

/// <summary>整改记录的数据层查询（C-10 轻量闭环）。</summary>
public partial class Rectification
{
    /// <summary>数据层查询方法。</summary>
    public static class Finder
    {
        /// <summary>按检验单取整改记录（查询页整改抽屉用）。</summary>
        /// <remarks>与生成方法 <c>FindAllByOrderId</c> 的区别：本方法恒查库，不读实体缓存。</remarks>
        /// <param name="orderId">检验单 Id。</param>
        /// <returns>该单的整改记录，无匹配返回空列表。</returns>
        public static IList<Rectification> FindAllByOrderId(Int32 orderId)
        {
            if (orderId <= 0) return [];

            return FindAll(_.OrderId == orderId) ?? [];
        }

        /// <summary>按 RC 行取历史整改记录（跨复检单判断未闭环用）。</summary>
        /// <remarks>与生成方法 <c>FindAllByRCNumberAndRCLineNo</c> 的区别：本方法恒查库，不读实体缓存。</remarks>
        /// <param name="rcNumber">收货单号。</param>
        /// <param name="rcLineNo">收货单行号。</param>
        /// <returns>该 RC 行的全部整改记录，无匹配返回空列表。</returns>
        public static IList<Rectification> FindAllByRCNumberAndRCLineNo(String rcNumber, Int32 rcLineNo)
        {
            if (rcNumber.IsNullOrEmpty()) return [];

            return FindAll(_.RCNumber == rcNumber & _.RCLineNo == rcLineNo) ?? [];
        }
    }
}
