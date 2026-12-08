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

/// <summary>产品分类(检验员维护；承载三张默认模板，Doc/13 v2.0)</summary>
[Serializable]
[DataObject]
[Description("产品分类(检验员维护；承载三张默认模板，Doc/13 v2.0)")]
[BindIndex("IU_IQC_ItemCategory_Name", true, "Name")]
[BindTable("IQC_ItemCategory", Description = "产品分类(检验员维护；承载三张默认模板，Doc/13 v2.0)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ItemCategory
{
    #region 属性
    private Int32 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int32 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private String _Name;
    /// <summary>分类名称（唯一键，即业务码；无独立编码）</summary>
    [DisplayName("分类名称（唯一键")]
    [Description("分类名称（唯一键，即业务码；无独立编码）")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("Name", "分类名称（唯一键，即业务码；无独立编码）", "", Master = true)]
    public String Name { get => _Name; set { if (OnPropertyChanging("Name", value)) { _Name = value; OnPropertyChanged("Name"); } } }

    private Int32 _DefaultVisualPlanId;
    /// <summary>默认外观模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
    [DisplayName("默认外观模板Id（指向IQC_InspectPlan")]
    [Description("默认外观模板Id（指向 IQC_InspectPlan.Id，0=该类不检）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultVisualPlanId", "默认外观模板Id（指向 IQC_InspectPlan.Id，0=该类不检）", "")]
    public Int32 DefaultVisualPlanId { get => _DefaultVisualPlanId; set { if (OnPropertyChanging("DefaultVisualPlanId", value)) { _DefaultVisualPlanId = value; OnPropertyChanged("DefaultVisualPlanId"); } } }

    private Int32 _DefaultDimensionPlanId;
    /// <summary>默认尺寸模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
    [DisplayName("默认尺寸模板Id（指向IQC_InspectPlan")]
    [Description("默认尺寸模板Id（指向 IQC_InspectPlan.Id，0=该类不检）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultDimensionPlanId", "默认尺寸模板Id（指向 IQC_InspectPlan.Id，0=该类不检）", "")]
    public Int32 DefaultDimensionPlanId { get => _DefaultDimensionPlanId; set { if (OnPropertyChanging("DefaultDimensionPlanId", value)) { _DefaultDimensionPlanId = value; OnPropertyChanged("DefaultDimensionPlanId"); } } }

    private Int32 _DefaultFunctionPlanId;
    /// <summary>默认功能模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
    [DisplayName("默认功能模板Id（指向IQC_InspectPlan")]
    [Description("默认功能模板Id（指向 IQC_InspectPlan.Id，0=该类不检）")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DefaultFunctionPlanId", "默认功能模板Id（指向 IQC_InspectPlan.Id，0=该类不检）", "")]
    public Int32 DefaultFunctionPlanId { get => _DefaultFunctionPlanId; set { if (OnPropertyChanging("DefaultFunctionPlanId", value)) { _DefaultFunctionPlanId = value; OnPropertyChanged("DefaultFunctionPlanId"); } } }

    private String _Remark;
    /// <summary>备注</summary>
    [DisplayName("备注")]
    [Description("备注")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("Remark", "备注", "")]
    public String Remark { get => _Remark; set { if (OnPropertyChanging("Remark", value)) { _Remark = value; OnPropertyChanged("Remark"); } } }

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
            "Name" => _Name,
            "DefaultVisualPlanId" => _DefaultVisualPlanId,
            "DefaultDimensionPlanId" => _DefaultDimensionPlanId,
            "DefaultFunctionPlanId" => _DefaultFunctionPlanId,
            "Remark" => _Remark,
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
                case "Name": _Name = value?.ToString() ?? ""; break;
                case "DefaultVisualPlanId": _DefaultVisualPlanId = value.ToInt(); break;
                case "DefaultDimensionPlanId": _DefaultDimensionPlanId = value.ToInt(); break;
                case "DefaultFunctionPlanId": _DefaultFunctionPlanId = value.ToInt(); break;
                case "Remark": _Remark = value?.ToString() ?? ""; break;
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
    public static ItemCategory FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据分类名称（唯一键查找</summary>
    /// <param name="name">分类名称（唯一键</param>
    /// <returns>实体对象</returns>
    public static ItemCategory FindByName(String name)
    {
        if (name.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Name.EqualIgnoreCase(name));

        // 单对象缓存
        return Meta.SingleCache.GetItemWithSlaveKey(name) as ItemCategory;

        //return Find(_.Name == name);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ItemCategory> Search(Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得产品分类(检验员维护字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>分类名称（唯一键，即业务码；无独立编码）</summary>
        public static readonly Field Name = FindByName("Name");

        /// <summary>默认外观模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
        public static readonly Field DefaultVisualPlanId = FindByName("DefaultVisualPlanId");

        /// <summary>默认尺寸模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
        public static readonly Field DefaultDimensionPlanId = FindByName("DefaultDimensionPlanId");

        /// <summary>默认功能模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
        public static readonly Field DefaultFunctionPlanId = FindByName("DefaultFunctionPlanId");

        /// <summary>备注</summary>
        public static readonly Field Remark = FindByName("Remark");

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

    /// <summary>取得产品分类(检验员维护字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>分类名称（唯一键，即业务码；无独立编码）</summary>
        public const String Name = "Name";

        /// <summary>默认外观模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
        public const String DefaultVisualPlanId = "DefaultVisualPlanId";

        /// <summary>默认尺寸模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
        public const String DefaultDimensionPlanId = "DefaultDimensionPlanId";

        /// <summary>默认功能模板Id（指向 IQC_InspectPlan.Id，0=该类不检）</summary>
        public const String DefaultFunctionPlanId = "DefaultFunctionPlanId";

        /// <summary>备注</summary>
        public const String Remark = "Remark";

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
