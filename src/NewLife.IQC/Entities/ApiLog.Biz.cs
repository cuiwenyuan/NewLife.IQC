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

public partial class ApiLog : Entity<ApiLog>
{
    #region 对象操作
    // 控制最大缓存数量，Find/FindAll查询方法在表行数小于该值时走实体缓存
    private static Int32 MaxCacheCount = 1000;

    static ApiLog()
    {
        // 累加字段，生成 Update xx Set Count=Count+1234 Where xxx
        //var df = Meta.Factory.AdditionalFields;
        //df.Add(nameof(ElapsedMs));

        // 拦截器 UserInterceptor、TimeInterceptor、IPInterceptor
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

    //    if (XTrace.Debug) XTrace.WriteLine("开始初始化ApiLog[接口调用日志(幂等与重放)]数据……");

    //    var entity = new ApiLog();
    //    entity.ApiName = "abc";
    //    entity.ExternalId = "abc";
    //    entity.RequestBody = "abc";
    //    entity.ResponseBody = "abc";
    //    entity.ElapsedMs = 0;
    //    entity.Result = "abc";
    //    entity.CallerIp = "abc";
    //    entity.CallTime = DateTime.Now;
    //    entity.Insert();

    //    if (XTrace.Debug) XTrace.WriteLine("完成初始化ApiLog[接口调用日志(幂等与重放)]数据！");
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

    // Select Count(Id) as Id,ApiName From ApiLog Where CreateTime>'2020-01-24 00:00:00' Group By ApiName Order By Id Desc limit 20
    static readonly FieldCache<ApiLog> _ApiNameCache = new(nameof(ApiName))
    {
        //Where = _.CreateTime > DateTime.Today.AddDays(-30) & Expression.Empty
    };

    /// <summary>获取接口名列表，字段缓存10分钟，分组统计数据最多的前20种，用于魔方前台下拉选择</summary>
    /// <returns></returns>
    public static IDictionary<String, String> GetApiNameList() => _ApiNameCache.FindAllName();
    #endregion

    #region 业务操作
    /// <summary>按条件分页查询接口调用日志（含重放记录）。</summary>
    /// <param name="apiName">接口名（精确）。</param>
    /// <param name="appId">调用方账号（精确）。</param>
    /// <param name="path">请求路径（模糊）。</param>
    /// <param name="result">结果：Success / Fail / Dup。</param>
    /// <param name="start">调用时间起（必填，调用方负责给默认值）。</param>
    /// <param name="end">调用时间止（必填）。</param>
    /// <param name="isReplay">是否只看重放调用；null 表示不限。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">页大小，调用方负责钳制上限。</param>
    /// <param name="total">符合条件的总行数。</param>
    /// <returns>按编号倒序的当前页记录。</returns>
    /// <remarks>
    /// 用 <c>FindAll(exp, "Id Desc", null, skip, size)</c> + <c>FindCount(exp)</c> 做**数据库侧分页**：
    /// XCode 12.3 的 <c>FindAll(exp, PageParameter, null)</c> 在临时 SQLite 隔离库里 TotalCount 恒为 0，
    /// 不能直接用；但显式 skip/size + FindCount 在 SQLite 与 SQL Server 下都正常（《12》C3 已验证）。
    /// 此前是全量取回后在内存里 Skip/Take，日志表增长后每次查询都把整张表读进内存，属真实瓶颈。
    /// </remarks>
    public static IList<ApiLog> SearchPaged(String apiName, String appId, String path, String result,
        DateTime start, DateTime end, Boolean? isReplay, Int32 pageIndex, Int32 pageSize, out Int32 total)
    {
        var exp = new WhereExpression();

        if (!apiName.IsNullOrEmpty()) exp &= _.ApiName == apiName;
        if (!appId.IsNullOrEmpty()) exp &= _.AppId == appId;
        if (!path.IsNullOrEmpty()) exp &= _.RequestPath.Contains(path.Trim());
        if (!result.IsNullOrEmpty()) exp &= _.Result == result;
        if (isReplay != null) exp &= _.IsReplay == isReplay.Value;

        // 时间区间是必填项（调用方给默认窗口），避免日志表全表扫描。
        exp &= _.CallTime >= start & _.CallTime < end;

        // 先在数据库算总数，再只取当前页；pageIndex/pageSize 由调用方钳制，越界页直接返回空
        total = (Int32)FindCount(exp, null, null, 0, 0);
        if (total == 0 || pageSize <= 0) return [];

        var skip = (pageIndex - 1) * pageSize;
        if (skip < 0 || skip >= total) return [];

        return FindAll(exp, "Id Desc", null, skip, pageSize) ?? [];
    }

    /// <summary>查询某条日志的全部重放记录（重放链）。</summary>
    /// <param name="sourceLogId">原始日志编号。</param>
    /// <returns>按编号倒序的重放记录。</returns>
    public static IList<ApiLog> FindReplays(Int64 sourceLogId)
    {
        if (sourceLogId <= 0) return new List<ApiLog>();

        return FindAll(_.SourceLogId == sourceLogId).OrderByDescending(e => e.Id).ToList();
    }
    #endregion
}
