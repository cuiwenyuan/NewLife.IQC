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
[BindIndex("IX_Material_MaterialName", false, "MaterialName")]
[BindTable("Material", Description = "物料主数据", ConnName = "Default", DbType = DatabaseType.None)]
public partial class Material
{
    #region 属性
    private String _MaterialCode;
    /// <summary>物料编码（自然键）</summary>
    [DisplayName("物料编码（自然键）")]
    [Description("物料编码（自然键）")]
    [DataObjectField(true, false, true, 50)]
    [BindColumn("MaterialCode", "物料编码（自然键）", "")]
    public String MaterialCode { get => _MaterialCode; set { if (OnPropertyChanging("MaterialCode", value)) { _MaterialCode = value; OnPropertyChanged("MaterialCode"); } } }

    private String _MaterialName;
    /// <summary>物料名称</summary>
    [DisplayName("物料名称")]
    [Description("物料名称")]
    [DataObjectField(false, false, false, 100)]
    [BindColumn("MaterialName", "物料名称", "")]
    public String MaterialName { get => _MaterialName; set { if (OnPropertyChanging("MaterialName", value)) { _MaterialName = value; OnPropertyChanged("MaterialName"); } } }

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

    private Boolean _IsActive;
    /// <summary>是否启用</summary>
    [DisplayName("是否启用")]
    [Description("是否启用")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsActive", "是否启用", "")]
    public Boolean IsActive { get => _IsActive; set { if (OnPropertyChanging("IsActive", value)) { _IsActive = value; OnPropertyChanged("IsActive"); } } }

    private DateTime _CreateTime;
    /// <summary>创建时间</summary>
    [DisplayName("创建时间")]
    [Description("创建时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("CreateTime", "创建时间", "")]
    public DateTime CreateTime { get => _CreateTime; set { if (OnPropertyChanging("CreateTime", value)) { _CreateTime = value; OnPropertyChanged("CreateTime"); } } }

    private DateTime _UpdateTime;
    /// <summary>更新时间</summary>
    [DisplayName("更新时间")]
    [Description("更新时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("UpdateTime", "更新时间", "")]
    public DateTime UpdateTime { get => _UpdateTime; set { if (OnPropertyChanging("UpdateTime", value)) { _UpdateTime = value; OnPropertyChanged("UpdateTime"); } } }
    #endregion

    #region 获取/设置 字段值
    /// <summary>获取/设置 字段值</summary>
    /// <param name="name">字段名</param>
    /// <returns></returns>
    public override Object this[String name]
    {
        get => name switch
        {
            "MaterialCode" => _MaterialCode,
            "MaterialName" => _MaterialName,
            "Specification" => _Specification,
            "Unit" => _Unit,
            "DefaultSupplierCode" => _DefaultSupplierCode,
            "IsActive" => _IsActive,
            "CreateTime" => _CreateTime,
            "UpdateTime" => _UpdateTime,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "MaterialCode": _MaterialCode = Convert.ToString(value); break;
                case "MaterialName": _MaterialName = Convert.ToString(value); break;
                case "Specification": _Specification = Convert.ToString(value); break;
                case "Unit": _Unit = Convert.ToString(value); break;
                case "DefaultSupplierCode": _DefaultSupplierCode = Convert.ToString(value); break;
                case "IsActive": _IsActive = value.ToBoolean(); break;
                case "CreateTime": _CreateTime = value.ToDateTime(); break;
                case "UpdateTime": _UpdateTime = value.ToDateTime(); break;
                default: base[name] = value; break;
            }
        }
    }
    #endregion

    #region 关联映射
    #endregion

    #region 扩展查询
    /// <summary>根据物料编码（自然键）查找</summary>
    /// <param name="materialCode">物料编码（自然键）</param>
    /// <returns>实体对象</returns>
    public static Material FindByMaterialCode(String materialCode)
    {
        if (materialCode.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.MaterialCode.EqualIgnoreCase(materialCode));

        // 单对象缓存
        return Meta.SingleCache[materialCode];

        //return Find(_.MaterialCode == materialCode);
    }

    /// <summary>根据物料名称查找</summary>
    /// <param name="materialName">物料名称</param>
    /// <returns>实体列表</returns>
    public static IList<Material> FindAllByMaterialName(String materialName)
    {
        if (materialName.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.MaterialName.EqualIgnoreCase(materialName));

        return FindAll(_.MaterialName == materialName);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="materialName">物料名称</param>
    /// <param name="isActive">是否启用</param>
    /// <param name="start">更新时间开始</param>
    /// <param name="end">更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<Material> Search(String materialName, Boolean? isActive, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!materialName.IsNullOrEmpty()) exp &= _.MaterialName == materialName;
        if (isActive != null) exp &= _.IsActive == isActive;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得物料主数据字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>物料编码（自然键）</summary>
        public static readonly Field MaterialCode = FindByName("MaterialCode");

        /// <summary>物料名称</summary>
        public static readonly Field MaterialName = FindByName("MaterialName");

        /// <summary>规格</summary>
        public static readonly Field Specification = FindByName("Specification");

        /// <summary>单位</summary>
        public static readonly Field Unit = FindByName("Unit");

        /// <summary>默认供应商编码</summary>
        public static readonly Field DefaultSupplierCode = FindByName("DefaultSupplierCode");

        /// <summary>是否启用</summary>
        public static readonly Field IsActive = FindByName("IsActive");

        /// <summary>创建时间</summary>
        public static readonly Field CreateTime = FindByName("CreateTime");

        /// <summary>更新时间</summary>
        public static readonly Field UpdateTime = FindByName("UpdateTime");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得物料主数据字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>物料编码（自然键）</summary>
        public const String MaterialCode = "MaterialCode";

        /// <summary>物料名称</summary>
        public const String MaterialName = "MaterialName";

        /// <summary>规格</summary>
        public const String Specification = "Specification";

        /// <summary>单位</summary>
        public const String Unit = "Unit";

        /// <summary>默认供应商编码</summary>
        public const String DefaultSupplierCode = "DefaultSupplierCode";

        /// <summary>是否启用</summary>
        public const String IsActive = "IsActive";

        /// <summary>创建时间</summary>
        public const String CreateTime = "CreateTime";

        /// <summary>更新时间</summary>
        public const String UpdateTime = "UpdateTime";
    }
    #endregion
}
