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

public partial class InspectPlan : Entity<InspectPlan>
{
    #region 对象操作
    // 控制最大缓存数量，Find/FindAll查询方法在表行数小于该值时走实体缓存
    private static Int32 MaxCacheCount = 1000;

    static InspectPlan()
    {
        // 累加字段，生成 Update xx Set Count=Count+1234 Where xxx
        //var df = Meta.Factory.AdditionalFields;
        //df.Add(nameof(Version));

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

        // 方案已改为模板库（2026-11-19）：ItemCode 降级为「来源料号」，可空，不再参与匹配，故此处不再强制校验

        // 建议先调用基类方法，基类方法会做一些统一处理
        if (!base.Valid(method)) return false;

        // 在新插入数据或者修改了指定字段时进行修正
        //if (method == DataMethod.Insert && !Dirtys[nameof(CreateTime)]) CreateTime = DateTime.Now;

        // 检查唯一索引
        // CheckExist(method == DataMethod.Insert, nameof(ItemCode), nameof(Version));

        return true;
    }

    ///// <summary>首次连接数据库时初始化数据，仅用于实体类重载，用户不应该调用该方法</summary>
    //[EditorBrowsable(EditorBrowsableState.Never)]
    //protected override void InitData()
    //{
    //    // InitData一般用于当数据表没有数据时添加一些默认数据，该实体类的任何第一次数据库操作都会触发该方法，默认异步调用
    //    if (Meta.Session.Count > 0) return;

    //    if (XTrace.Debug) XTrace.WriteLine("开始初始化InspectPlan[物料检验方案(带版本]数据……");

    //    var entity = new InspectPlan();
    //    entity.PlanCode = "abc";
    //    entity.ItemCode = "abc";
    //    entity.Version = 0;
    //    entity.Status = "abc";
    //    entity.IsDefault = true;
    //    entity.Publisher = "abc";
    //    entity.Insert();

    //    if (XTrace.Debug) XTrace.WriteLine("完成初始化InspectPlan[物料检验方案(带版本]数据！");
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

    // Select Count(Id) as Id,ItemCode From InspectPlan Where CreateTime>'2020-01-24 00:00:00' Group By ItemCode Order By Id Desc limit 20
    static readonly FieldCache<InspectPlan> _ItemCodeCache = new(nameof(ItemCode))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取物料编码列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetItemCodeList() => _ItemCodeCache.FindAllName();
    #endregion

    #region 业务操作

    #region 分类模板解析（2026-11-25，Doc/13）
    /// <summary>草稿状态：不可被任何指针引用。</summary>
    public const String StatusDraft = "Draft";

    /// <summary>已发布状态：可被新绑定引用。</summary>
    public const String StatusPublished = "Published";

    /// <summary>已冻结状态（历史版本）：不可新绑定，但既有指针仍可继续解析。</summary>
    public const String StatusFreezed = "Freezed";

    /// <summary>判断方案版本能否被既有指针解析（<c>Published</c> 与 <c>Freezed</c> 均可，<c>Draft</c> 不可）。</summary>
    /// <param name="status">方案状态原文。</param>
    /// <returns>可解析返回 true。</returns>
    /// <remarks>
    /// 「可解析」与「可新绑定」是两条不同口径：发布新版本时旧版本会被自动 <c>Freezed</c>，
    /// 若解析也只认 <c>Published</c>，则所有指向旧版本的料号/分类会在换版瞬间集体失效（2026-12-08 定调放宽）。
    /// 新绑定仍要求 <c>Published</c>，见 <c>PlanBindingService.Bind</c>。
    /// </remarks>
    public static Boolean IsReferable(String status) => status == StatusPublished || status == StatusFreezed;

    /// <summary>外观模板类别。</summary>
    public const String CategoryVisual = "Visual";

    /// <summary>功能模板类别。</summary>
    public const String CategoryFunction = "Function";

    /// <summary>测量模板类别。</summary>
    public const String CategoryDimension = "Dimension";

    /// <summary>按料号与类别解析实际生效的模板 Id（料号例外 &gt; 产品分类默认 &gt; 0 = 该类不检）。</summary>
    /// <param name="item">物料主数据。</param>
    /// <param name="category">模板类别，见 <see cref="CategoryVisual"/> 等常量。</param>
    /// <returns>方案版本行 Id；0 表示该类不检。</returns>
    /// <remarks>纯解析，不校验发布状态与类别匹配——校验由服务层统一做，确保错误信息能指明「哪一类、哪个分类」。</remarks>
    public static Int32 ResolvePlanId(ItemMaster item, String category)
    {
        if (item == null) return 0;

        var categoryEntity = item.CategoryId > 0 ? ItemCategory.FindById(item.CategoryId) : null;
        if (category == CategoryVisual)
        {
            if (item.DefaultVisualPlanId > 0) return item.DefaultVisualPlanId;
            return categoryEntity?.DefaultVisualPlanId ?? 0;
        }
        if (category == CategoryFunction)
        {
            if (item.DefaultFunctionPlanId > 0) return item.DefaultFunctionPlanId;
            return categoryEntity?.DefaultFunctionPlanId ?? 0;
        }
        if (category == CategoryDimension)
        {
            if (item.DefaultDimensionPlanId > 0) return item.DefaultDimensionPlanId;
            return categoryEntity?.DefaultDimensionPlanId ?? 0;
        }

        return 0;
    }

    /// <summary>兼容入口：取料号三槽位中第一个可用的模板（外观 → 测量 → 功能）。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>第一个可用模板；三类均未配置或不可用时返回 null。</returns>
    /// <remarks>保留旧方法名仅为兼容既有调用与测试；新代码应使用 <c>PlanResolveService.FindEffectivePlans</c> 获取完整结果。</remarks>
    public static InspectPlan FindDefaultPublished(String itemCode)
    {
        var item = ItemMaster.FindByItemCode(itemCode);
        if (item == null) return null;

        return FindEffectivePlan(item, CategoryVisual)
            ?? FindEffectivePlan(item, CategoryDimension)
            ?? FindEffectivePlan(item, CategoryFunction);
    }

    /// <summary>按料号与类别取可用的模板；未配置或不可用返回 null。</summary>
    /// <param name="item">物料主数据。</param>
    /// <param name="category">模板类别。</param>
    /// <returns>可用的对应类别方案，或 null。</returns>
    /// <remarks>「可用」= 已发布或已冻结（历史版本）且启用；草稿不参与。新绑定仍只认已发布版本。</remarks>
    public static InspectPlan FindEffectivePlan(ItemMaster item, String category)
    {
        var id = ResolvePlanId(item, category);
        if (id <= 0) return null;

        var plan = Find(_.Id == id & _.Category == category);
        return plan != null && plan.Enable && IsReferable(plan.Status) ? plan : null;
    }
    #endregion
    #endregion
}
