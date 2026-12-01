#nullable disable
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
[BindIndex("IX_IQC_ApiLog_ApiName_ExternalId", false, "ApiName,ExternalId")]
[BindIndex("IX_IQC_ApiLog_CallTime", false, "CallTime")]
[BindIndex("IX_IQC_ApiLog_SourceLogId", false, "SourceLogId")]
[BindTable("IQC_ApiLog", Description = "接口调用日志(幂等与重放)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ApiLog
{
    #region 属性
    private Int64 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int64 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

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

    private String _RequestPath;
    /// <summary>请求路径(含查询串)</summary>
    [DisplayName("请求路径(含查询串)")]
    [Description("请求路径(含查询串)")]
    [DataObjectField(false, false, true, 300)]
    [BindColumn("RequestPath", "请求路径(含查询串)", "")]
    public String RequestPath { get => _RequestPath; set { if (OnPropertyChanging("RequestPath", value)) { _RequestPath = value; OnPropertyChanged("RequestPath"); } } }

    private String _HttpMethod;
    /// <summary>HTTP方法</summary>
    [DisplayName("HTTP方法")]
    [Description("HTTP方法")]
    [DataObjectField(false, false, true, 10)]
    [BindColumn("HttpMethod", "HTTP方法", "")]
    public String HttpMethod { get => _HttpMethod; set { if (OnPropertyChanging("HttpMethod", value)) { _HttpMethod = value; OnPropertyChanged("HttpMethod"); } } }

    private String _AppId;
    /// <summary>调用方账号</summary>
    [DisplayName("调用方账号")]
    [Description("调用方账号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("AppId", "调用方账号", "")]
    public String AppId { get => _AppId; set { if (OnPropertyChanging("AppId", value)) { _AppId = value; OnPropertyChanged("AppId"); } } }

    private Int32 _StatusCode;
    /// <summary>响应状态码</summary>
    [DisplayName("响应状态码")]
    [Description("响应状态码")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("StatusCode", "响应状态码", "")]
    public Int32 StatusCode { get => _StatusCode; set { if (OnPropertyChanging("StatusCode", value)) { _StatusCode = value; OnPropertyChanged("StatusCode"); } } }

    private Boolean _IsReplay;
    /// <summary>是否重放调用</summary>
    [DisplayName("是否重放调用")]
    [Description("是否重放调用")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsReplay", "是否重放调用", "")]
    public Boolean IsReplay { get => _IsReplay; set { if (OnPropertyChanging("IsReplay", value)) { _IsReplay = value; OnPropertyChanged("IsReplay"); } } }

    private Int64 _SourceLogId;
    /// <summary>重放源日志编号，0表示原始调用</summary>
    [DisplayName("重放源日志编号")]
    [Description("重放源日志编号，0表示原始调用")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SourceLogId", "重放源日志编号，0表示原始调用", "")]
    public Int64 SourceLogId { get => _SourceLogId; set { if (OnPropertyChanging("SourceLogId", value)) { _SourceLogId = value; OnPropertyChanged("SourceLogId"); } } }

    private String _Operator;
    /// <summary>重放操作人</summary>
    [DisplayName("重放操作人")]
    [Description("重放操作人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Operator", "重放操作人", "")]
    public String Operator { get => _Operator; set { if (OnPropertyChanging("Operator", value)) { _Operator = value; OnPropertyChanged("Operator"); } } }

    private String _ReplayPayload;
    /// <summary>完整入参原文(仅用于重放)</summary>
    [DisplayName("完整入参原文(仅用于重放)")]
    [Description("完整入参原文(仅用于重放)")]
    [DataObjectField(false, false, true, -1)]
    [BindColumn("ReplayPayload", "完整入参原文(仅用于重放)", "")]
    public String ReplayPayload { get => _ReplayPayload; set { if (OnPropertyChanging("ReplayPayload", value)) { _ReplayPayload = value; OnPropertyChanged("ReplayPayload"); } } }

    private Boolean _Enable;
    /// <summary>是否启用</summary>
    [DisplayName("是否启用")]
    [Description("是否启用")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("Enable", "是否启用", "", DefaultValue = "1")]
    public Boolean Enable { get => _Enable; set { if (OnPropertyChanging("Enable", value)) { _Enable = value; OnPropertyChanged("Enable"); } } }

    private Int64 _SortCode;
    /// <summary>排序编号</summary>
    [DisplayName("排序编号")]
    [Description("排序编号")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SortCode", "排序编号", "", DefaultValue = "0")]
    public Int64 SortCode { get => _SortCode; set { if (OnPropertyChanging("SortCode", value)) { _SortCode = value; OnPropertyChanged("SortCode"); } } }

    private Byte _Deleted;
    /// <summary>是否删除</summary>
    [DisplayName("是否删除")]
    [Description("是否删除")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("Deleted", "是否删除", "", DefaultValue = "0")]
    public Byte Deleted { get => _Deleted; set { if (OnPropertyChanging("Deleted", value)) { _Deleted = value; OnPropertyChanged("Deleted"); } } }

    private Byte _Enabled;
    /// <summary>是否启用（独立于Enable）</summary>
    [DisplayName("是否启用（独立于Enable）")]
    [Description("是否启用（独立于Enable）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("Enabled", "是否启用（独立于Enable）", "", DefaultValue = "1")]
    public Byte Enabled { get => _Enabled; set { if (OnPropertyChanging("Enabled", value)) { _Enabled = value; OnPropertyChanged("Enabled"); } } }

    private Int32 _CreateUserId;
    /// <summary>创建人编码(0=系统/接口)</summary>
    [DisplayName("创建人编码(0=系统_接口)")]
    [Description("创建人编码(0=系统/接口)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("CreateUserId", "创建人编码(0=系统/接口)", "")]
    public Int32 CreateUserId { get => _CreateUserId; set { if (OnPropertyChanging("CreateUserId", value)) { _CreateUserId = value; OnPropertyChanged("CreateUserId"); } } }

    private String _CreateUserName;
    /// <summary>创建人名称</summary>
    [DisplayName("创建人名称")]
    [Description("创建人名称")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("CreateUserName", "创建人名称", "", DefaultValue = "'system'")]
    public String CreateUserName { get => _CreateUserName; set { if (OnPropertyChanging("CreateUserName", value)) { _CreateUserName = value; OnPropertyChanged("CreateUserName"); } } }

    private DateTime _CreateTime;
    /// <summary>创建时间</summary>
    [DisplayName("创建时间")]
    [Description("创建时间")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("CreateTime", "创建时间", "")]
    public DateTime CreateTime { get => _CreateTime; set { if (OnPropertyChanging("CreateTime", value)) { _CreateTime = value; OnPropertyChanged("CreateTime"); } } }

    private String _CreateIP;
    /// <summary>创建IP</summary>
    [DisplayName("创建IP")]
    [Description("创建IP")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("CreateIP", "创建IP", "")]
    public String CreateIP { get => _CreateIP; set { if (OnPropertyChanging("CreateIP", value)) { _CreateIP = value; OnPropertyChanged("CreateIP"); } } }

    private Int32 _UpdateUserId;
    /// <summary>最后更新人编码(0=系统/接口)</summary>
    [DisplayName("最后更新人编码(0=系统_接口)")]
    [Description("最后更新人编码(0=系统/接口)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("UpdateUserId", "最后更新人编码(0=系统/接口)", "")]
    public Int32 UpdateUserId { get => _UpdateUserId; set { if (OnPropertyChanging("UpdateUserId", value)) { _UpdateUserId = value; OnPropertyChanged("UpdateUserId"); } } }

    private String _UpdateUserName;
    /// <summary>最后更新人名称</summary>
    [DisplayName("最后更新人名称")]
    [Description("最后更新人名称")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("UpdateUserName", "最后更新人名称", "", DefaultValue = "'system'")]
    public String UpdateUserName { get => _UpdateUserName; set { if (OnPropertyChanging("UpdateUserName", value)) { _UpdateUserName = value; OnPropertyChanged("UpdateUserName"); } } }

    private DateTime _UpdateTime;
    /// <summary>最后更新时间</summary>
    [DisplayName("最后更新时间")]
    [Description("最后更新时间")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("UpdateTime", "最后更新时间", "")]
    public DateTime UpdateTime { get => _UpdateTime; set { if (OnPropertyChanging("UpdateTime", value)) { _UpdateTime = value; OnPropertyChanged("UpdateTime"); } } }

    private String _UpdateIP;
    /// <summary>最后更新IP</summary>
    [DisplayName("最后更新IP")]
    [Description("最后更新IP")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("UpdateIP", "最后更新IP", "")]
    public String UpdateIP { get => _UpdateIP; set { if (OnPropertyChanging("UpdateIP", value)) { _UpdateIP = value; OnPropertyChanged("UpdateIP"); } } }
    #endregion

    #region 获取/设置 字段值
    /// <summary>获取/设置 字段值</summary>
    /// <param name="name">字段名</param>
    /// <returns></returns>
    public override Object this[String name]
    {
        get => name switch
        {
            "Id" => _Id,
            "ApiName" => _ApiName,
            "ExternalId" => _ExternalId,
            "RequestBody" => _RequestBody,
            "ResponseBody" => _ResponseBody,
            "ElapsedMs" => _ElapsedMs,
            "Result" => _Result,
            "CallerIp" => _CallerIp,
            "CallTime" => _CallTime,
            "RequestPath" => _RequestPath,
            "HttpMethod" => _HttpMethod,
            "AppId" => _AppId,
            "StatusCode" => _StatusCode,
            "IsReplay" => _IsReplay,
            "SourceLogId" => _SourceLogId,
            "Operator" => _Operator,
            "ReplayPayload" => _ReplayPayload,
            "Enable" => _Enable,
            "SortCode" => _SortCode,
            "Deleted" => _Deleted,
            "Enabled" => _Enabled,
            "CreateUserId" => _CreateUserId,
            "CreateUserName" => _CreateUserName,
            "CreateTime" => _CreateTime,
            "CreateIP" => _CreateIP,
            "UpdateUserId" => _UpdateUserId,
            "UpdateUserName" => _UpdateUserName,
            "UpdateTime" => _UpdateTime,
            "UpdateIP" => _UpdateIP,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "Id": _Id = value.ToLong(); break;
                case "ApiName": _ApiName = value?.ToString() ?? ""; break;
                case "ExternalId": _ExternalId = value?.ToString() ?? ""; break;
                case "RequestBody": _RequestBody = value?.ToString() ?? ""; break;
                case "ResponseBody": _ResponseBody = value?.ToString() ?? ""; break;
                case "ElapsedMs": _ElapsedMs = value.ToInt(); break;
                case "Result": _Result = value?.ToString() ?? ""; break;
                case "CallerIp": _CallerIp = value?.ToString() ?? ""; break;
                case "CallTime": _CallTime = value.ToDateTime(); break;
                case "RequestPath": _RequestPath = value?.ToString() ?? ""; break;
                case "HttpMethod": _HttpMethod = value?.ToString() ?? ""; break;
                case "AppId": _AppId = value?.ToString() ?? ""; break;
                case "StatusCode": _StatusCode = value.ToInt(); break;
                case "IsReplay": _IsReplay = value.ToBoolean(); break;
                case "SourceLogId": _SourceLogId = value.ToLong(); break;
                case "Operator": _Operator = value?.ToString() ?? ""; break;
                case "ReplayPayload": _ReplayPayload = value?.ToString() ?? ""; break;
                case "Enable": _Enable = value.ToBoolean(); break;
                case "SortCode": _SortCode = value.ToLong(); break;
                case "Deleted": _Deleted = Convert.ToByte(value); break;
                case "Enabled": _Enabled = Convert.ToByte(value); break;
                case "CreateUserId": _CreateUserId = value.ToInt(); break;
                case "CreateUserName": _CreateUserName = value?.ToString() ?? ""; break;
                case "CreateTime": _CreateTime = value.ToDateTime(); break;
                case "CreateIP": _CreateIP = value?.ToString() ?? ""; break;
                case "UpdateUserId": _UpdateUserId = value.ToInt(); break;
                case "UpdateUserName": _UpdateUserName = value?.ToString() ?? ""; break;
                case "UpdateTime": _UpdateTime = value.ToDateTime(); break;
                case "UpdateIP": _UpdateIP = value?.ToString() ?? ""; break;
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
    public static ApiLog FindById(Int64 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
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

    /// <summary>根据重放源日志编号查找</summary>
    /// <param name="sourceLogId">重放源日志编号</param>
    /// <returns>实体列表</returns>
    public static IList<ApiLog> FindAllBySourceLogId(Int64 sourceLogId)
    {
        if (sourceLogId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.SourceLogId == sourceLogId);

        return FindAll(_.SourceLogId == sourceLogId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="apiName">接口名</param>
    /// <param name="externalId">外部单据标识</param>
    /// <param name="sourceLogId">重放源日志编号，0表示原始调用</param>
    /// <param name="isReplay">是否重放调用</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">调用时间开始</param>
    /// <param name="end">调用时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ApiLog> Search(String apiName, String externalId, Int64 sourceLogId, Boolean? isReplay, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!apiName.IsNullOrEmpty()) exp &= _.ApiName == apiName;
        if (!externalId.IsNullOrEmpty()) exp &= _.ExternalId == externalId;
        if (sourceLogId >= 0) exp &= _.SourceLogId == sourceLogId;
        if (isReplay != null) exp &= _.IsReplay == isReplay;
        if (enable != null) exp &= _.Enable == enable;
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
        public static readonly Field Id = FindByName("Id");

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

        /// <summary>请求路径(含查询串)</summary>
        public static readonly Field RequestPath = FindByName("RequestPath");

        /// <summary>HTTP方法</summary>
        public static readonly Field HttpMethod = FindByName("HttpMethod");

        /// <summary>调用方账号</summary>
        public static readonly Field AppId = FindByName("AppId");

        /// <summary>响应状态码</summary>
        public static readonly Field StatusCode = FindByName("StatusCode");

        /// <summary>是否重放调用</summary>
        public static readonly Field IsReplay = FindByName("IsReplay");

        /// <summary>重放源日志编号，0表示原始调用</summary>
        public static readonly Field SourceLogId = FindByName("SourceLogId");

        /// <summary>重放操作人</summary>
        public static readonly Field Operator = FindByName("Operator");

        /// <summary>完整入参原文(仅用于重放)</summary>
        public static readonly Field ReplayPayload = FindByName("ReplayPayload");

        /// <summary>是否启用</summary>
        public static readonly Field Enable = FindByName("Enable");

        /// <summary>排序编号</summary>
        public static readonly Field SortCode = FindByName("SortCode");

        /// <summary>是否删除</summary>
        public static readonly Field Deleted = FindByName("Deleted");

        /// <summary>是否启用（独立于Enable）</summary>
        public static readonly Field Enabled = FindByName("Enabled");

        /// <summary>创建人编码(0=系统/接口)</summary>
        public static readonly Field CreateUserId = FindByName("CreateUserId");

        /// <summary>创建人名称</summary>
        public static readonly Field CreateUserName = FindByName("CreateUserName");

        /// <summary>创建时间</summary>
        public static readonly Field CreateTime = FindByName("CreateTime");

        /// <summary>创建IP</summary>
        public static readonly Field CreateIP = FindByName("CreateIP");

        /// <summary>最后更新人编码(0=系统/接口)</summary>
        public static readonly Field UpdateUserId = FindByName("UpdateUserId");

        /// <summary>最后更新人名称</summary>
        public static readonly Field UpdateUserName = FindByName("UpdateUserName");

        /// <summary>最后更新时间</summary>
        public static readonly Field UpdateTime = FindByName("UpdateTime");

        /// <summary>最后更新IP</summary>
        public static readonly Field UpdateIP = FindByName("UpdateIP");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得接口调用日志(幂等与重放)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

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

        /// <summary>请求路径(含查询串)</summary>
        public const String RequestPath = "RequestPath";

        /// <summary>HTTP方法</summary>
        public const String HttpMethod = "HttpMethod";

        /// <summary>调用方账号</summary>
        public const String AppId = "AppId";

        /// <summary>响应状态码</summary>
        public const String StatusCode = "StatusCode";

        /// <summary>是否重放调用</summary>
        public const String IsReplay = "IsReplay";

        /// <summary>重放源日志编号，0表示原始调用</summary>
        public const String SourceLogId = "SourceLogId";

        /// <summary>重放操作人</summary>
        public const String Operator = "Operator";

        /// <summary>完整入参原文(仅用于重放)</summary>
        public const String ReplayPayload = "ReplayPayload";

        /// <summary>是否启用</summary>
        public const String Enable = "Enable";

        /// <summary>排序编号</summary>
        public const String SortCode = "SortCode";

        /// <summary>是否删除</summary>
        public const String Deleted = "Deleted";

        /// <summary>是否启用（独立于Enable）</summary>
        public const String Enabled = "Enabled";

        /// <summary>创建人编码(0=系统/接口)</summary>
        public const String CreateUserId = "CreateUserId";

        /// <summary>创建人名称</summary>
        public const String CreateUserName = "CreateUserName";

        /// <summary>创建时间</summary>
        public const String CreateTime = "CreateTime";

        /// <summary>创建IP</summary>
        public const String CreateIP = "CreateIP";

        /// <summary>最后更新人编码(0=系统/接口)</summary>
        public const String UpdateUserId = "UpdateUserId";

        /// <summary>最后更新人名称</summary>
        public const String UpdateUserName = "UpdateUserName";

        /// <summary>最后更新时间</summary>
        public const String UpdateTime = "UpdateTime";

        /// <summary>最后更新IP</summary>
        public const String UpdateIP = "UpdateIP";
    }
    #endregion
}
