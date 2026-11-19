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

        // 拦截器 UserInterceptor、TimeInterceptor、IPInterceptor
        Meta.Interceptors.Add<TimeInterceptor>();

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

    // Select Count(ID) as ID,ItemCode From InspectPlan Where CreateTime>'2020-01-24 00:00:00' Group By ItemCode Order By ID Desc limit 20
    static readonly FieldCache<InspectPlan> _ItemCodeCache = new(nameof(ItemCode))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取物料编码列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetItemCodeList() => _ItemCodeCache.FindAllName();
    #endregion

    #region 业务操作

    /// <summary>按料号查找其默认检验方案（方案版本由料号锁定）</summary>
    /// <param name="itemCode">料号（物料编码）</param>
    /// <returns>已发布的检验方案；料号未配置默认方案、或该方案未发布/已停用时返回 null</returns>
    /// <remarks>
    /// 2026-11-19 起方案改为「模板库」：一个方案可服务多个料号，绑定关系由 <see cref="ItemMaster.DefaultPlanID"/> 表达，
    /// 不再从方案的 <c>ItemCode</c> 反查。锁 <c>PlanID</c> 而非 <c>PlanCode</c> 是刻意选择——方案升级是受控动作，
    /// 不会因为改一处模板就全厂静默换标准；升级时把相关料号的 <c>DefaultPlanID</c> 批量指向新版本即可。
    /// <para>Controller（方案查询）与 ReceiptService（收货建单）共用此查询，避免同源逻辑散落两处。</para>
    /// </remarks>
    public static InspectPlan FindDefaultPublished(String itemCode)
    {
        if (String.IsNullOrEmpty(itemCode)) return null;

        var planId = ItemMaster.FindByItemCode(itemCode)?.DefaultPlanID ?? 0;
        if (planId <= 0) return null;

        // 方案可能被停用或退回草稿，此时按「未配置」处理，由调用方给出明确提示
        return Find(_.ID == planId & _.Status == "Published" & _.Enable == true);
    }
    #endregion
}
