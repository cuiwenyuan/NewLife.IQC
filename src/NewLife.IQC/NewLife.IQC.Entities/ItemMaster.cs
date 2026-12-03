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

/// <summary>物料主数据</summary>
[Serializable]
[DataObject]
[Description("物料主数据")]
[BindIndex("IU_IQC_ItemMaster_ItemCode", true, "ItemCode")]
[BindIndex("IX_IQC_ItemMaster_ItemName", false, "ItemName")]
[BindIndex("IX_IQC_ItemMaster_ProductFamilyId", false, "ProductFamilyId")]
[BindIndex("IX_IQC_ItemMaster_SpecFamilyId", false, "SpecFamilyId")]
[BindTable("IQC_ItemMaster", Description = "物料主数据", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ItemMaster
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
    /// <summary>料号（唯一键）</summary>
    [DisplayName("料号（唯一键）")]
    [Description("料号（唯一键）")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("ItemCode", "料号（唯一键）", "")]
    public String ItemCode { get => _ItemCode; set { if (OnPropertyChanging("ItemCode", value)) { _ItemCode = value; OnPropertyChanged("ItemCode"); } } }

    private String _ItemName;
    /// <summary>物料名称</summary>
    [DisplayName("物料名称")]
    [Description("物料名称")]
    [DataObjectField(false, false, false, 100)]
    [BindColumn("ItemName", "物料名称", "")]
    public String ItemName { get => _ItemName; set { if (OnPropertyChanging("ItemName", value)) { _ItemName = value; OnPropertyChanged("ItemName"); } } }

    private String _Specification;
    /// <summary>规格</summary>
    [DisplayName("规格")]
    [Description("规格")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("Specification", "规格", "")]
    public String Specification { get => _Specification; set { if (OnPropertyChanging("Specification", value)) { _Specification = value; OnPropertyChanged("Specification"); } } }

    private String _Unit;
    /// <summary>单位</summary>
    [DisplayName("单位")]
    [Description("单位")]
    [DataObjectField(false, false, true, 10)]
    [BindColumn("Unit", "单位", "")]
    public String Unit { get => _Unit; set { if (OnPropertyChanging("Unit", value)) { _Unit = value; OnPropertyChanged("Unit"); } } }

    private String _DefaultSupplierCode;
    /// <summary>默认供应商编码</summary>
    [DisplayName("默认供应商编码")]
    [Description("默认供应商编码")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("DefaultSupplierCode", "默认供应商编码", "")]
    public String DefaultSupplierCode { get => _DefaultSupplierCode; set { if (OnPropertyChanging("DefaultSupplierCode", value)) { _DefaultSupplierCode = value; OnPropertyChanged("DefaultSupplierCode"); } } }

    private String _ItemGroup;
    /// <summary>LN物料组编码(ERP下发；经物料组映射表自动归产品族)</summary>
    [DisplayName("LN物料组编码(ERP下发")]
    [Description("LN物料组编码(ERP下发；经物料组映射表自动归产品族)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ItemGroup", "LN物料组编码(ERP下发；经物料组映射表自动归产品族)", "")]
    public String ItemGroup { get => _ItemGroup; set { if (OnPropertyChanging("ItemGroup", value)) { _ItemGroup = value; OnPropertyChanged("ItemGroup"); } } }

    private Int32 _ProductFamilyId;
    /// <summary>产品族Id（0=未归属；外观/功能模板默认取产品族配置）</summary>
    [DisplayName("产品族Id（0=未归属")]
    [Description("产品族Id（0=未归属；外观/功能模板默认取产品族配置）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ProductFamilyId", "产品族Id（0=未归属；外观/功能模板默认取产品族配置）", "")]
    public Int32 ProductFamilyId { get => _ProductFamilyId; set { if (OnPropertyChanging("ProductFamilyId", value)) { _ProductFamilyId = value; OnPropertyChanged("ProductFamilyId"); } } }

    private Int32 _SpecFamilyId;
    /// <summary>规格族Id（0=未归属；测量模板默认取规格族配置）</summary>
    [DisplayName("规格族Id（0=未归属")]
    [Description("规格族Id（0=未归属；测量模板默认取规格族配置）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SpecFamilyId", "规格族Id（0=未归属；测量模板默认取规格族配置）", "")]
    public Int32 SpecFamilyId { get => _SpecFamilyId; set { if (OnPropertyChanging("SpecFamilyId", value)) { _SpecFamilyId = value; OnPropertyChanged("SpecFamilyId"); } } }

    private Int32 _DefaultVisualPlanId;
    /// <summary>外观模板例外指针（0=取产品族默认；锁定方案版本）</summary>
    [DisplayName("外观模板例外指针（0=取产品族默认")]
    [Description("外观模板例外指针（0=取产品族默认；锁定方案版本）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultVisualPlanId", "外观模板例外指针（0=取产品族默认；锁定方案版本）", "")]
    public Int32 DefaultVisualPlanId { get => _DefaultVisualPlanId; set { if (OnPropertyChanging("DefaultVisualPlanId", value)) { _DefaultVisualPlanId = value; OnPropertyChanged("DefaultVisualPlanId"); } } }

    private Int32 _DefaultFunctionPlanId;
    /// <summary>功能模板例外指针（0=取产品族默认；锁定方案版本）</summary>
    [DisplayName("功能模板例外指针（0=取产品族默认")]
    [Description("功能模板例外指针（0=取产品族默认；锁定方案版本）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultFunctionPlanId", "功能模板例外指针（0=取产品族默认；锁定方案版本）", "")]
    public Int32 DefaultFunctionPlanId { get => _DefaultFunctionPlanId; set { if (OnPropertyChanging("DefaultFunctionPlanId", value)) { _DefaultFunctionPlanId = value; OnPropertyChanged("DefaultFunctionPlanId"); } } }

    private Int32 _DefaultDimensionPlanId;
    /// <summary>测量模板例外指针（0=取规格族默认；锁定方案版本）</summary>
    [DisplayName("测量模板例外指针（0=取规格族默认")]
    [Description("测量模板例外指针（0=取规格族默认；锁定方案版本）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultDimensionPlanId", "测量模板例外指针（0=取规格族默认；锁定方案版本）", "")]
    public Int32 DefaultDimensionPlanId { get => _DefaultDimensionPlanId; set { if (OnPropertyChanging("DefaultDimensionPlanId", value)) { _DefaultDimensionPlanId = value; OnPropertyChanged("DefaultDimensionPlanId"); } } }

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
    /// <summary>更新时间</summary>
    [DisplayName("更新时间")]
    [Description("更新时间")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("UpdateTime", "更新时间", "")]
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
            "ItemName" => _ItemName,
            "Specification" => _Specification,
            "Unit" => _Unit,
            "DefaultSupplierCode" => _DefaultSupplierCode,
            "ItemGroup" => _ItemGroup,
            "ProductFamilyId" => _ProductFamilyId,
            "SpecFamilyId" => _SpecFamilyId,
            "DefaultVisualPlanId" => _DefaultVisualPlanId,
            "DefaultFunctionPlanId" => _DefaultFunctionPlanId,
            "DefaultDimensionPlanId" => _DefaultDimensionPlanId,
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
                case "ItemName": _ItemName = value?.ToString() ?? ""; break;
                case "Specification": _Specification = value?.ToString() ?? ""; break;
                case "Unit": _Unit = value?.ToString() ?? ""; break;
                case "DefaultSupplierCode": _DefaultSupplierCode = value?.ToString() ?? ""; break;
                case "ItemGroup": _ItemGroup = value?.ToString() ?? ""; break;
                case "ProductFamilyId": _ProductFamilyId = value.ToInt(); break;
                case "SpecFamilyId": _SpecFamilyId = value.ToInt(); break;
                case "DefaultVisualPlanId": _DefaultVisualPlanId = value.ToInt(); break;
                case "DefaultFunctionPlanId": _DefaultFunctionPlanId = value.ToInt(); break;
                case "DefaultDimensionPlanId": _DefaultDimensionPlanId = value.ToInt(); break;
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
    public static ItemMaster FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据料号（唯一键）查找</summary>
    /// <param name="itemCode">料号（唯一键）</param>
    /// <returns>实体对象</returns>
    public static ItemMaster FindByItemCode(String itemCode)
    {
        if (itemCode.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ItemCode.EqualIgnoreCase(itemCode));

        return Find(_.ItemCode == itemCode);
    }

    /// <summary>根据物料名称查找</summary>
    /// <param name="itemName">物料名称</param>
    /// <returns>实体列表</returns>
    public static IList<ItemMaster> FindAllByItemName(String itemName)
    {
        if (itemName.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ItemName.EqualIgnoreCase(itemName));

        return FindAll(_.ItemName == itemName);
    }

    /// <summary>根据产品族Id（0=未归属查找</summary>
    /// <param name="productFamilyId">产品族Id（0=未归属</param>
    /// <returns>实体列表</returns>
    public static IList<ItemMaster> FindAllByProductFamilyId(Int32 productFamilyId)
    {
        if (productFamilyId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ProductFamilyId == productFamilyId);

        return FindAll(_.ProductFamilyId == productFamilyId);
    }

    /// <summary>根据规格族Id（0=未归属查找</summary>
    /// <param name="specFamilyId">规格族Id（0=未归属</param>
    /// <returns>实体列表</returns>
    public static IList<ItemMaster> FindAllBySpecFamilyId(Int32 specFamilyId)
    {
        if (specFamilyId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.SpecFamilyId == specFamilyId);

        return FindAll(_.SpecFamilyId == specFamilyId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="itemCode">料号（唯一键）</param>
    /// <param name="itemName">物料名称</param>
    /// <param name="productFamilyId">产品族Id（0=未归属；外观/功能模板默认取产品族配置）</param>
    /// <param name="specFamilyId">规格族Id（0=未归属；测量模板默认取规格族配置）</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">更新时间开始</param>
    /// <param name="end">更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ItemMaster> Search(String itemCode, String itemName, Int32 productFamilyId, Int32 specFamilyId, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!itemCode.IsNullOrEmpty()) exp &= _.ItemCode == itemCode;
        if (!itemName.IsNullOrEmpty()) exp &= _.ItemName == itemName;
        if (productFamilyId >= 0) exp &= _.ProductFamilyId == productFamilyId;
        if (specFamilyId >= 0) exp &= _.SpecFamilyId == specFamilyId;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得物料主数据字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>料号（唯一键）</summary>
        public static readonly Field ItemCode = FindByName("ItemCode");

        /// <summary>物料名称</summary>
        public static readonly Field ItemName = FindByName("ItemName");

        /// <summary>规格</summary>
        public static readonly Field Specification = FindByName("Specification");

        /// <summary>单位</summary>
        public static readonly Field Unit = FindByName("Unit");

        /// <summary>默认供应商编码</summary>
        public static readonly Field DefaultSupplierCode = FindByName("DefaultSupplierCode");

        /// <summary>LN物料组编码(ERP下发；经物料组映射表自动归产品族)</summary>
        public static readonly Field ItemGroup = FindByName("ItemGroup");

        /// <summary>产品族Id（0=未归属；外观/功能模板默认取产品族配置）</summary>
        public static readonly Field ProductFamilyId = FindByName("ProductFamilyId");

        /// <summary>规格族Id（0=未归属；测量模板默认取规格族配置）</summary>
        public static readonly Field SpecFamilyId = FindByName("SpecFamilyId");

        /// <summary>外观模板例外指针（0=取产品族默认；锁定方案版本）</summary>
        public static readonly Field DefaultVisualPlanId = FindByName("DefaultVisualPlanId");

        /// <summary>功能模板例外指针（0=取产品族默认；锁定方案版本）</summary>
        public static readonly Field DefaultFunctionPlanId = FindByName("DefaultFunctionPlanId");

        /// <summary>测量模板例外指针（0=取规格族默认；锁定方案版本）</summary>
        public static readonly Field DefaultDimensionPlanId = FindByName("DefaultDimensionPlanId");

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

        /// <summary>更新时间</summary>
        public static readonly Field UpdateTime = FindByName("UpdateTime");

        /// <summary>最后更新IP</summary>
        public static readonly Field UpdateIP = FindByName("UpdateIP");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得物料主数据字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>料号（唯一键）</summary>
        public const String ItemCode = "ItemCode";

        /// <summary>物料名称</summary>
        public const String ItemName = "ItemName";

        /// <summary>规格</summary>
        public const String Specification = "Specification";

        /// <summary>单位</summary>
        public const String Unit = "Unit";

        /// <summary>默认供应商编码</summary>
        public const String DefaultSupplierCode = "DefaultSupplierCode";

        /// <summary>LN物料组编码(ERP下发；经物料组映射表自动归产品族)</summary>
        public const String ItemGroup = "ItemGroup";

        /// <summary>产品族Id（0=未归属；外观/功能模板默认取产品族配置）</summary>
        public const String ProductFamilyId = "ProductFamilyId";

        /// <summary>规格族Id（0=未归属；测量模板默认取规格族配置）</summary>
        public const String SpecFamilyId = "SpecFamilyId";

        /// <summary>外观模板例外指针（0=取产品族默认；锁定方案版本）</summary>
        public const String DefaultVisualPlanId = "DefaultVisualPlanId";

        /// <summary>功能模板例外指针（0=取产品族默认；锁定方案版本）</summary>
        public const String DefaultFunctionPlanId = "DefaultFunctionPlanId";

        /// <summary>测量模板例外指针（0=取规格族默认；锁定方案版本）</summary>
        public const String DefaultDimensionPlanId = "DefaultDimensionPlanId";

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

        /// <summary>更新时间</summary>
        public const String UpdateTime = "UpdateTime";

        /// <summary>最后更新IP</summary>
        public const String UpdateIP = "UpdateIP";
    }
    #endregion
}
