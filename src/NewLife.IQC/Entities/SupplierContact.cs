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

/// <summary>供应商联系人(本地维护，同步不覆盖)</summary>
[Serializable]
[DataObject]
[Description("供应商联系人(本地维护，同步不覆盖)")]
[BindIndex("IX_SupplierContact_SupplierCode", false, "SupplierCode")]
[BindTable("SupplierContact", Description = "供应商联系人(本地维护，同步不覆盖)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class SupplierContact
{
    #region 属性
    private Int32 _ID;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("ID", "编号", "")]
    public Int32 ID { get => _ID; set { if (OnPropertyChanging("ID", value)) { _ID = value; OnPropertyChanged("ID"); } } }

    private String _SupplierCode;
    /// <summary>供应商编码</summary>
    [DisplayName("供应商编码")]
    [Description("供应商编码")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("SupplierCode", "供应商编码", "")]
    public String SupplierCode { get => _SupplierCode; set { if (OnPropertyChanging("SupplierCode", value)) { _SupplierCode = value; OnPropertyChanged("SupplierCode"); } } }

    private String _ContactName;
    /// <summary>联系人</summary>
    [DisplayName("联系人")]
    [Description("联系人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ContactName", "联系人", "")]
    public String ContactName { get => _ContactName; set { if (OnPropertyChanging("ContactName", value)) { _ContactName = value; OnPropertyChanged("ContactName"); } } }

    private String _Email;
    /// <summary>邮箱(发报告用)</summary>
    [DisplayName("邮箱(发报告用)")]
    [Description("邮箱(发报告用)")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("Email", "邮箱(发报告用)", "")]
    public String Email { get => _Email; set { if (OnPropertyChanging("Email", value)) { _Email = value; OnPropertyChanged("Email"); } } }

    private String _Phone;
    /// <summary>电话</summary>
    [DisplayName("电话")]
    [Description("电话")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Phone", "电话", "")]
    public String Phone { get => _Phone; set { if (OnPropertyChanging("Phone", value)) { _Phone = value; OnPropertyChanged("Phone"); } } }

    private Boolean _IsPrimary;
    /// <summary>是否主联系人</summary>
    [DisplayName("是否主联系人")]
    [Description("是否主联系人")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsPrimary", "是否主联系人", "")]
    public Boolean IsPrimary { get => _IsPrimary; set { if (OnPropertyChanging("IsPrimary", value)) { _IsPrimary = value; OnPropertyChanged("IsPrimary"); } } }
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
            "SupplierCode" => _SupplierCode,
            "ContactName" => _ContactName,
            "Email" => _Email,
            "Phone" => _Phone,
            "IsPrimary" => _IsPrimary,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToInt(); break;
                case "SupplierCode": _SupplierCode = Convert.ToString(value); break;
                case "ContactName": _ContactName = Convert.ToString(value); break;
                case "Email": _Email = Convert.ToString(value); break;
                case "Phone": _Phone = Convert.ToString(value); break;
                case "IsPrimary": _IsPrimary = value.ToBoolean(); break;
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
    public static SupplierContact FindByID(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据供应商编码查找</summary>
    /// <param name="supplierCode">供应商编码</param>
    /// <returns>实体列表</returns>
    public static IList<SupplierContact> FindAllBySupplierCode(String supplierCode)
    {
        if (supplierCode.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.SupplierCode.EqualIgnoreCase(supplierCode));

        return FindAll(_.SupplierCode == supplierCode);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="supplierCode">供应商编码</param>
    /// <param name="isPrimary">是否主联系人</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<SupplierContact> Search(String supplierCode, Boolean? isPrimary, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!supplierCode.IsNullOrEmpty()) exp &= _.SupplierCode == supplierCode;
        if (isPrimary != null) exp &= _.IsPrimary == isPrimary;
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得供应商联系人(本地维护字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>供应商编码</summary>
        public static readonly Field SupplierCode = FindByName("SupplierCode");

        /// <summary>联系人</summary>
        public static readonly Field ContactName = FindByName("ContactName");

        /// <summary>邮箱(发报告用)</summary>
        public static readonly Field Email = FindByName("Email");

        /// <summary>电话</summary>
        public static readonly Field Phone = FindByName("Phone");

        /// <summary>是否主联系人</summary>
        public static readonly Field IsPrimary = FindByName("IsPrimary");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得供应商联系人(本地维护字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>供应商编码</summary>
        public const String SupplierCode = "SupplierCode";

        /// <summary>联系人</summary>
        public const String ContactName = "ContactName";

        /// <summary>邮箱(发报告用)</summary>
        public const String Email = "Email";

        /// <summary>电话</summary>
        public const String Phone = "Phone";

        /// <summary>是否主联系人</summary>
        public const String IsPrimary = "IsPrimary";
    }
    #endregion
}
