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

public partial class InspectOrderItem : Entity<InspectOrderItem>
{
    #region 对象操作
    // 控制最大缓存数量，Find/FindAll查询方法在表行数小于该值时走实体缓存
    private static Int32 MaxCacheCount = 1000;

    static InspectOrderItem()
    {
        // 累加字段，生成 Update xx Set Count=Count+1234 Where xxx
        //var df = Meta.Factory.AdditionalFields;
        //df.Add(nameof(OrderId));

        // 拦截器 UserInterceptor、TimeInterceptor、IPInterceptor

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

        return true;
    }

    ///// <summary>首次连接数据库时初始化数据，仅用于实体类重载，用户不应该调用该方法</summary>
    //[EditorBrowsable(EditorBrowsableState.Never)]
    //protected override void InitData()
    //{
    //    // InitData一般用于当数据表没有数据时添加一些默认数据，该实体类的任何第一次数据库操作都会触发该方法，默认异步调用
    //    if (Meta.Session.Count > 0) return;

    //    if (XTrace.Debug) XTrace.WriteLine("开始初始化InspectOrderItem[检验单项(含标准快照与来源标记)]数据……");

    //    var entity = new InspectOrderItem();
    //    entity.OrderId = 0;
    //    entity.InspectItemCode = "abc";
    //    entity.ItemName = "abc";
    //    entity.Category = "abc";
    //    entity.Source = "abc";
    //    entity.Equipment = "abc";
    //    entity.StdValue = 0.0;
    //    entity.UpperLimit = 0.0;
    //    entity.LowerLimit = 0.0;
    //    entity.Unit = "abc";
    //    entity.DecimalPlaces = 0;
    //    entity.IncludeUpper = true;
    //    entity.IncludeLower = true;
    //    entity.Ac = 0;
    //    entity.IsKeyItem = true;
    //    entity.ForbidConcession = true;
    //    entity.DefaultSampleCount = 0;
    //    entity.ReferenceValue = "abc";
    //    entity.SampleCount = 0;
    //    entity.ItemResult = "abc";
    //    entity.OrderNo = 0;
    //    entity.Insert();

    //    if (XTrace.Debug) XTrace.WriteLine("完成初始化InspectOrderItem[检验单项(含标准快照与来源标记)]数据！");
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

    // Select Count(Id) as Id,Category From InspectOrderItem Where CreateTime>'2020-01-24 00:00:00' Group By Category Order By Id Desc limit 20
    //static readonly FieldCache<InspectOrderItem> _CategoryCache = new(nameof(Category))
    //{
    //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    //};

    ///// <summary>获取类别列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    ///// <returns></returns>
    //public static IDictionary<String, String> GetCategoryList() => _CategoryCache.FindAllName();
    #endregion

    #region 业务操作

    /// <summary>按检验单号与检验项名称查找检验项</summary>
    /// <param name="orderId">检验单编号</param>
    /// <param name="itemName">检验项名称</param>
    /// <returns>检验项，不存在时返回 null</returns>
    public static InspectOrderItem FindByOrderIDAndItemName(Int32 orderId, String itemName)
        => Find(_.OrderId == orderId & _.ItemName == itemName);

    /// <summary>按检验单号与检验项名称查找全部同 name 项，用于照片列表按项过滤</summary>
    /// <param name="orderId">检验单编号</param>
    /// <param name="itemName">检验项名称</param>
    /// <returns>检验项列表，无匹配时返回空列表</returns>
    public static IList<InspectOrderItem> FindAllByOrderIDAndItemName(Int32 orderId, String itemName)
        => FindAll(_.OrderId == orderId & _.ItemName == itemName);

    /// <summary>查找禁止让步且判定不合格的强制项，用于让步接收校验</summary>
    /// <param name="orderId">检验单编号</param>
    /// <param name="failResult">不合格结论常量</param>
    /// <returns>强制不合格项列表，无匹配时返回空列表</returns>
    public static IList<InspectOrderItem> FindAllForbiddenConcessionFails(Int32 orderId, String failResult)
        => FindAll(_.OrderId == orderId & _.ItemResult == failResult & _.ForbidConcession == true);
    #endregion
}
