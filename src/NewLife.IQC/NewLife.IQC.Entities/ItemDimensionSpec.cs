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

/// <summary>料号尺寸规格(长表：一料号一测量项一行；按类别决定需要哪些项)</summary>
[Serializable]
[DataObject]
[Description("料号尺寸规格(长表：一料号一测量项一行；按类别决定需要哪些项)")]
[BindIndex("IU_IQC_ItemDimensionSpec_ItemCode_InspectItemCode", true, "ItemCode,InspectItemCode")]
[BindIndex("IX_IQC_ItemDimensionSpec_ItemCode", false, "ItemCode")]
[BindTable("IQC_ItemDimensionSpec", Description = "料号尺寸规格(长表：一料号一测量项一行；按类别决定需要哪些项)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ItemDimensionSpec
{
    #region 属性
    private Int32 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int32 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private String _ItemCode;
    /// <summary>料号</summary>
    [DisplayName("料号")]
    [Description("料号")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("ItemCode", "料号", "")]
    public String ItemCode { get => _ItemCode; set { if (OnPropertyChanging("ItemCode", value)) { _ItemCode = value; OnPropertyChanged("ItemCode"); } } }

    private String _InspectItemCode;
    /// <summary>检验项目编码(测量项，唯一键第二列)</summary>
    [DisplayName("检验项目编码(测量项")]
    [Description("检验项目编码(测量项，唯一键第二列)")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("InspectItemCode", "检验项目编码(测量项，唯一键第二列)", "")]
    public String InspectItemCode { get => _InspectItemCode; set { if (OnPropertyChanging("InspectItemCode", value)) { _InspectItemCode = value; OnPropertyChanged("InspectItemCode"); } } }

    private Decimal _StdValue;
    /// <summary>标准值</summary>
    [DisplayName("标准值")]
    [Description("标准值")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("StdValue", "标准值", "")]
    public Decimal StdValue { get => _StdValue; set { if (OnPropertyChanging("StdValue", value)) { _StdValue = value; OnPropertyChanged("StdValue"); } } }

    private Decimal _UpperDeviation;
    /// <summary>上偏差</summary>
    [DisplayName("上偏差")]
    [Description("上偏差")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("UpperDeviation", "上偏差", "")]
    public Decimal UpperDeviation { get => _UpperDeviation; set { if (OnPropertyChanging("UpperDeviation", value)) { _UpperDeviation = value; OnPropertyChanged("UpperDeviation"); } } }

    private Decimal _LowerDeviation;
    /// <summary>下偏差</summary>
    [DisplayName("下偏差")]
    [Description("下偏差")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("LowerDeviation", "下偏差", "")]
    public Decimal LowerDeviation { get => _LowerDeviation; set { if (OnPropertyChanging("LowerDeviation", value)) { _LowerDeviation = value; OnPropertyChanged("LowerDeviation"); } } }

    private Decimal _UpperLimit;
    /// <summary>上限(换算后)</summary>
    [DisplayName("上限(换算后)")]
    [Description("上限(换算后)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("UpperLimit", "上限(换算后)", "")]
    public Decimal UpperLimit { get => _UpperLimit; set { if (OnPropertyChanging("UpperLimit", value)) { _UpperLimit = value; OnPropertyChanged("UpperLimit"); } } }

    private Decimal _LowerLimit;
    /// <summary>下限(换算后)</summary>
    [DisplayName("下限(换算后)")]
    [Description("下限(换算后)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("LowerLimit", "下限(换算后)", "")]
    public Decimal LowerLimit { get => _LowerLimit; set { if (OnPropertyChanging("LowerLimit", value)) { _LowerLimit = value; OnPropertyChanged("LowerLimit"); } } }

    private String _Unit;
    /// <summary>单位</summary>
    [DisplayName("单位")]
    [Description("单位")]
    [DataObjectField(false, false, true, 10)]
    [BindColumn("Unit", "单位", "")]
    public String Unit { get => _Unit; set { if (OnPropertyChanging("Unit", value)) { _Unit = value; OnPropertyChanged("Unit"); } } }

    private Int32 _DecimalPlaces;
    /// <summary>小数位数(判定前四舍五入)</summary>
    [DisplayName("小数位数(判定前四舍五入)")]
    [Description("小数位数(判定前四舍五入)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DecimalPlaces", "小数位数(判定前四舍五入)", "")]
    public Int32 DecimalPlaces { get => _DecimalPlaces; set { if (OnPropertyChanging("DecimalPlaces", value)) { _DecimalPlaces = value; OnPropertyChanged("DecimalPlaces"); } } }

    private Boolean _IncludeUpper;
    /// <summary>上限含边界</summary>
    [DisplayName("上限含边界")]
    [Description("上限含边界")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IncludeUpper", "上限含边界", "")]
    public Boolean IncludeUpper { get => _IncludeUpper; set { if (OnPropertyChanging("IncludeUpper", value)) { _IncludeUpper = value; OnPropertyChanged("IncludeUpper"); } } }

    private Boolean _IncludeLower;
    /// <summary>下限含边界</summary>
    [DisplayName("下限含边界")]
    [Description("下限含边界")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IncludeLower", "下限含边界", "")]
    public Boolean IncludeLower { get => _IncludeLower; set { if (OnPropertyChanging("IncludeLower", value)) { _IncludeLower = value; OnPropertyChanged("IncludeLower"); } } }

    private String _Equipment;
    /// <summary>检具(空=取模板)</summary>
    [DisplayName("检具(空=取模板)")]
    [Description("检具(空=取模板)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Equipment", "检具(空=取模板)", "")]
    public String Equipment { get => _Equipment; set { if (OnPropertyChanging("Equipment", value)) { _Equipment = value; OnPropertyChanged("Equipment"); } } }

    private String _ReferenceValue;
    /// <summary>参考值(空=取模板)</summary>
    [DisplayName("参考值(空=取模板)")]
    [Description("参考值(空=取模板)")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ReferenceValue", "参考值(空=取模板)", "")]
    public String ReferenceValue { get => _ReferenceValue; set { if (OnPropertyChanging("ReferenceValue", value)) { _ReferenceValue = value; OnPropertyChanged("ReferenceValue"); } } }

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
            "ItemCode" => _ItemCode,
            "InspectItemCode" => _InspectItemCode,
            "StdValue" => _StdValue,
            "UpperDeviation" => _UpperDeviation,
            "LowerDeviation" => _LowerDeviation,
            "UpperLimit" => _UpperLimit,
            "LowerLimit" => _LowerLimit,
            "Unit" => _Unit,
            "DecimalPlaces" => _DecimalPlaces,
            "IncludeUpper" => _IncludeUpper,
            "IncludeLower" => _IncludeLower,
            "Equipment" => _Equipment,
            "ReferenceValue" => _ReferenceValue,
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
                case "Id": _Id = value.ToInt(); break;
                case "ItemCode": _ItemCode = value?.ToString() ?? ""; break;
                case "InspectItemCode": _InspectItemCode = value?.ToString() ?? ""; break;
                case "StdValue": _StdValue = Convert.ToDecimal(value); break;
                case "UpperDeviation": _UpperDeviation = Convert.ToDecimal(value); break;
                case "LowerDeviation": _LowerDeviation = Convert.ToDecimal(value); break;
                case "UpperLimit": _UpperLimit = Convert.ToDecimal(value); break;
                case "LowerLimit": _LowerLimit = Convert.ToDecimal(value); break;
                case "Unit": _Unit = value?.ToString() ?? ""; break;
                case "DecimalPlaces": _DecimalPlaces = value.ToInt(); break;
                case "IncludeUpper": _IncludeUpper = value.ToBoolean(); break;
                case "IncludeLower": _IncludeLower = value.ToBoolean(); break;
                case "Equipment": _Equipment = value?.ToString() ?? ""; break;
                case "ReferenceValue": _ReferenceValue = value?.ToString() ?? ""; break;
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
    public static ItemDimensionSpec FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据料号、检验项目编码(测量项查找</summary>
    /// <param name="itemCode">料号</param>
    /// <param name="inspectItemCode">检验项目编码(测量项</param>
    /// <returns>实体对象</returns>
    public static ItemDimensionSpec FindByItemCodeAndInspectItemCode(String itemCode, String inspectItemCode)
    {
        if (itemCode.IsNullOrEmpty()) return null;
        if (inspectItemCode.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ItemCode.EqualIgnoreCase(itemCode) && e.InspectItemCode.EqualIgnoreCase(inspectItemCode));

        return Find(_.ItemCode == itemCode & _.InspectItemCode == inspectItemCode);
    }

    /// <summary>根据料号查找</summary>
    /// <param name="itemCode">料号</param>
    /// <returns>实体列表</returns>
    public static IList<ItemDimensionSpec> FindAllByItemCode(String itemCode)
    {
        if (itemCode.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ItemCode.EqualIgnoreCase(itemCode));

        return FindAll(_.ItemCode == itemCode);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="itemCode">料号</param>
    /// <param name="inspectItemCode">检验项目编码(测量项，唯一键第二列)</param>
    /// <param name="includeUpper">上限含边界</param>
    /// <param name="includeLower">下限含边界</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ItemDimensionSpec> Search(String itemCode, String inspectItemCode, Boolean? includeUpper, Boolean? includeLower, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!itemCode.IsNullOrEmpty()) exp &= _.ItemCode == itemCode;
        if (!inspectItemCode.IsNullOrEmpty()) exp &= _.InspectItemCode == inspectItemCode;
        if (includeUpper != null) exp &= _.IncludeUpper == includeUpper;
        if (includeLower != null) exp &= _.IncludeLower == includeLower;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得料号尺寸规格(长表字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>料号</summary>
        public static readonly Field ItemCode = FindByName("ItemCode");

        /// <summary>检验项目编码(测量项，唯一键第二列)</summary>
        public static readonly Field InspectItemCode = FindByName("InspectItemCode");

        /// <summary>标准值</summary>
        public static readonly Field StdValue = FindByName("StdValue");

        /// <summary>上偏差</summary>
        public static readonly Field UpperDeviation = FindByName("UpperDeviation");

        /// <summary>下偏差</summary>
        public static readonly Field LowerDeviation = FindByName("LowerDeviation");

        /// <summary>上限(换算后)</summary>
        public static readonly Field UpperLimit = FindByName("UpperLimit");

        /// <summary>下限(换算后)</summary>
        public static readonly Field LowerLimit = FindByName("LowerLimit");

        /// <summary>单位</summary>
        public static readonly Field Unit = FindByName("Unit");

        /// <summary>小数位数(判定前四舍五入)</summary>
        public static readonly Field DecimalPlaces = FindByName("DecimalPlaces");

        /// <summary>上限含边界</summary>
        public static readonly Field IncludeUpper = FindByName("IncludeUpper");

        /// <summary>下限含边界</summary>
        public static readonly Field IncludeLower = FindByName("IncludeLower");

        /// <summary>检具(空=取模板)</summary>
        public static readonly Field Equipment = FindByName("Equipment");

        /// <summary>参考值(空=取模板)</summary>
        public static readonly Field ReferenceValue = FindByName("ReferenceValue");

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

    /// <summary>取得料号尺寸规格(长表字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>料号</summary>
        public const String ItemCode = "ItemCode";

        /// <summary>检验项目编码(测量项，唯一键第二列)</summary>
        public const String InspectItemCode = "InspectItemCode";

        /// <summary>标准值</summary>
        public const String StdValue = "StdValue";

        /// <summary>上偏差</summary>
        public const String UpperDeviation = "UpperDeviation";

        /// <summary>下偏差</summary>
        public const String LowerDeviation = "LowerDeviation";

        /// <summary>上限(换算后)</summary>
        public const String UpperLimit = "UpperLimit";

        /// <summary>下限(换算后)</summary>
        public const String LowerLimit = "LowerLimit";

        /// <summary>单位</summary>
        public const String Unit = "Unit";

        /// <summary>小数位数(判定前四舍五入)</summary>
        public const String DecimalPlaces = "DecimalPlaces";

        /// <summary>上限含边界</summary>
        public const String IncludeUpper = "IncludeUpper";

        /// <summary>下限含边界</summary>
        public const String IncludeLower = "IncludeLower";

        /// <summary>检具(空=取模板)</summary>
        public const String Equipment = "Equipment";

        /// <summary>参考值(空=取模板)</summary>
        public const String ReferenceValue = "ReferenceValue";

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
