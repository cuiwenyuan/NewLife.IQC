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

/// <summary>仓库收货单(检验单触发源，API-00 幂等键=ExternalReceiptId)</summary>
[Serializable]
[DataObject]
[Description("仓库收货单(检验单触发源，API-00 幂等键=ExternalReceiptId)")]
[BindIndex("IU_IQC_Receipt_RCNumber", true, "RCNumber")]
[BindIndex("IX_IQC_Receipt_ExternalReceiptId", false, "ExternalReceiptId")]
[BindIndex("IX_IQC_Receipt_SupplierCode", false, "SupplierCode")]
[BindTable("IQC_Receipt", Description = "仓库收货单(检验单触发源，API-00 幂等键=ExternalReceiptId)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class Receipt
{
    #region 属性
    private Int32 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int32 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private String _RCNumber;
    /// <summary>收货单号</summary>
    [DisplayName("收货单号")]
    [Description("收货单号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("RCNumber", "收货单号", "")]
    public String RCNumber { get => _RCNumber; set { if (OnPropertyChanging("RCNumber", value)) { _RCNumber = value; OnPropertyChanged("RCNumber"); } } }

    private String _PONumber;
    /// <summary>采购订单号</summary>
    [DisplayName("采购订单号")]
    [Description("采购订单号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("PONumber", "采购订单号", "")]
    public String PONumber { get => _PONumber; set { if (OnPropertyChanging("PONumber", value)) { _PONumber = value; OnPropertyChanged("PONumber"); } } }

    private String _SupplierCode;
    /// <summary>供应商编码</summary>
    [DisplayName("供应商编码")]
    [Description("供应商编码")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("SupplierCode", "供应商编码", "")]
    public String SupplierCode { get => _SupplierCode; set { if (OnPropertyChanging("SupplierCode", value)) { _SupplierCode = value; OnPropertyChanged("SupplierCode"); } } }

    private Int32 _ReceivedQty;
    /// <summary>实收总数量</summary>
    [DisplayName("实收总数量")]
    [Description("实收总数量")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ReceivedQty", "实收总数量", "")]
    public Int32 ReceivedQty { get => _ReceivedQty; set { if (OnPropertyChanging("ReceivedQty", value)) { _ReceivedQty = value; OnPropertyChanged("ReceivedQty"); } } }

    private DateTime _ReceiptDate;
    /// <summary>收货日期</summary>
    [DisplayName("收货日期")]
    [Description("收货日期")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("ReceiptDate", "收货日期", "")]
    public DateTime ReceiptDate { get => _ReceiptDate; set { if (OnPropertyChanging("ReceiptDate", value)) { _ReceiptDate = value; OnPropertyChanged("ReceiptDate"); } } }

    private String _Status;
    /// <summary>状态：Pending/Voided</summary>
    [DisplayName("状态")]
    [Description("状态：Pending/Voided")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Status", "状态：Pending/Voided", "")]
    public String Status { get => _Status; set { if (OnPropertyChanging("Status", value)) { _Status = value; OnPropertyChanged("Status"); } } }

    private String _ExternalReceiptId;
    /// <summary>外部单据标识(幂等键)</summary>
    [DisplayName("外部单据标识(幂等键)")]
    [Description("外部单据标识(幂等键)")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("ExternalReceiptId", "外部单据标识(幂等键)", "")]
    public String ExternalReceiptId { get => _ExternalReceiptId; set { if (OnPropertyChanging("ExternalReceiptId", value)) { _ExternalReceiptId = value; OnPropertyChanged("ExternalReceiptId"); } } }

    private String _Source;
    /// <summary>来源：Api/Manual</summary>
    [DisplayName("来源")]
    [Description("来源：Api/Manual")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Source", "来源：Api/Manual", "")]
    public String Source { get => _Source; set { if (OnPropertyChanging("Source", value)) { _Source = value; OnPropertyChanged("Source"); } } }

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
            "RCNumber" => _RCNumber,
            "PONumber" => _PONumber,
            "SupplierCode" => _SupplierCode,
            "ReceivedQty" => _ReceivedQty,
            "ReceiptDate" => _ReceiptDate,
            "Status" => _Status,
            "ExternalReceiptId" => _ExternalReceiptId,
            "Source" => _Source,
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
                case "RCNumber": _RCNumber = value?.ToString() ?? ""; break;
                case "PONumber": _PONumber = value?.ToString() ?? ""; break;
                case "SupplierCode": _SupplierCode = value?.ToString() ?? ""; break;
                case "ReceivedQty": _ReceivedQty = value.ToInt(); break;
                case "ReceiptDate": _ReceiptDate = value.ToDateTime(); break;
                case "Status": _Status = value?.ToString() ?? ""; break;
                case "ExternalReceiptId": _ExternalReceiptId = value?.ToString() ?? ""; break;
                case "Source": _Source = value?.ToString() ?? ""; break;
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
    public static Receipt FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据收货单号查找</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <returns>实体对象</returns>
    public static Receipt FindByRCNumber(String rCNumber)
    {
        if (rCNumber.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.RCNumber.EqualIgnoreCase(rCNumber));

        return Find(_.RCNumber == rCNumber);
    }

    /// <summary>根据外部单据标识(幂等键)查找</summary>
    /// <param name="externalReceiptId">外部单据标识(幂等键)</param>
    /// <returns>实体列表</returns>
    public static IList<Receipt> FindAllByExternalReceiptId(String externalReceiptId)
    {
        if (externalReceiptId.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ExternalReceiptId.EqualIgnoreCase(externalReceiptId));

        return FindAll(_.ExternalReceiptId == externalReceiptId);
    }

    /// <summary>根据供应商编码查找</summary>
    /// <param name="supplierCode">供应商编码</param>
    /// <returns>实体列表</returns>
    public static IList<Receipt> FindAllBySupplierCode(String supplierCode)
    {
        if (supplierCode.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.SupplierCode.EqualIgnoreCase(supplierCode));

        return FindAll(_.SupplierCode == supplierCode);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="supplierCode">供应商编码</param>
    /// <param name="externalReceiptId">外部单据标识(幂等键)</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<Receipt> Search(String rCNumber, String supplierCode, String externalReceiptId, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!rCNumber.IsNullOrEmpty()) exp &= _.RCNumber == rCNumber;
        if (!supplierCode.IsNullOrEmpty()) exp &= _.SupplierCode == supplierCode;
        if (!externalReceiptId.IsNullOrEmpty()) exp &= _.ExternalReceiptId == externalReceiptId;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得仓库收货单(检验单触发源字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>收货单号</summary>
        public static readonly Field RCNumber = FindByName("RCNumber");

        /// <summary>采购订单号</summary>
        public static readonly Field PONumber = FindByName("PONumber");

        /// <summary>供应商编码</summary>
        public static readonly Field SupplierCode = FindByName("SupplierCode");

        /// <summary>实收总数量</summary>
        public static readonly Field ReceivedQty = FindByName("ReceivedQty");

        /// <summary>收货日期</summary>
        public static readonly Field ReceiptDate = FindByName("ReceiptDate");

        /// <summary>状态：Pending/Voided</summary>
        public static readonly Field Status = FindByName("Status");

        /// <summary>外部单据标识(幂等键)</summary>
        public static readonly Field ExternalReceiptId = FindByName("ExternalReceiptId");

        /// <summary>来源：Api/Manual</summary>
        public static readonly Field Source = FindByName("Source");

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

    /// <summary>取得仓库收货单(检验单触发源字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>收货单号</summary>
        public const String RCNumber = "RCNumber";

        /// <summary>采购订单号</summary>
        public const String PONumber = "PONumber";

        /// <summary>供应商编码</summary>
        public const String SupplierCode = "SupplierCode";

        /// <summary>实收总数量</summary>
        public const String ReceivedQty = "ReceivedQty";

        /// <summary>收货日期</summary>
        public const String ReceiptDate = "ReceiptDate";

        /// <summary>状态：Pending/Voided</summary>
        public const String Status = "Status";

        /// <summary>外部单据标识(幂等键)</summary>
        public const String ExternalReceiptId = "ExternalReceiptId";

        /// <summary>来源：Api/Manual</summary>
        public const String Source = "Source";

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
