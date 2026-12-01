using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;
using System.Xml.Serialization;
using NewLife;
using NewLife.Data;
using NewLife.Log;
using NewLife.Model;
using NewLife.Reflection;
using NewLife.Threading;
using NewLife.Web;
using XCode;
using XCode.Cache;
using XCode.Configuration;
using XCode.DataAccessLayer;
using XCode.Membership;
using XCode.Shards;

namespace NewLife.IQC.Entities;

public partial class InspectionOrder : Entity<InspectionOrder>
{
    #region 对象操作
    // 控制最大缓存数量，Find/FindAll查询方法在表行数小于该值时走实体缓存
    private static Int32 MaxCacheCount = 1000;

    static InspectionOrder()
    {
        // 累加字段，生成 Update xx Set Count=Count+1234 Where xxx
        //var df = Meta.Factory.AdditionalFields;
        //df.Add(nameof(RCLineNo));

        // 拦截器 UserFilter、TimeFilter、IPFilter
        Meta.Filters.Add<TimeFilter>();

        // 实体缓存
        // var ec = Meta.Cache;
        // ec.Expire = 60;
    }

    /// <summary>验证并修补数据，返回验证结果，或者通过抛出异常的方式提示验证失败。</summary>
    /// <param name="method">添删改方法</param>
    public override Boolean Valid(DataMethod method)
    {
        //if (method == DataMethod.Delete) return true;
        // 如果没有脏数据，则不需要进行任何处理
        if (!HasDirty) return true;

        // 建议先调用基类方法，基类方法会做一些统一处理
        if (!base.Valid(method)) return false;

        // 在新插入数据或者修改了指定字段时进行修正
        //if (method == DataMethod.Insert && !Dirtys[nameof(CreateTime)]) CreateTime = DateTime.Now;

        // 检查唯一索引
        // CheckExist(method == DataMethod.Insert, nameof(RCNumber), nameof(RCLineNo), nameof(InspectCount));

        return true;
    }

    ///// <summary>首次连接数据库时初始化数据，仅用于实体类重载，用户不应该调用该方法</summary>
    //[EditorBrowsable(EditorBrowsableState.Never)]
    //protected override void InitData()
    //{
    //    // InitData一般用于当数据表没有数据时添加一些默认数据，该实体类的任何第一次数据库操作都会触发该方法，默认异步调用
    //    if (Meta.Session.Count > 0) return;

    //    if (XTrace.Debug) XTrace.WriteLine("开始初始化InspectionOrder[检验单(一RCLine=一检验单]数据……");

    //    var entity = new InspectionOrder();
    //    entity.OrderNo = "abc";
    //    entity.RCNumber = "abc";
    //    entity.RCLineNo = 0;
    //    entity.PONumber = "abc";
    //    entity.POLineNo = "abc";
    //    entity.SequenceNo = 0;
    //    entity.InspectCount = 0;
    //    entity.ItemCode = "abc";
    //    entity.SupplierCode = "abc";
    //    entity.PlanId = 0;
    //    entity.PlanVersion = 0;
    //    entity.SampleMode = "abc";
    //    entity.SampleCountVisual = 0;
    //    entity.SampleCountDimension = 0;
    //    entity.SampleCountFunction = 0;
    //    entity.Status = "abc";
    //    entity.Disposition = "abc";
    //    entity.DispositionApprover = "abc";
    //    entity.DispositionDate = DateTime.Now;
    //    entity.Locked = true;
    //    entity.Creator = "abc";
    //    entity.SubmitTime = DateTime.Now;
    //    entity.Insert();

    //    if (XTrace.Debug) XTrace.WriteLine("完成初始化InspectionOrder[检验单(一RCLine=一检验单]数据！");
    //}

    ///// <summary>已重载。基类先调用Valid(true)验证数据，然后在事务保护内调用OnInsert</summary>
    ///// <returns></returns>
    //public override Int32 Insert()
    //{
    //    return base.Insert();
    //}

    ///// <summary>已重载。在事务保护范围内处理业务，位于Valid之后</summary>
    ///// <returns></returns>
    //protected override Int32 OnDelete()
    //{
    //    return base.OnDelete();
    //}
    #endregion

    #region 扩展属性
    #endregion

    #region 高级查询

    // Select Count(Id) as Id,RCNumber From InspectionOrder Where CreateTime>'2020-01-24 00:00:00' Group By RCNumber Order By Id Desc limit 20
    static readonly FieldCache<InspectionOrder> _RCNumberCache = new(nameof(RCNumber))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取收货单号列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetRCNumberList() => _RCNumberCache.FindAllName();

    // Select Count(Id) as Id,ItemCode From InspectionOrder Where CreateTime>'2020-01-24 00:00:00' Group By ItemCode Order By Id Desc limit 20
    static readonly FieldCache<InspectionOrder> _ItemCodeCache = new(nameof(ItemCode))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取物料编码列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetItemCodeList() => _ItemCodeCache.FindAllName();

    // Select Count(Id) as Id,SupplierCode From InspectionOrder Where CreateTime>'2020-01-24 00:00:00' Group By SupplierCode Order By Id Desc limit 20
    static readonly FieldCache<InspectionOrder> _SupplierCodeCache = new(nameof(SupplierCode))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取供应商编码列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetSupplierCodeList() => _SupplierCodeCache.FindAllName();

    // Select Count(Id) as Id,Status From InspectionOrder Where CreateTime>'2020-01-24 00:00:00' Group By Status Order By Id Desc limit 20
    static readonly FieldCache<InspectionOrder> _StatusCache = new(nameof(Status))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取状态列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetStatusList() => _StatusCache.FindAllName();
    #endregion

    #region 业务操作

    /// <summary>按收货单行与检验次序查找检验单，用于重复提交前置校验</summary>
    /// <param name="rcNumber">收货单号</param>
    /// <param name="rcLineNo">收货单行号</param>
    /// <param name="inspectCount">检验次序，0 表示首检</param>
    /// <returns>已存在的检验单，不存在时返回 null</returns>
    public static InspectionOrder FindByRCAndLine(String rcNumber, Int32 rcLineNo, Int32 inspectCount)
        => Find(_.RCNumber == rcNumber & _.RCLineNo == rcLineNo & _.InspectCount == inspectCount);

    /// <summary>按检验单号查找检验单</summary>
    /// <param name="orderNo">检验单号</param>
    /// <returns>检验单，不存在时返回 null</returns>
    public static InspectionOrder FindByOrderNo(String orderNo) => Find(_.OrderNo == orderNo);

    /// <summary>按单号前缀查找检验单，用于生成当日流水号</summary>
    /// <param name="prefix">单号前缀，如 IQC-20260808-</param>
    /// <returns>同前缀检验单列表，无匹配时返回空列表</returns>
    public static IList<InspectionOrder> FindAllByOrderNoPrefix(String prefix)
        => FindAll(_.OrderNo.StartsWith(prefix));

    /// <summary>四维筛选 + 状态筛选 + 分页查询检验单，按创建时间倒序</summary>
    /// <param name="itemCode">物料编码，为空不过滤</param>
    /// <param name="supplierCode">供应商编码，为空不过滤</param>
    /// <param name="disposition">处置结论，为空不过滤</param>
    /// <param name="dateFrom">创建时间起（含），为空不过滤</param>
    /// <param name="dateTo">创建时间止（含当日），为空不过滤</param>
    /// <param name="pageIndex">页码，从 1 开始</param>
    /// <param name="pageSize">每页条数</param>
    /// <param name="total">输出：筛选结果总数</param>
    /// <param name="status">单据状态精确匹配（Pending/InProgress/Draft/Review/Completed/Voided），为空不过滤。
    /// 传 <c>Draft</c> 即可列出全部未完成的续录草稿。</param>
    /// <param name="productionBatchNo">生产批号精确匹配，为空不过滤。</param>
    /// <returns>当前页检验单列表，无匹配时返回空列表</returns>
    /// <remarks>DateTo 含当日，内部换算为次日零点前一 tick。分页采用内存 Skip/Take：
    /// XCode 12.3 的 FindAll(exp, PageParameter, null) 重载在本项目 SQLite 隔离测试环境下 TotalCount 恒为 0，
    /// 分页契约无法保持，故保留手写分页（见架构设计「设计决策」表，2026-11-16）。</remarks>
    public static IList<InspectionOrder> Search(String itemCode, String supplierCode, String disposition,
        DateTime? dateFrom, DateTime? dateTo, Int32 pageIndex, Int32 pageSize, out Int32 total, String status = null,
        String productionBatchNo = null)
    {
        var exp = BuildSearchExpression(itemCode, supplierCode, disposition, dateFrom, dateTo, status, productionBatchNo);

        var all = FindAll(exp);
        total = all.Count;
        return all.OrderByDescending(o => o.CreateTime).Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList();
    }

    /// <summary>按与 <c>Search</c> 完全相同的筛选语义取台账导出行（不分页，受 maxRows 限制）。</summary>
    /// <param name="itemCode">物料编码，为空不过滤</param>
    /// <param name="supplierCode">供应商编码，为空不过滤</param>
    /// <param name="disposition">处置结论，为空不过滤</param>
    /// <param name="dateFrom">创建时间起（含），为空不过滤</param>
    /// <param name="dateTo">创建时间止（含当日），为空不过滤</param>
    /// <param name="status">单据状态精确匹配，为空不过滤</param>
    /// <param name="productionBatchNo">生产批号精确匹配，为空不过滤</param>
    /// <param name="maxRows">最多取多少行，由调用方按内存上限传入</param>
    /// <param name="total">符合条件的总行数（不受 maxRows 限制，供调用方拦截超大导出）</param>
    /// <returns>按创建时间倒序的导出行；无匹配返回空列表</returns>
    /// <remarks>
    /// 只取前 maxRows 行、且总数交给 <c>FindCount</c>，避免像列表查询那样把整张表读进内存。
    /// 筛选条件抽成 <see cref="BuildSearchExpression"/>，确保「页面筛出什么、台账就导出什么」。
    /// </remarks>
    public static IList<InspectionOrder> SearchForExport(String itemCode, String supplierCode, String disposition,
        DateTime? dateFrom, DateTime? dateTo, String status, Int32 maxRows, out Int32 total,
        String productionBatchNo = null)
    {
        var exp = BuildSearchExpression(itemCode, supplierCode, disposition, dateFrom, dateTo, status, productionBatchNo);

        total = (Int32)FindCount(exp, null, null, 0, 0);
        if (total <= 0 || maxRows <= 0) return [];

        return FindAll(exp, "CreateTime Desc", null, 0, Math.Min(total, maxRows)) ?? [];
    }

    /// <summary>列表查询与台账导出共用的筛选表达式，避免两处口径漂移。</summary>
    private static WhereExpression BuildSearchExpression(String itemCode, String supplierCode, String disposition,
        DateTime? dateFrom, DateTime? dateTo, String status, String productionBatchNo = null)
    {
        var exp = new WhereExpression();
        if (!String.IsNullOrWhiteSpace(itemCode)) exp &= _.ItemCode.Contains(itemCode);
        if (!String.IsNullOrWhiteSpace(supplierCode)) exp &= _.SupplierCode.Contains(supplierCode);
        // 生产批号模糊匹配：ERP 里的批号格式不统一（大小写/前后缀），精确匹配会筛不到
        if (!String.IsNullOrWhiteSpace(productionBatchNo)) exp &= _.ProductionBatchNo.Contains(productionBatchNo.Trim());
        if (!String.IsNullOrWhiteSpace(disposition)) exp &= _.Disposition == disposition;
        if (dateFrom.HasValue) exp &= _.CreateTime >= dateFrom.Value;
        // DateTo 含当日：页面传的是日期，后端换算到当天 23:59:59.9999999
        if (dateTo.HasValue) exp &= _.CreateTime <= dateTo.Value.Date.AddDays(1).AddTicks(-1);
        if (!String.IsNullOrWhiteSpace(status)) exp &= _.Status == status.Trim();

        return exp;
    }

    /// <summary>对外部系统的检验结果查询（FR-09 API-04）：按 PO 行 / 检验单号 / 收货单号过滤，只读。</summary>
    /// <param name="orderNo">检验单号，精确匹配，为空不过滤</param>
    /// <param name="rcNumber">收货单号，精确匹配，为空不过滤</param>
    /// <param name="poNumber">采购订单号，精确匹配，为空不过滤</param>
    /// <param name="poLineNo">采购订单行号，为空不过滤</param>
    /// <param name="supplierCode">供应商编码，为空不过滤</param>
    /// <param name="dateFrom">创建时间起（含），为空不过滤</param>
    /// <param name="dateTo">创建时间止（含当日），为空不过滤</param>
    /// <param name="pageIndex">页码，从 1 开始</param>
    /// <param name="pageSize">每页条数</param>
    /// <param name="total">输出：筛选结果总数</param>
    /// <returns>当前页检验单列表，按创建时间倒序；无匹配时返回空列表</returns>
    /// <remarks>与 <c>Search</c> 分开实现：外部查询以 PO/RC 精确匹配为主（ERP 回查语义），
    /// 内部查询用模糊匹配；混用会让外部系统误命中相似单号。分页同 Search 保留手写 Skip/Take。</remarks>
    public static IList<InspectionOrder> SearchForIntegration(String orderNo, String rcNumber, String poNumber,
        String poLineNo, String supplierCode, DateTime? dateFrom, DateTime? dateTo,
        Int32 pageIndex, Int32 pageSize, out Int32 total)
    {
        var exp = new WhereExpression();
        if (!String.IsNullOrWhiteSpace(orderNo)) exp &= _.OrderNo == orderNo.Trim();
        if (!String.IsNullOrWhiteSpace(rcNumber)) exp &= _.RCNumber == rcNumber.Trim();
        if (!String.IsNullOrWhiteSpace(poNumber)) exp &= _.PONumber == poNumber.Trim();
        if (!String.IsNullOrWhiteSpace(poLineNo)) exp &= _.POLineNo == poLineNo.Trim();
        if (!String.IsNullOrWhiteSpace(supplierCode)) exp &= _.SupplierCode == supplierCode.Trim();
        if (dateFrom.HasValue) exp &= _.CreateTime >= dateFrom.Value;
        if (dateTo.HasValue) exp &= _.CreateTime <= dateTo.Value.Date.AddDays(1).AddTicks(-1);

        var all = FindAll(exp);
        total = all.Count;
        return all.OrderByDescending(o => o.CreateTime).Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList();
    }

    /// <summary>按收货单号批量置为已作废（FR-09 API-05 整单取消）</summary>
    /// <param name="rcNumber">收货单号</param>
    /// <returns>受影响的检验单数量（已作废的跳过，不重复计数）</returns>
    /// <remarks>已完成单据的数据永久保留，仅状态改为 Voided 并锁定，不可再编辑或出报告；
    /// 该操作不可逆，调用方须先做二次确认。InspectionOrder 无 Remark 字段，作废原因记录在 Receipt 侧。</remarks>
    public static Int32 VoidByRCNumber(String rcNumber)
    {
        if (String.IsNullOrWhiteSpace(rcNumber)) return 0;

        var orders = FindAllByRCNumber(rcNumber);
        var count = 0;
        foreach (var order in orders)
        {
            if (order.Status == "Voided") continue;

            order.Status = "Voided";
            order.IsLocked = true;
            order.Disposition = "Voided";
            order.Update();
            count++;
        }

        return count;
    }
    #endregion
}
