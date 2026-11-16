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
[BindIndex("IX_ChangeLog_ObjectType_ObjectID", false, "ObjectType,ObjectID")]
[BindTable("ChangeLog", Description = "变更日志(字段级留痕，只增不删)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ChangeLog
{
    #region 属性
    private Int64 _ID;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("ID", "编号", "")]
    public Int64 ID { get => _ID; set { if (OnPropertyChanging("ID", value)) { _ID = value; OnPropertyChanged("ID"); } } }

    private String _ObjectType;
    /// <summary>对象类型</summary>
    [DisplayName("对象类型")]
    [Description("对象类型")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ObjectType", "对象类型", "")]
    public String ObjectType { get => _ObjectType; set { if (OnPropertyChanging("ObjectType", value)) { _ObjectType = value; OnPropertyChanged("ObjectType"); } } }

    private String _ObjectID;
    /// <summary>对象ID</summary>
    [DisplayName("对象ID")]
    [Description("对象ID")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ObjectID", "对象ID", "")]
    public String ObjectID { get => _ObjectID; set { if (OnPropertyChanging("ObjectID", value)) { _ObjectID = value; OnPropertyChanged("ObjectID"); } } }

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
            "ObjectType" => _ObjectType,
            "ObjectID" => _ObjectID,
            "FieldName" => _FieldName,
            "OldValue" => _OldValue,
            "NewValue" => _NewValue,
            "Operator" => _Operator,
            "OperateTime" => _OperateTime,
            "Ip" => _Ip,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToLong(); break;
                case "ObjectType": _ObjectType = Convert.ToString(value); break;
                case "ObjectID": _ObjectID = Convert.ToString(value); break;
                case "FieldName": _FieldName = Convert.ToString(value); break;
                case "OldValue": _OldValue = Convert.ToString(value); break;
                case "NewValue": _NewValue = Convert.ToString(value); break;
                case "Operator": _Operator = Convert.ToString(value); break;
                case "OperateTime": _OperateTime = value.ToDateTime(); break;
                case "Ip": _Ip = Convert.ToString(value); break;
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
    public static ChangeLog FindByID(Int64 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据对象类型、对象ID查找</summary>
    /// <param name="objectType">对象类型</param>
    /// <param name="objectId">对象ID</param>
    /// <returns>实体列表</returns>
    public static IList<ChangeLog> FindAllByObjectTypeAndObjectID(String objectType, String objectId)
    {
        if (objectType.IsNullOrEmpty()) return [];
        if (objectId.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ObjectType.EqualIgnoreCase(objectType) && e.ObjectID.EqualIgnoreCase(objectId));

        return FindAll(_.ObjectType == objectType & _.ObjectID == objectId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="objectType">对象类型</param>
    /// <param name="objectId">对象ID</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ChangeLog> Search(String objectType, String objectId, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!objectType.IsNullOrEmpty()) exp &= _.ObjectType == objectType;
        if (!objectId.IsNullOrEmpty()) exp &= _.ObjectID == objectId;
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得变更日志(字段级留痕字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>对象类型</summary>
        public static readonly Field ObjectType = FindByName("ObjectType");

        /// <summary>对象ID</summary>
        public static readonly Field ObjectID = FindByName("ObjectID");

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

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得变更日志(字段级留痕字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>对象类型</summary>
        public const String ObjectType = "ObjectType";

        /// <summary>对象ID</summary>
        public const String ObjectID = "ObjectID";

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
    }
    #endregion
}
