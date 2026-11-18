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

/// <summary>检验项目字典(预设库)</summary>
[Serializable]
[DataObject]
[Description("检验项目字典(预设库)")]
[BindIndex("IX_InspectItemDict_Category", false, "Category")]
[BindTable("InspectItemDict", Description = "检验项目字典(预设库)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class InspectItemDict
{
    #region 属性
    private String _ItemCode;
    /// <summary>项目编码（自然键）</summary>
    [DisplayName("项目编码（自然键）")]
    [Description("项目编码（自然键）")]
    [DataObjectField(true, false, true, 50)]
    [BindColumn("ItemCode", "项目编码（自然键）", "")]
    public String ItemCode { get => _ItemCode; set { if (OnPropertyChanging("ItemCode", value)) { _ItemCode = value; OnPropertyChanged("ItemCode"); } } }

    private String _ItemName;
    /// <summary>项目名称</summary>
    [DisplayName("项目名称")]
    [Description("项目名称")]
    [DataObjectField(false, false, false, 100)]
    [BindColumn("ItemName", "项目名称", "")]
    public String ItemName { get => _ItemName; set { if (OnPropertyChanging("ItemName", value)) { _ItemName = value; OnPropertyChanged("ItemName"); } } }

    private String _Category;
    /// <summary>检验类别：Visual/Dimension/Function</summary>
    [DisplayName("检验类别")]
    [Description("检验类别：Visual/Dimension/Function")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Category", "检验类别：Visual/Dimension/Function", "")]
    public String Category { get => _Category; set { if (OnPropertyChanging("Category", value)) { _Category = value; OnPropertyChanged("Category"); } } }

    private String _Equipment;
    /// <summary>检具/检验工具</summary>
    [DisplayName("检具_检验工具")]
    [Description("检具/检验工具")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Equipment", "检具/检验工具", "")]
    public String Equipment { get => _Equipment; set { if (OnPropertyChanging("Equipment", value)) { _Equipment = value; OnPropertyChanged("Equipment"); } } }

    private String _ToleranceMode;
    /// <summary>公差模式：Deviation/Range/Percent/None</summary>
    [DisplayName("公差模式")]
    [Description("公差模式：Deviation/Range/Percent/None")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("ToleranceMode", "公差模式：Deviation/Range/Percent/None", "")]
    public String ToleranceMode { get => _ToleranceMode; set { if (OnPropertyChanging("ToleranceMode", value)) { _ToleranceMode = value; OnPropertyChanged("ToleranceMode"); } } }

    private Int32 _DefaultSampleCount;
    /// <summary>默认抽检数</summary>
    [DisplayName("默认抽检数")]
    [Description("默认抽检数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultSampleCount", "默认抽检数", "")]
    public Int32 DefaultSampleCount { get => _DefaultSampleCount; set { if (OnPropertyChanging("DefaultSampleCount", value)) { _DefaultSampleCount = value; OnPropertyChanged("DefaultSampleCount"); } } }

    private String _ReferenceValue;
    /// <summary>参考值(性能测试用，如≥XX N·m)</summary>
    [DisplayName("参考值(性能测试用")]
    [Description("参考值(性能测试用，如≥XX N·m)")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ReferenceValue", "参考值(性能测试用，如≥XX N·m)", "")]
    public String ReferenceValue { get => _ReferenceValue; set { if (OnPropertyChanging("ReferenceValue", value)) { _ReferenceValue = value; OnPropertyChanged("ReferenceValue"); } } }

    private Boolean _IsActive;
    /// <summary>是否启用</summary>
    [DisplayName("是否启用")]
    [Description("是否启用")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsActive", "是否启用", "")]
    public Boolean IsActive { get => _IsActive; set { if (OnPropertyChanging("IsActive", value)) { _IsActive = value; OnPropertyChanged("IsActive"); } } }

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
    [DataObjectField(false, false, true, 50)]
    [BindColumn("CreateUserName", "创建人名称", "")]
    public String CreateUserName { get => _CreateUserName; set { if (OnPropertyChanging("CreateUserName", value)) { _CreateUserName = value; OnPropertyChanged("CreateUserName"); } } }

    private DateTime _CreateTime;
    /// <summary>创建时间</summary>
    [DisplayName("创建时间")]
    [Description("创建时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("CreateTime", "创建时间", "")]
    public DateTime CreateTime { get => _CreateTime; set { if (OnPropertyChanging("CreateTime", value)) { _CreateTime = value; OnPropertyChanged("CreateTime"); } } }

    private String _CreateIP;
    /// <summary>创建IP</summary>
    [DisplayName("创建IP")]
    [Description("创建IP")]
    [DataObjectField(false, false, true, 50)]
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
    [DataObjectField(false, false, true, 50)]
    [BindColumn("UpdateUserName", "最后更新人名称", "")]
    public String UpdateUserName { get => _UpdateUserName; set { if (OnPropertyChanging("UpdateUserName", value)) { _UpdateUserName = value; OnPropertyChanged("UpdateUserName"); } } }

    private DateTime _UpdateTime;
    /// <summary>最后更新时间</summary>
    [DisplayName("最后更新时间")]
    [Description("最后更新时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("UpdateTime", "最后更新时间", "")]
    public DateTime UpdateTime { get => _UpdateTime; set { if (OnPropertyChanging("UpdateTime", value)) { _UpdateTime = value; OnPropertyChanged("UpdateTime"); } } }

    private String _UpdateIP;
    /// <summary>最后更新IP</summary>
    [DisplayName("最后更新IP")]
    [Description("最后更新IP")]
    [DataObjectField(false, false, true, 50)]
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
            "ItemCode" => _ItemCode,
            "ItemName" => _ItemName,
            "Category" => _Category,
            "Equipment" => _Equipment,
            "ToleranceMode" => _ToleranceMode,
            "DefaultSampleCount" => _DefaultSampleCount,
            "ReferenceValue" => _ReferenceValue,
            "IsActive" => _IsActive,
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
                case "ItemCode": _ItemCode = Convert.ToString(value); break;
                case "ItemName": _ItemName = Convert.ToString(value); break;
                case "Category": _Category = Convert.ToString(value); break;
                case "Equipment": _Equipment = Convert.ToString(value); break;
                case "ToleranceMode": _ToleranceMode = Convert.ToString(value); break;
                case "DefaultSampleCount": _DefaultSampleCount = value.ToInt(); break;
                case "ReferenceValue": _ReferenceValue = Convert.ToString(value); break;
                case "IsActive": _IsActive = value.ToBoolean(); break;
                case "CreateUserId": _CreateUserId = value.ToInt(); break;
                case "CreateUserName": _CreateUserName = Convert.ToString(value); break;
                case "CreateTime": _CreateTime = value.ToDateTime(); break;
                case "CreateIP": _CreateIP = Convert.ToString(value); break;
                case "UpdateUserId": _UpdateUserId = value.ToInt(); break;
                case "UpdateUserName": _UpdateUserName = Convert.ToString(value); break;
                case "UpdateTime": _UpdateTime = value.ToDateTime(); break;
                case "UpdateIP": _UpdateIP = Convert.ToString(value); break;
                default: base[name] = value; break;
            }
        }
    }
    #endregion

    #region 关联映射
    #endregion

    #region 扩展查询
    /// <summary>根据项目编码（自然键）查找</summary>
    /// <param name="itemCode">项目编码（自然键）</param>
    /// <returns>实体对象</returns>
    public static InspectItemDict FindByItemCode(String itemCode)
    {
        if (itemCode.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ItemCode.EqualIgnoreCase(itemCode));

        // 单对象缓存
        return Meta.SingleCache[itemCode];

        //return Find(_.ItemCode == itemCode);
    }

    /// <summary>根据检验类别查找</summary>
    /// <param name="category">检验类别</param>
    /// <returns>实体列表</returns>
    public static IList<InspectItemDict> FindAllByCategory(String category)
    {
        if (category.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.Category.EqualIgnoreCase(category));

        return FindAll(_.Category == category);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="category">检验类别：Visual/Dimension/Function</param>
    /// <param name="isActive">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<InspectItemDict> Search(String category, Boolean? isActive, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!category.IsNullOrEmpty()) exp &= _.Category == category;
        if (isActive != null) exp &= _.IsActive == isActive;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得检验项目字典(预设库)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>项目编码（自然键）</summary>
        public static readonly Field ItemCode = FindByName("ItemCode");

        /// <summary>项目名称</summary>
        public static readonly Field ItemName = FindByName("ItemName");

        /// <summary>检验类别：Visual/Dimension/Function</summary>
        public static readonly Field Category = FindByName("Category");

        /// <summary>检具/检验工具</summary>
        public static readonly Field Equipment = FindByName("Equipment");

        /// <summary>公差模式：Deviation/Range/Percent/None</summary>
        public static readonly Field ToleranceMode = FindByName("ToleranceMode");

        /// <summary>默认抽检数</summary>
        public static readonly Field DefaultSampleCount = FindByName("DefaultSampleCount");

        /// <summary>参考值(性能测试用，如≥XX N·m)</summary>
        public static readonly Field ReferenceValue = FindByName("ReferenceValue");

        /// <summary>是否启用</summary>
        public static readonly Field IsActive = FindByName("IsActive");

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

    /// <summary>取得检验项目字典(预设库)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>项目编码（自然键）</summary>
        public const String ItemCode = "ItemCode";

        /// <summary>项目名称</summary>
        public const String ItemName = "ItemName";

        /// <summary>检验类别：Visual/Dimension/Function</summary>
        public const String Category = "Category";

        /// <summary>检具/检验工具</summary>
        public const String Equipment = "Equipment";

        /// <summary>公差模式：Deviation/Range/Percent/None</summary>
        public const String ToleranceMode = "ToleranceMode";

        /// <summary>默认抽检数</summary>
        public const String DefaultSampleCount = "DefaultSampleCount";

        /// <summary>参考值(性能测试用，如≥XX N·m)</summary>
        public const String ReferenceValue = "ReferenceValue";

        /// <summary>是否启用</summary>
        public const String IsActive = "IsActive";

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
