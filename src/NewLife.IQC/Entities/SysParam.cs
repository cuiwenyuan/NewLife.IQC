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

/// <summary>系统参数(抽样上限等)</summary>
[Serializable]
[DataObject]
[Description("系统参数(抽样上限等)")]
[BindIndex("IU_SysParam_ParamKey", true, "ParamKey")]
[BindTable("SysParam", Description = "系统参数(抽样上限等)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class SysParam
{
    #region 属性
    private Int32 _ID;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("ID", "编号", "")]
    public Int32 ID { get => _ID; set { if (OnPropertyChanging("ID", value)) { _ID = value; OnPropertyChanged("ID"); } } }

    private String _ParamKey;
    /// <summary>参数键</summary>
    [DisplayName("参数键")]
    [Description("参数键")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ParamKey", "参数键", "")]
    public String ParamKey { get => _ParamKey; set { if (OnPropertyChanging("ParamKey", value)) { _ParamKey = value; OnPropertyChanged("ParamKey"); } } }

    private String _ParamValue;
    /// <summary>参数值</summary>
    [DisplayName("参数值")]
    [Description("参数值")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("ParamValue", "参数值", "")]
    public String ParamValue { get => _ParamValue; set { if (OnPropertyChanging("ParamValue", value)) { _ParamValue = value; OnPropertyChanged("ParamValue"); } } }

    private String _ParamName;
    /// <summary>参数名</summary>
    [DisplayName("参数名")]
    [Description("参数名")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ParamName", "参数名", "")]
    public String ParamName { get => _ParamName; set { if (OnPropertyChanging("ParamName", value)) { _ParamName = value; OnPropertyChanged("ParamName"); } } }

    private String _Remark;
    /// <summary>备注</summary>
    [DisplayName("备注")]
    [Description("备注")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("Remark", "备注", "")]
    public String Remark { get => _Remark; set { if (OnPropertyChanging("Remark", value)) { _Remark = value; OnPropertyChanged("Remark"); } } }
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
            "ParamKey" => _ParamKey,
            "ParamValue" => _ParamValue,
            "ParamName" => _ParamName,
            "Remark" => _Remark,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToInt(); break;
                case "ParamKey": _ParamKey = Convert.ToString(value); break;
                case "ParamValue": _ParamValue = Convert.ToString(value); break;
                case "ParamName": _ParamName = Convert.ToString(value); break;
                case "Remark": _Remark = Convert.ToString(value); break;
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
    public static SysParam FindByID(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据参数键查找</summary>
    /// <param name="paramKey">参数键</param>
    /// <returns>实体对象</returns>
    public static SysParam FindByParamKey(String paramKey)
    {
        if (paramKey.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ParamKey.EqualIgnoreCase(paramKey));

        return Find(_.ParamKey == paramKey);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="paramKey">参数键</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<SysParam> Search(String paramKey, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!paramKey.IsNullOrEmpty()) exp &= _.ParamKey == paramKey;
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得系统参数(抽样上限等)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>参数键</summary>
        public static readonly Field ParamKey = FindByName("ParamKey");

        /// <summary>参数值</summary>
        public static readonly Field ParamValue = FindByName("ParamValue");

        /// <summary>参数名</summary>
        public static readonly Field ParamName = FindByName("ParamName");

        /// <summary>备注</summary>
        public static readonly Field Remark = FindByName("Remark");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得系统参数(抽样上限等)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>参数键</summary>
        public const String ParamKey = "ParamKey";

        /// <summary>参数值</summary>
        public const String ParamValue = "ParamValue";

        /// <summary>参数名</summary>
        public const String ParamName = "ParamName";

        /// <summary>备注</summary>
        public const String Remark = "Remark";
    }
    #endregion
}
