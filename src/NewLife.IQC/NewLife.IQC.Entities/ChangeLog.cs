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

/// <summary>变更日志(字段级留痕，只增不删)</summary>
[Serializable]
[DataObject]
[Description("变更日志(字段级留痕，只增不删)")]
[BindIndex("IX_IQC_ChangeLog_ObjectType_ObjectId", false, "ObjectType,ObjectId")]
[BindTable("IQC_ChangeLog", Description = "变更日志(字段级留痕，只增不删)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ChangeLog
{
    #region 属性
    private Int64 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int64 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private String _ObjectType;
    /// <summary>对象类型</summary>
    [DisplayName("对象类型")]
    [Description("对象类型")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ObjectType", "对象类型", "")]
    public String ObjectType { get => _ObjectType; set { if (OnPropertyChanging("ObjectType", value)) { _ObjectType = value; OnPropertyChanged("ObjectType"); } } }

    private String _ObjectId;
    /// <summary>对象Id</summary>
    [DisplayName("对象Id")]
    [Description("对象Id")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ObjectId", "对象Id", "")]
    public String ObjectId { get => _ObjectId; set { if (OnPropertyChanging("ObjectId", value)) { _ObjectId = value; OnPropertyChanged("ObjectId"); } } }

    private String _FieldName;
    /// <summary>字段名</summary>
    [DisplayName("字段名")]
    [Description("字段名")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("FieldName", "字段名", "")]
    public String FieldName { get => _FieldName; set { if (OnPropertyChanging("FieldName", value)) { _FieldName = value; OnPropertyChanged("FieldName"); } } }

    private String _OldValue;
    /// <summary>旧值</summary>
    [DisplayName("旧值")]
    [Description("旧值")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("OldValue", "旧值", "")]
    public String OldValue { get => _OldValue; set { if (OnPropertyChanging("OldValue", value)) { _OldValue = value; OnPropertyChanged("OldValue"); } } }

    private String _NewValue;
    /// <summary>新值</summary>
    [DisplayName("新值")]
    [Description("新值")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("NewValue", "新值", "")]
    public String NewValue { get => _NewValue; set { if (OnPropertyChanging("NewValue", value)) { _NewValue = value; OnPropertyChanged("NewValue"); } } }

    private String _Operator;
    /// <summary>操作人</summary>
    [DisplayName("操作人")]
    [Description("操作人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Operator", "操作人", "")]
    public String Operator { get => _Operator; set { if (OnPropertyChanging("Operator", value)) { _Operator = value; OnPropertyChanged("Operator"); } } }

    private DateTime _OperateTime;
    /// <summary>操作时间</summary>
    [DisplayName("操作时间")]
    [Description("操作时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("OperateTime", "操作时间", "")]
    public DateTime OperateTime { get => _OperateTime; set { if (OnPropertyChanging("OperateTime", value)) { _OperateTime = value; OnPropertyChanged("OperateTime"); } } }

    private String _Ip;
    /// <summary>IP</summary>
    [DisplayName("IP")]
    [Description("IP")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Ip", "IP", "")]
    public String Ip { get => _Ip; set { if (OnPropertyChanging("Ip", value)) { _Ip = value; OnPropertyChanged("Ip"); } } }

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
            "ObjectType" => _ObjectType,
            "ObjectId" => _ObjectId,
            "FieldName" => _FieldName,
            "OldValue" => _OldValue,
            "NewValue" => _NewValue,
            "Operator" => _Operator,
            "OperateTime" => _OperateTime,
            "Ip" => _Ip,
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
                case "ObjectType": _ObjectType = value?.ToString() ?? ""; break;
                case "ObjectId": _ObjectId = value?.ToString() ?? ""; break;
                case "FieldName": _FieldName = value?.ToString() ?? ""; break;
                case "OldValue": _OldValue = value?.ToString() ?? ""; break;
                case "NewValue": _NewValue = value?.ToString() ?? ""; break;
                case "Operator": _Operator = value?.ToString() ?? ""; break;
                case "OperateTime": _OperateTime = value.ToDateTime(); break;
                case "Ip": _Ip = value?.ToString() ?? ""; break;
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
    public static ChangeLog FindById(Int64 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据对象类型、对象Id查找</summary>
    /// <param name="objectType">对象类型</param>
    /// <param name="objectId">对象Id</param>
    /// <returns>实体列表</returns>
    public static IList<ChangeLog> FindAllByObjectTypeAndObjectId(String objectType, String objectId)
    {
        if (objectType.IsNullOrEmpty()) return [];
        if (objectId.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ObjectType.EqualIgnoreCase(objectType) && e.ObjectId.EqualIgnoreCase(objectId));

        return FindAll(_.ObjectType == objectType & _.ObjectId == objectId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="objectType">对象类型</param>
    /// <param name="objectId">对象Id</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ChangeLog> Search(String objectType, String objectId, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!objectType.IsNullOrEmpty()) exp &= _.ObjectType == objectType;
        if (!objectId.IsNullOrEmpty()) exp &= _.ObjectId == objectId;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得变更日志(字段级留痕字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>对象类型</summary>
        public static readonly Field ObjectType = FindByName("ObjectType");

        /// <summary>对象Id</summary>
        public static readonly Field ObjectId = FindByName("ObjectId");

        /// <summary>字段名</summary>
        public static readonly Field FieldName = FindByName("FieldName");

        /// <summary>旧值</summary>
        public static readonly Field OldValue = FindByName("OldValue");

        /// <summary>新值</summary>
        public static readonly Field NewValue = FindByName("NewValue");

        /// <summary>操作人</summary>
        public static readonly Field Operator = FindByName("Operator");

        /// <summary>操作时间</summary>
        public static readonly Field OperateTime = FindByName("OperateTime");

        /// <summary>IP</summary>
        public static readonly Field Ip = FindByName("Ip");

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

    /// <summary>取得变更日志(字段级留痕字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>对象类型</summary>
        public const String ObjectType = "ObjectType";

        /// <summary>对象Id</summary>
        public const String ObjectId = "ObjectId";

        /// <summary>字段名</summary>
        public const String FieldName = "FieldName";

        /// <summary>旧值</summary>
        public const String OldValue = "OldValue";

        /// <summary>新值</summary>
        public const String NewValue = "NewValue";

        /// <summary>操作人</summary>
        public const String Operator = "Operator";

        /// <summary>操作时间</summary>
        public const String OperateTime = "OperateTime";

        /// <summary>IP</summary>
        public const String Ip = "Ip";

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
