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

/// <summary>检验单项(含标准快照与来源标记)</summary>
[Serializable]
[DataObject]
[Description("检验单项(含标准快照与来源标记)")]
[BindIndex("IX_IQC_InspectOrderItem_OrderId", false, "OrderId")]
[BindTable("IQC_InspectOrderItem", Description = "检验单项(含标准快照与来源标记)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class InspectOrderItem
{
    #region 属性
    private Int32 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int32 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private Int32 _OrderId;
    /// <summary>检验单Id</summary>
    [DisplayName("检验单Id")]
    [Description("检验单Id")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderId", "检验单Id", "")]
    public Int32 OrderId { get => _OrderId; set { if (OnPropertyChanging("OrderId", value)) { _OrderId = value; OnPropertyChanged("OrderId"); } } }

    private String _InspectItemCode;
    /// <summary>检验项目编码(自由项可为空)</summary>
    [DisplayName("检验项目编码(自由项可为空)")]
    [Description("检验项目编码(自由项可为空)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("InspectItemCode", "检验项目编码(自由项可为空)", "")]
    public String InspectItemCode { get => _InspectItemCode; set { if (OnPropertyChanging("InspectItemCode", value)) { _InspectItemCode = value; OnPropertyChanged("InspectItemCode"); } } }

    private String _ItemName;
    /// <summary>项目名称</summary>
    [DisplayName("项目名称")]
    [Description("项目名称")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ItemName", "项目名称", "")]
    public String ItemName { get => _ItemName; set { if (OnPropertyChanging("ItemName", value)) { _ItemName = value; OnPropertyChanged("ItemName"); } } }

    private String _Category;
    /// <summary>检验类别</summary>
    [DisplayName("检验类别")]
    [Description("检验类别")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Category", "检验类别", "")]
    public String Category { get => _Category; set { if (OnPropertyChanging("Category", value)) { _Category = value; OnPropertyChanged("Category"); } } }

    private String _Source;
    /// <summary>来源：FromPlan/Custom</summary>
    [DisplayName("来源")]
    [Description("来源：FromPlan/Custom")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Source", "来源：FromPlan/Custom", "")]
    public String Source { get => _Source; set { if (OnPropertyChanging("Source", value)) { _Source = value; OnPropertyChanged("Source"); } } }

    private String _Equipment;
    /// <summary>检具</summary>
    [DisplayName("检具")]
    [Description("检具")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Equipment", "检具", "")]
    public String Equipment { get => _Equipment; set { if (OnPropertyChanging("Equipment", value)) { _Equipment = value; OnPropertyChanged("Equipment"); } } }

    private String _GaugeCode;
    /// <summary>量具编号(选自台账；空=手输未登记)</summary>
    [DisplayName("量具编号(选自台账")]
    [Description("量具编号(选自台账；空=手输未登记)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("GaugeCode", "量具编号(选自台账；空=手输未登记)", "")]
    public String GaugeCode { get => _GaugeCode; set { if (OnPropertyChanging("GaugeCode", value)) { _GaugeCode = value; OnPropertyChanged("GaugeCode"); } } }

    private Decimal _StdValue;
    /// <summary>标准值(快照)</summary>
    [DisplayName("标准值(快照)")]
    [Description("标准值(快照)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("StdValue", "标准值(快照)", "")]
    public Decimal StdValue { get => _StdValue; set { if (OnPropertyChanging("StdValue", value)) { _StdValue = value; OnPropertyChanged("StdValue"); } } }

    private Decimal _UpperLimit;
    /// <summary>上限(快照)</summary>
    [DisplayName("上限(快照)")]
    [Description("上限(快照)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("UpperLimit", "上限(快照)", "")]
    public Decimal UpperLimit { get => _UpperLimit; set { if (OnPropertyChanging("UpperLimit", value)) { _UpperLimit = value; OnPropertyChanged("UpperLimit"); } } }

    private Decimal _LowerLimit;
    /// <summary>下限(快照)</summary>
    [DisplayName("下限(快照)")]
    [Description("下限(快照)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("LowerLimit", "下限(快照)", "")]
    public Decimal LowerLimit { get => _LowerLimit; set { if (OnPropertyChanging("LowerLimit", value)) { _LowerLimit = value; OnPropertyChanged("LowerLimit"); } } }

    private String _Unit;
    /// <summary>单位</summary>
    [DisplayName("单位")]
    [Description("单位")]
    [DataObjectField(false, false, true, 10)]
    [BindColumn("Unit", "单位", "")]
    public String Unit { get => _Unit; set { if (OnPropertyChanging("Unit", value)) { _Unit = value; OnPropertyChanged("Unit"); } } }

    private Int32 _DecimalPlaces;
    /// <summary>小数位数</summary>
    [DisplayName("小数位数")]
    [Description("小数位数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DecimalPlaces", "小数位数", "")]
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
    /// <summary>允收数</summary>
    [DisplayName("允收数")]
    [Description("允收数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("Ac", "允收数", "")]
    public Int32 Ac { get => _Ac; set { if (OnPropertyChanging("Ac", value)) { _Ac = value; OnPropertyChanged("Ac"); } } }

    private Boolean _IsKeyItem;
    /// <summary>关键项</summary>
    [DisplayName("关键项")]
    [Description("关键项")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsKeyItem", "关键项", "")]
    public Boolean IsKeyItem { get => _IsKeyItem; set { if (OnPropertyChanging("IsKeyItem", value)) { _IsKeyItem = value; OnPropertyChanged("IsKeyItem"); } } }

    private Boolean _ForbidConcession;
    /// <summary>禁止让步</summary>
    [DisplayName("禁止让步")]
    [Description("禁止让步")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ForbidConcession", "禁止让步", "")]
    public Boolean ForbidConcession { get => _ForbidConcession; set { if (OnPropertyChanging("ForbidConcession", value)) { _ForbidConcession = value; OnPropertyChanged("ForbidConcession"); } } }

    private String _Basis;
    /// <summary>关键项依据(图纸号/规范条款/客诉单)</summary>
    [DisplayName("关键项依据(图纸号_规范条款_客诉单)")]
    [Description("关键项依据(图纸号/规范条款/客诉单)")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("Basis", "关键项依据(图纸号/规范条款/客诉单)", "")]
    public String Basis { get => _Basis; set { if (OnPropertyChanging("Basis", value)) { _Basis = value; OnPropertyChanged("Basis"); } } }

    private Int32 _DefaultSampleCount;
    /// <summary>默认抽检数</summary>
    [DisplayName("默认抽检数")]
    [Description("默认抽检数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultSampleCount", "默认抽检数", "")]
    public Int32 DefaultSampleCount { get => _DefaultSampleCount; set { if (OnPropertyChanging("DefaultSampleCount", value)) { _DefaultSampleCount = value; OnPropertyChanged("DefaultSampleCount"); } } }

    private String _ReferenceValue;
    /// <summary>参考值</summary>
    [DisplayName("参考值")]
    [Description("参考值")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ReferenceValue", "参考值", "")]
    public String ReferenceValue { get => _ReferenceValue; set { if (OnPropertyChanging("ReferenceValue", value)) { _ReferenceValue = value; OnPropertyChanged("ReferenceValue"); } } }

    private Int32 _SampleCount;
    /// <summary>该项实际抽检件数</summary>
    [DisplayName("该项实际抽检件数")]
    [Description("该项实际抽检件数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SampleCount", "该项实际抽检件数", "")]
    public Int32 SampleCount { get => _SampleCount; set { if (OnPropertyChanging("SampleCount", value)) { _SampleCount = value; OnPropertyChanged("SampleCount"); } } }

    private String _ItemResult;
    /// <summary>单项结论：Pass/Fail/NA/Pending</summary>
    [DisplayName("单项结论")]
    [Description("单项结论：Pass/Fail/NA/Pending")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("ItemResult", "单项结论：Pass/Fail/NA/Pending", "")]
    public String ItemResult { get => _ItemResult; set { if (OnPropertyChanging("ItemResult", value)) { _ItemResult = value; OnPropertyChanged("ItemResult"); } } }

    private Int32 _OrderNo;
    /// <summary>排序</summary>
    [DisplayName("排序")]
    [Description("排序")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderNo", "排序", "")]
    public Int32 OrderNo { get => _OrderNo; set { if (OnPropertyChanging("OrderNo", value)) { _OrderNo = value; OnPropertyChanged("OrderNo"); } } }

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
            "OrderId" => _OrderId,
            "InspectItemCode" => _InspectItemCode,
            "ItemName" => _ItemName,
            "Category" => _Category,
            "Source" => _Source,
            "Equipment" => _Equipment,
            "GaugeCode" => _GaugeCode,
            "StdValue" => _StdValue,
            "UpperLimit" => _UpperLimit,
            "LowerLimit" => _LowerLimit,
            "Unit" => _Unit,
            "DecimalPlaces" => _DecimalPlaces,
            "IncludeUpper" => _IncludeUpper,
            "IncludeLower" => _IncludeLower,
            "Ac" => _Ac,
            "IsKeyItem" => _IsKeyItem,
            "ForbidConcession" => _ForbidConcession,
            "Basis" => _Basis,
            "DefaultSampleCount" => _DefaultSampleCount,
            "ReferenceValue" => _ReferenceValue,
            "SampleCount" => _SampleCount,
            "ItemResult" => _ItemResult,
            "OrderNo" => _OrderNo,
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
                case "OrderId": _OrderId = value.ToInt(); break;
                case "InspectItemCode": _InspectItemCode = value?.ToString() ?? ""; break;
                case "ItemName": _ItemName = value?.ToString() ?? ""; break;
                case "Category": _Category = value?.ToString() ?? ""; break;
                case "Source": _Source = value?.ToString() ?? ""; break;
                case "Equipment": _Equipment = value?.ToString() ?? ""; break;
                case "GaugeCode": _GaugeCode = value?.ToString() ?? ""; break;
                case "StdValue": _StdValue = Convert.ToDecimal(value); break;
                case "UpperLimit": _UpperLimit = Convert.ToDecimal(value); break;
                case "LowerLimit": _LowerLimit = Convert.ToDecimal(value); break;
                case "Unit": _Unit = value?.ToString() ?? ""; break;
                case "DecimalPlaces": _DecimalPlaces = value.ToInt(); break;
                case "IncludeUpper": _IncludeUpper = value.ToBoolean(); break;
                case "IncludeLower": _IncludeLower = value.ToBoolean(); break;
                case "Ac": _Ac = value.ToInt(); break;
                case "IsKeyItem": _IsKeyItem = value.ToBoolean(); break;
                case "ForbidConcession": _ForbidConcession = value.ToBoolean(); break;
                case "Basis": _Basis = value?.ToString() ?? ""; break;
                case "DefaultSampleCount": _DefaultSampleCount = value.ToInt(); break;
                case "ReferenceValue": _ReferenceValue = value?.ToString() ?? ""; break;
                case "SampleCount": _SampleCount = value.ToInt(); break;
                case "ItemResult": _ItemResult = value?.ToString() ?? ""; break;
                case "OrderNo": _OrderNo = value.ToInt(); break;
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
    public static InspectOrderItem FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据检验单Id查找</summary>
    /// <param name="orderId">检验单Id</param>
    /// <returns>实体列表</returns>
    public static IList<InspectOrderItem> FindAllByOrderId(Int32 orderId)
    {
        if (orderId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderId == orderId);

        return FindAll(_.OrderId == orderId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单Id</param>
    /// <param name="includeUpper">上限含边界</param>
    /// <param name="includeLower">下限含边界</param>
    /// <param name="isKeyItem">关键项</param>
    /// <param name="forbidConcession">禁止让步</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<InspectOrderItem> Search(Int32 orderId, Boolean? includeUpper, Boolean? includeLower, Boolean? isKeyItem, Boolean? forbidConcession, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderId == orderId;
        if (includeUpper != null) exp &= _.IncludeUpper == includeUpper;
        if (includeLower != null) exp &= _.IncludeLower == includeLower;
        if (isKeyItem != null) exp &= _.IsKeyItem == isKeyItem;
        if (forbidConcession != null) exp &= _.ForbidConcession == forbidConcession;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得检验单项(含标准快照与来源标记)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>检验单Id</summary>
        public static readonly Field OrderId = FindByName("OrderId");

        /// <summary>检验项目编码(自由项可为空)</summary>
        public static readonly Field InspectItemCode = FindByName("InspectItemCode");

        /// <summary>项目名称</summary>
        public static readonly Field ItemName = FindByName("ItemName");

        /// <summary>检验类别</summary>
        public static readonly Field Category = FindByName("Category");

        /// <summary>来源：FromPlan/Custom</summary>
        public static readonly Field Source = FindByName("Source");

        /// <summary>检具</summary>
        public static readonly Field Equipment = FindByName("Equipment");

        /// <summary>量具编号(选自台账；空=手输未登记)</summary>
        public static readonly Field GaugeCode = FindByName("GaugeCode");

        /// <summary>标准值(快照)</summary>
        public static readonly Field StdValue = FindByName("StdValue");

        /// <summary>上限(快照)</summary>
        public static readonly Field UpperLimit = FindByName("UpperLimit");

        /// <summary>下限(快照)</summary>
        public static readonly Field LowerLimit = FindByName("LowerLimit");

        /// <summary>单位</summary>
        public static readonly Field Unit = FindByName("Unit");

        /// <summary>小数位数</summary>
        public static readonly Field DecimalPlaces = FindByName("DecimalPlaces");

        /// <summary>上限含边界</summary>
        public static readonly Field IncludeUpper = FindByName("IncludeUpper");

        /// <summary>下限含边界</summary>
        public static readonly Field IncludeLower = FindByName("IncludeLower");

        /// <summary>允收数</summary>
        public static readonly Field Ac = FindByName("Ac");

        /// <summary>关键项</summary>
        public static readonly Field IsKeyItem = FindByName("IsKeyItem");

        /// <summary>禁止让步</summary>
        public static readonly Field ForbidConcession = FindByName("ForbidConcession");

        /// <summary>关键项依据(图纸号/规范条款/客诉单)</summary>
        public static readonly Field Basis = FindByName("Basis");

        /// <summary>默认抽检数</summary>
        public static readonly Field DefaultSampleCount = FindByName("DefaultSampleCount");

        /// <summary>参考值</summary>
        public static readonly Field ReferenceValue = FindByName("ReferenceValue");

        /// <summary>该项实际抽检件数</summary>
        public static readonly Field SampleCount = FindByName("SampleCount");

        /// <summary>单项结论：Pass/Fail/NA/Pending</summary>
        public static readonly Field ItemResult = FindByName("ItemResult");

        /// <summary>排序</summary>
        public static readonly Field OrderNo = FindByName("OrderNo");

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

    /// <summary>取得检验单项(含标准快照与来源标记)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>检验单Id</summary>
        public const String OrderId = "OrderId";

        /// <summary>检验项目编码(自由项可为空)</summary>
        public const String InspectItemCode = "InspectItemCode";

        /// <summary>项目名称</summary>
        public const String ItemName = "ItemName";

        /// <summary>检验类别</summary>
        public const String Category = "Category";

        /// <summary>来源：FromPlan/Custom</summary>
        public const String Source = "Source";

        /// <summary>检具</summary>
        public const String Equipment = "Equipment";

        /// <summary>量具编号(选自台账；空=手输未登记)</summary>
        public const String GaugeCode = "GaugeCode";

        /// <summary>标准值(快照)</summary>
        public const String StdValue = "StdValue";

        /// <summary>上限(快照)</summary>
        public const String UpperLimit = "UpperLimit";

        /// <summary>下限(快照)</summary>
        public const String LowerLimit = "LowerLimit";

        /// <summary>单位</summary>
        public const String Unit = "Unit";

        /// <summary>小数位数</summary>
        public const String DecimalPlaces = "DecimalPlaces";

        /// <summary>上限含边界</summary>
        public const String IncludeUpper = "IncludeUpper";

        /// <summary>下限含边界</summary>
        public const String IncludeLower = "IncludeLower";

        /// <summary>允收数</summary>
        public const String Ac = "Ac";

        /// <summary>关键项</summary>
        public const String IsKeyItem = "IsKeyItem";

        /// <summary>禁止让步</summary>
        public const String ForbidConcession = "ForbidConcession";

        /// <summary>关键项依据(图纸号/规范条款/客诉单)</summary>
        public const String Basis = "Basis";

        /// <summary>默认抽检数</summary>
        public const String DefaultSampleCount = "DefaultSampleCount";

        /// <summary>参考值</summary>
        public const String ReferenceValue = "ReferenceValue";

        /// <summary>该项实际抽检件数</summary>
        public const String SampleCount = "SampleCount";

        /// <summary>单项结论：Pass/Fail/NA/Pending</summary>
        public const String ItemResult = "ItemResult";

        /// <summary>排序</summary>
        public const String OrderNo = "OrderNo";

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
