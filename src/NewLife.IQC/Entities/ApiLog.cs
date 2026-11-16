using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.Serialization;
using System.Web.Script.Serialization;
using System.Xml.Serialization;
using NewLife;
using NewLife.Data;
using XCode;
using XCode.Cache;
using XCode.Configuration;
using XCode.DataAccessLayer;

namespace NewLife.IQC.Entities;

/// <summary>接口调用日志(幂等与重放)</summary>
[Serializable]
[DataObject]
[Description("接口调用日志(幂等与重放)")]
[BindIndex("IX_ApiLog_ApiName_ExternalId", false, "ApiName,ExternalId")]
[BindIndex("IX_ApiLog_CallTime", false, "CallTime")]
[BindTable("ApiLog", Description = "接口调用日志(幂等与重放)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ApiLog
{
    #region 属性
    private Int64 _ID;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("ID", "编号", "")]
    public Int64 ID { get => _ID; set { if (OnPropertyChanging("ID", value)) { _ID = value; OnPropertyChanged("ID"); } } }

    private String _ApiName;
    /// <summary>接口名</summary>
    [DisplayName("接口名")]
    [Description("接口名")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ApiName", "接口名", "")]
    public String ApiName { get => _ApiName; set { if (OnPropertyChanging("ApiName", value)) { _ApiName = value; OnPropertyChanged("ApiName"); } } }

    private String _ExternalId;
    /// <summary>外部单据标识</summary>
    [DisplayName("外部单据标识")]
    [Description("外部单据标识")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ExternalId", "外部单据标识", "")]
    public String ExternalId { get => _ExternalId; set { if (OnPropertyChanging("ExternalId", value)) { _ExternalId = value; OnPropertyChanged("ExternalId"); } } }

    private String _RequestBody;
    /// <summary>入参</summary>
    [DisplayName("入参")]
    [Description("入参")]
    [DataObjectField(false, false, true, 2000)]
    [BindColumn("RequestBody", "入参", "")]
    public String RequestBody { get => _RequestBody; set { if (OnPropertyChanging("RequestBody", value)) { _RequestBody = value; OnPropertyChanged("RequestBody"); } } }

    private String _ResponseBody;
    /// <summary>出参</summary>
    [DisplayName("出参")]
    [Description("出参")]
    [DataObjectField(false, false, true, 2000)]
    [BindColumn("ResponseBody", "出参", "")]
    public String ResponseBody { get => _ResponseBody; set { if (OnPropertyChanging("ResponseBody", value)) { _ResponseBody = value; OnPropertyChanged("ResponseBody"); } } }

    private Int32 _ElapsedMs;
    /// <summary>耗时(ms)</summary>
    [DisplayName("耗时(ms)")]
    [Description("耗时(ms)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ElapsedMs", "耗时(ms)", "")]
    public Int32 ElapsedMs { get => _ElapsedMs; set { if (OnPropertyChanging("ElapsedMs", value)) { _ElapsedMs = value; OnPropertyChanged("ElapsedMs"); } } }

    private String _Result;
    /// <summary>结果：Success/Fail/Dup</summary>
    [DisplayName("结果")]
    [Description("结果：Success/Fail/Dup")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Result", "结果：Success/Fail/Dup", "")]
    public String Result { get => _Result; set { if (OnPropertyChanging("Result", value)) { _Result = value; OnPropertyChanged("Result"); } } }

    private String _CallerIp;
    /// <summary>调用方IP</summary>
    [DisplayName("调用方IP")]
    [Description("调用方IP")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("CallerIp", "调用方IP", "")]
    public String CallerIp { get => _CallerIp; set { if (OnPropertyChanging("CallerIp", value)) { _CallerIp = value; OnPropertyChanged("CallerIp"); } } }

    private DateTime _CallTime;
    /// <summary>调用时间</summary>
    [DisplayName("调用时间")]
    [Description("调用时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("CallTime", "调用时间", "")]
    public DateTime CallTime { get => _CallTime; set { if (OnPropertyChanging("CallTime", value)) { _CallTime = value; OnPropertyChanged("CallTime"); } } }
    #endregion

    #region 获取/设置 字段值
    /// <summary>获取/设置 字段值</summary>
    /// <param name="name">字段名</param>
    /// <returns></returns>
    public override Object this[String name]
    {
        get => name switch
        {
            "ID" => _ID,
            "ApiName" => _ApiName,
            "ExternalId" => _ExternalId,
            "RequestBody" => _RequestBody,
            "ResponseBody" => _ResponseBody,
            "ElapsedMs" => _ElapsedMs,
            "Result" => _Result,
            "CallerIp" => _CallerIp,
            "CallTime" => _CallTime,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToLong(); break;
                case "ApiName": _ApiName = Convert.ToString(value); break;
                case "ExternalId": _ExternalId = Convert.ToString(value); break;
                case "RequestBody": _RequestBody = Convert.ToString(value); break;
                case "ResponseBody": _ResponseBody = Convert.ToString(value); break;
                case "ElapsedMs": _ElapsedMs = value.ToInt(); break;
                case "Result": _Result = Convert.ToString(value); break;
                case "CallerIp": _CallerIp = Convert.ToString(value); break;
                case "CallTime": _CallTime = value.ToDateTime(); break;
                default: base[name] = value; break;
            }
        }
    }
    #endregion

    #region 关联映射
    #endregion

    #region 扩展查询
    /// <summary>根据编号查找</summary>
    /// <param name="id">编号</param>
    /// <returns>实体对象</returns>
    public static ApiLog FindByID(Int64 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据接口名、外部单据标识查找</summary>
    /// <param name="apiName">接口名</param>
    /// <param name="externalId">外部单据标识</param>
    /// <returns>实体列表</returns>
    public static IList<ApiLog> FindAllByApiNameAndExternalId(String apiName, String externalId)
    {
        if (apiName.IsNullOrEmpty()) return [];
        if (externalId.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ApiName.EqualIgnoreCase(apiName) && e.ExternalId.EqualIgnoreCase(externalId));

        return FindAll(_.ApiName == apiName & _.ExternalId == externalId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="apiName">接口名</param>
    /// <param name="externalId">外部单据标识</param>
    /// <param name="start">调用时间开始</param>
    /// <param name="end">调用时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ApiLog> Search(String apiName, String externalId, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!apiName.IsNullOrEmpty()) exp &= _.ApiName == apiName;
        if (!externalId.IsNullOrEmpty()) exp &= _.ExternalId == externalId;
        exp &= _.CallTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得接口调用日志(幂等与重放)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>接口名</summary>
        public static readonly Field ApiName = FindByName("ApiName");

        /// <summary>外部单据标识</summary>
        public static readonly Field ExternalId = FindByName("ExternalId");

        /// <summary>入参</summary>
        public static readonly Field RequestBody = FindByName("RequestBody");

        /// <summary>出参</summary>
        public static readonly Field ResponseBody = FindByName("ResponseBody");

        /// <summary>耗时(ms)</summary>
        public static readonly Field ElapsedMs = FindByName("ElapsedMs");

        /// <summary>结果：Success/Fail/Dup</summary>
        public static readonly Field Result = FindByName("Result");

        /// <summary>调用方IP</summary>
        public static readonly Field CallerIp = FindByName("CallerIp");

        /// <summary>调用时间</summary>
        public static readonly Field CallTime = FindByName("CallTime");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得接口调用日志(幂等与重放)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>接口名</summary>
        public const String ApiName = "ApiName";

        /// <summary>外部单据标识</summary>
        public const String ExternalId = "ExternalId";

        /// <summary>入参</summary>
        public const String RequestBody = "RequestBody";

        /// <summary>出参</summary>
        public const String ResponseBody = "ResponseBody";

        /// <summary>耗时(ms)</summary>
        public const String ElapsedMs = "ElapsedMs";

        /// <summary>结果：Success/Fail/Dup</summary>
        public const String Result = "Result";

        /// <summary>调用方IP</summary>
        public const String CallerIp = "CallerIp";

        /// <summary>调用时间</summary>
        public const String CallTime = "CallTime";
    }
    #endregion
}
