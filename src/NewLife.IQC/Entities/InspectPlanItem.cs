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

/// <summary>检验方案明细(含物料级适用标志与公差)</summary>
[Serializable]
[DataObject]
[Description("检验方案明细(含物料级适用标志与公差)")]
[BindIndex("IX_InspectPlanItem_PlanID", false, "PlanID")]
[BindTable("InspectPlanItem", Description = "检验方案明细(含物料级适用标志与公差)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class InspectPlanItem
{
    #region 属性
    private Int32 _ID;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("ID", "编号", "")]
    public Int32 ID { get => _ID; set { if (OnPropertyChanging("ID", value)) { _ID = value; OnPropertyChanged("ID"); } } }

    private Int32 _PlanID;
    /// <summary>方案ID</summary>
    [DisplayName("方案ID")]
    [Description("方案ID")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("PlanID", "方案ID", "")]
    public Int32 PlanID { get => _PlanID; set { if (OnPropertyChanging("PlanID", value)) { _PlanID = value; OnPropertyChanged("PlanID"); } } }

    private String _ItemCode;
    /// <summary>项目编码</summary>
    [DisplayName("项目编码")]
    [Description("项目编码")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ItemCode", "项目编码", "")]
    public String ItemCode { get => _ItemCode; set { if (OnPropertyChanging("ItemCode", value)) { _ItemCode = value; OnPropertyChanged("ItemCode"); } } }

    private String _Category;
    /// <summary>检验类别</summary>
    [DisplayName("检验类别")]
    [Description("检验类别")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Category", "检验类别", "")]
    public String Category { get => _Category; set { if (OnPropertyChanging("Category", value)) { _Category = value; OnPropertyChanged("Category"); } } }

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

    private Int32 _Ac;
    /// <summary>允收不良数(默认0)</summary>
    [DisplayName("允收不良数(默认0)")]
    [Description("允收不良数(默认0)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("Ac", "允收不良数(默认0)", "")]
    public Int32 Ac { get => _Ac; set { if (OnPropertyChanging("Ac", value)) { _Ac = value; OnPropertyChanged("Ac"); } } }

    private Boolean _IsKeyItem;
    /// <summary>是否关键项</summary>
    [DisplayName("是否关键项")]
    [Description("是否关键项")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsKeyItem", "是否关键项", "")]
    public Boolean IsKeyItem { get => _IsKeyItem; set { if (OnPropertyChanging("IsKeyItem", value)) { _IsKeyItem = value; OnPropertyChanged("IsKeyItem"); } } }

    private Boolean _ForbidConcession;
    /// <summary>禁止让步接收</summary>
    [DisplayName("禁止让步接收")]
    [Description("禁止让步接收")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ForbidConcession", "禁止让步接收", "")]
    public Boolean ForbidConcession { get => _ForbidConcession; set { if (OnPropertyChanging("ForbidConcession", value)) { _ForbidConcession = value; OnPropertyChanged("ForbidConcession"); } } }

    private Boolean _IsApplicable;
    /// <summary>本物料是否适用(物料级N/A)</summary>
    [DisplayName("本物料是否适用(物料级N_A)")]
    [Description("本物料是否适用(物料级N/A)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsApplicable", "本物料是否适用(物料级N/A)", "")]
    public Boolean IsApplicable { get => _IsApplicable; set { if (OnPropertyChanging("IsApplicable", value)) { _IsApplicable = value; OnPropertyChanged("IsApplicable"); } } }

    private Int32 _DefaultSampleCount;
    /// <summary>默认抽检数</summary>
    [DisplayName("默认抽检数")]
    [Description("默认抽检数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultSampleCount", "默认抽检数", "")]
    public Int32 DefaultSampleCount { get => _DefaultSampleCount; set { if (OnPropertyChanging("DefaultSampleCount", value)) { _DefaultSampleCount = value; OnPropertyChanged("DefaultSampleCount"); } } }

    private String _Equipment;
    /// <summary>检具</summary>
    [DisplayName("检具")]
    [Description("检具")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Equipment", "检具", "")]
    public String Equipment { get => _Equipment; set { if (OnPropertyChanging("Equipment", value)) { _Equipment = value; OnPropertyChanged("Equipment"); } } }

    private String _ReferenceValue;
    /// <summary>参考值</summary>
    [DisplayName("参考值")]
    [Description("参考值")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ReferenceValue", "参考值", "")]
    public String ReferenceValue { get => _ReferenceValue; set { if (OnPropertyChanging("ReferenceValue", value)) { _ReferenceValue = value; OnPropertyChanged("ReferenceValue"); } } }

    private Int32 _OrderNo;
    /// <summary>排序</summary>
    [DisplayName("排序")]
    [Description("排序")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderNo", "排序", "")]
    public Int32 OrderNo { get => _OrderNo; set { if (OnPropertyChanging("OrderNo", value)) { _OrderNo = value; OnPropertyChanged("OrderNo"); } } }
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
            "PlanID" => _PlanID,
            "ItemCode" => _ItemCode,
            "Category" => _Category,
            "StdValue" => _StdValue,
            "UpperDeviation" => _UpperDeviation,
            "LowerDeviation" => _LowerDeviation,
            "UpperLimit" => _UpperLimit,
            "LowerLimit" => _LowerLimit,
            "Unit" => _Unit,
            "DecimalPlaces" => _DecimalPlaces,
            "IncludeUpper" => _IncludeUpper,
            "IncludeLower" => _IncludeLower,
            "Ac" => _Ac,
            "IsKeyItem" => _IsKeyItem,
            "ForbidConcession" => _ForbidConcession,
            "IsApplicable" => _IsApplicable,
            "DefaultSampleCount" => _DefaultSampleCount,
            "Equipment" => _Equipment,
            "ReferenceValue" => _ReferenceValue,
            "OrderNo" => _OrderNo,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToInt(); break;
                case "PlanID": _PlanID = value.ToInt(); break;
                case "ItemCode": _ItemCode = Convert.ToString(value); break;
                case "Category": _Category = Convert.ToString(value); break;
                case "StdValue": _StdValue = Convert.ToDecimal(value); break;
                case "UpperDeviation": _UpperDeviation = Convert.ToDecimal(value); break;
                case "LowerDeviation": _LowerDeviation = Convert.ToDecimal(value); break;
                case "UpperLimit": _UpperLimit = Convert.ToDecimal(value); break;
                case "LowerLimit": _LowerLimit = Convert.ToDecimal(value); break;
                case "Unit": _Unit = Convert.ToString(value); break;
                case "DecimalPlaces": _DecimalPlaces = value.ToInt(); break;
                case "IncludeUpper": _IncludeUpper = value.ToBoolean(); break;
                case "IncludeLower": _IncludeLower = value.ToBoolean(); break;
                case "Ac": _Ac = value.ToInt(); break;
                case "IsKeyItem": _IsKeyItem = value.ToBoolean(); break;
                case "ForbidConcession": _ForbidConcession = value.ToBoolean(); break;
                case "IsApplicable": _IsApplicable = value.ToBoolean(); break;
                case "DefaultSampleCount": _DefaultSampleCount = value.ToInt(); break;
                case "Equipment": _Equipment = Convert.ToString(value); break;
                case "ReferenceValue": _ReferenceValue = Convert.ToString(value); break;
                case "OrderNo": _OrderNo = value.ToInt(); break;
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
    public static InspectPlanItem FindByID(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据方案ID查找</summary>
    /// <param name="planId">方案ID</param>
    /// <returns>实体列表</returns>
    public static IList<InspectPlanItem> FindAllByPlanID(Int32 planId)
    {
        if (planId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.PlanID == planId);

        return FindAll(_.PlanID == planId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="planId">方案ID</param>
    /// <param name="includeUpper">上限含边界</param>
    /// <param name="includeLower">下限含边界</param>
    /// <param name="isKeyItem">是否关键项</param>
    /// <param name="forbidConcession">禁止让步接收</param>
    /// <param name="isApplicable">本物料是否适用(物料级N/A)</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<InspectPlanItem> Search(Int32 planId, Boolean? includeUpper, Boolean? includeLower, Boolean? isKeyItem, Boolean? forbidConcession, Boolean? isApplicable, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (planId >= 0) exp &= _.PlanID == planId;
        if (includeUpper != null) exp &= _.IncludeUpper == includeUpper;
        if (includeLower != null) exp &= _.IncludeLower == includeLower;
        if (isKeyItem != null) exp &= _.IsKeyItem == isKeyItem;
        if (forbidConcession != null) exp &= _.ForbidConcession == forbidConcession;
        if (isApplicable != null) exp &= _.IsApplicable == isApplicable;
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得检验方案明细(含物料级适用标志与公差)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>方案ID</summary>
        public static readonly Field PlanID = FindByName("PlanID");

        /// <summary>项目编码</summary>
        public static readonly Field ItemCode = FindByName("ItemCode");

        /// <summary>检验类别</summary>
        public static readonly Field Category = FindByName("Category");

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

        /// <summary>允收不良数(默认0)</summary>
        public static readonly Field Ac = FindByName("Ac");

        /// <summary>是否关键项</summary>
        public static readonly Field IsKeyItem = FindByName("IsKeyItem");

        /// <summary>禁止让步接收</summary>
        public static readonly Field ForbidConcession = FindByName("ForbidConcession");

        /// <summary>本物料是否适用(物料级N/A)</summary>
        public static readonly Field IsApplicable = FindByName("IsApplicable");

        /// <summary>默认抽检数</summary>
        public static readonly Field DefaultSampleCount = FindByName("DefaultSampleCount");

        /// <summary>检具</summary>
        public static readonly Field Equipment = FindByName("Equipment");

        /// <summary>参考值</summary>
        public static readonly Field ReferenceValue = FindByName("ReferenceValue");

        /// <summary>排序</summary>
        public static readonly Field OrderNo = FindByName("OrderNo");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得检验方案明细(含物料级适用标志与公差)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>方案ID</summary>
        public const String PlanID = "PlanID";

        /// <summary>项目编码</summary>
        public const String ItemCode = "ItemCode";

        /// <summary>检验类别</summary>
        public const String Category = "Category";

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

        /// <summary>允收不良数(默认0)</summary>
        public const String Ac = "Ac";

        /// <summary>是否关键项</summary>
        public const String IsKeyItem = "IsKeyItem";

        /// <summary>禁止让步接收</summary>
        public const String ForbidConcession = "ForbidConcession";

        /// <summary>本物料是否适用(物料级N/A)</summary>
        public const String IsApplicable = "IsApplicable";

        /// <summary>默认抽检数</summary>
        public const String DefaultSampleCount = "DefaultSampleCount";

        /// <summary>检具</summary>
        public const String Equipment = "Equipment";

        /// <summary>参考值</summary>
        public const String ReferenceValue = "ReferenceValue";

        /// <summary>排序</summary>
        public const String OrderNo = "OrderNo";
    }
    #endregion
}
