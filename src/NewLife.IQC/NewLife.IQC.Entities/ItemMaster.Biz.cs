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

public partial class ItemMaster : Entity<ItemMaster>
{
    #region 对象操作
    // 控制最大缓存数量，Find/FindAll查询方法在表行数小于该值时走实体缓存
    private static Int32 MaxCacheCount = 1000;

    static ItemMaster()
    {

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

        // 这里验证参数范围，建议抛出参数异常，指定参数名，前端用户界面可以捕获参数异常并聚焦到对应的参数输入框
        if (ItemName.IsNullOrEmpty()) throw new ArgumentNullException(nameof(ItemName), "物料名称不能为空！");

        // 建议先调用基类方法，基类方法会做一些统一处理
        if (!base.Valid(method)) return false;

        // 在新插入数据或者修改了指定字段时进行修正
        //if (method == DataMethod.Insert && !Dirtys[nameof(CreateTime)]) CreateTime = DateTime.Now;
        //if (!Dirtys[nameof(UpdateTime)]) UpdateTime = DateTime.Now;

        return true;
    }

    ///// <summary>首次连接数据库时初始化数据，仅用于实体类重载，用户不应该调用该方法</summary>
    //[EditorBrowsable(EditorBrowsableState.Never)]
    //protected override void InitData()
    //{
    //    // InitData一般用于当数据表没有数据时添加一些默认数据，该实体类的任何第一次数据库操作都会触发该方法，默认异步调用
    //    if (Meta.Session.Count > 0) return;

    //    if (XTrace.Debug) XTrace.WriteLine("开始初始化ItemMaster[物料主数据]数据……");

    //    var entity = new ItemMaster();
    //    entity.ItemCode = "abc";
    //    entity.ItemName = "abc";
    //    entity.Specification = "abc";
    //    entity.Unit = "abc";
    //    entity.DefaultSupplierCode = "abc";
    //    entity.Enable = true;
    //    entity.Insert();

    //    if (XTrace.Debug) XTrace.WriteLine("完成初始化ItemMaster[物料主数据]数据！");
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
    /// <summary>产品族Id（0=未归属</summary>
    [XmlIgnore, IgnoreDataMember, ScriptIgnore]
    public ProductFamily ProductFamily => Extends.Get(nameof(ProductFamily), k => ProductFamily.FindById(ProductFamilyId));

    /// <summary>规格族Id（0=未归属</summary>
    [XmlIgnore, IgnoreDataMember, ScriptIgnore]
    public SpecFamily SpecFamily => Extends.Get(nameof(SpecFamily), k => SpecFamily.FindById(SpecFamilyId));
    #endregion

    #region 高级查询

    // Select Count(Id) as Id,ItemName From ItemMaster Where CreateTime>'2020-01-24 00:00:00' Group By ItemName Order By Id Desc limit 20
    static readonly FieldCache<ItemMaster> _ItemNameCache = new(nameof(ItemName))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取物料名称列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetItemNameList() => _ItemNameCache.FindAllName();
    #endregion

    #region 业务操作

    /// <summary>查找全部启用物料，按编码升序</summary>
    /// <returns>启用物料列表，无匹配时返回空列表</returns>
    public static IList<ItemMaster> FindAllActive()
        => FindAll(_.Enable == true).OrderBy(m => m.ItemCode).ToList();

    /// <summary>查询启用物料，并按编码/名称关键字过滤（大小写不敏感）</summary>
    /// <param name="keyword">关键字，为空或空白时不过滤</param>
    /// <returns>按物料编码升序排列的启用物料列表，无匹配时返回空列表</returns>
    /// <remarks>过滤逻辑收敛于实体 Biz 层，Controller 不拼查询条件（NewLife.Skills 分层约定）。</remarks>
    public static IList<ItemMaster> FindAllActiveByKeyword(String keyword)
    {
        var list = FindAllActive().ToList();
        if (!String.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            list = list.Where(m =>
                (m.ItemCode ?? String.Empty).Contains(key, StringComparison.OrdinalIgnoreCase) ||
                (m.ItemName ?? String.Empty).Contains(key, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        list.Sort((a, b) => String.Compare(a.ItemCode, b.ItemCode, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    /// <summary>查询待归族的物料：有 LN 物料组编码且产品族空缺（Doc/26 P1「重算归族」）</summary>
    /// <returns>物料列表（ItemGroup 已填、ProductFamilyId=0），无匹配时返回空列表</returns>
    /// <remarks>
    /// 归族语义见 <see cref="NewLife.IQC.Services.MasterDataSyncService.RecalculateItemFamilies"/>：
    /// 只填空缺、不覆盖人工。条件收敛在本实体层，应用层调方法不拼字段句柄（查询条件约定 v2）。
    /// </remarks>
    public static IList<ItemMaster> FindAllPendingFamilyRecalc()
        => FindAll(_.ItemGroup != "" & _.ProductFamilyId == 0);
    #endregion
}