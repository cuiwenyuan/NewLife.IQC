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

/// <summary>收货单行(一一对应 PO Line 下的一个 Sequence)</summary>
[Serializable]
[DataObject]
[Description("收货单行(一一对应 PO Line 下的一个 Sequence)")]
[BindIndex("IU_IQC_ReceiptLine_RCNumber_RCLineNo", true, "RCNumber,RCLineNo")]
[BindIndex("IX_IQC_ReceiptLine_ReceiptId", false, "ReceiptId")]
[BindTable("IQC_ReceiptLine", Description = "收货单行(一一对应 PO Line 下的一个 Sequence)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class ReceiptLine
{
    #region 属性
    private Int32 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int32 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private Int32 _ReceiptId;
    /// <summary>收货单Id</summary>
    [DisplayName("收货单Id")]
    [Description("收货单Id")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ReceiptId", "收货单Id", "")]
    public Int32 ReceiptId { get => _ReceiptId; set { if (OnPropertyChanging("ReceiptId", value)) { _ReceiptId = value; OnPropertyChanged("ReceiptId"); } } }

    private String _RCNumber;
    /// <summary>收货单号</summary>
    [DisplayName("收货单号")]
    [Description("收货单号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("RCNumber", "收货单号", "")]
    public String RCNumber { get => _RCNumber; set { if (OnPropertyChanging("RCNumber", value)) { _RCNumber = value; OnPropertyChanged("RCNumber"); } } }

    private Int32 _RCLineNo;
    /// <summary>收货单行号</summary>
    [DisplayName("收货单行号")]
    [Description("收货单行号")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("RCLineNo", "收货单行号", "")]
    public Int32 RCLineNo { get => _RCLineNo; set { if (OnPropertyChanging("RCLineNo", value)) { _RCLineNo = value; OnPropertyChanged("RCLineNo"); } } }

    private String _PONumber;
    /// <summary>采购订单号</summary>
    [DisplayName("采购订单号")]
    [Description("采购订单号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("PONumber", "采购订单号", "")]
    public String PONumber { get => _PONumber; set { if (OnPropertyChanging("PONumber", value)) { _PONumber = value; OnPropertyChanged("PONumber"); } } }

    private String _POLineNo;
    /// <summary>采购订单行号</summary>
    [DisplayName("采购订单行号")]
    [Description("采购订单行号")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("POLineNo", "采购订单行号", "")]
    public String POLineNo { get => _POLineNo; set { if (OnPropertyChanging("POLineNo", value)) { _POLineNo = value; OnPropertyChanged("POLineNo"); } } }

    private Int32 _SequenceNo;
    /// <summary>到货序次</summary>
    [DisplayName("到货序次")]
    [Description("到货序次")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SequenceNo", "到货序次", "")]
    public Int32 SequenceNo { get => _SequenceNo; set { if (OnPropertyChanging("SequenceNo", value)) { _SequenceNo = value; OnPropertyChanged("SequenceNo"); } } }

    private String _ItemCode;
    /// <summary>料号</summary>
    [DisplayName("料号")]
    [Description("料号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ItemCode", "料号", "")]
    public String ItemCode { get => _ItemCode; set { if (OnPropertyChanging("ItemCode", value)) { _ItemCode = value; OnPropertyChanged("ItemCode"); } } }

    private String _ProductionBatchNo;
    /// <summary>生产批号(供应商生产批次，随行带入检验单)</summary>
    [DisplayName("生产批号(供应商生产批次")]
    [Description("生产批号(供应商生产批次，随行带入检验单)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ProductionBatchNo", "生产批号(供应商生产批次，随行带入检验单)", "")]
    public String ProductionBatchNo { get => _ProductionBatchNo; set { if (OnPropertyChanging("ProductionBatchNo", value)) { _ProductionBatchNo = value; OnPropertyChanged("ProductionBatchNo"); } } }

    private Int32 _PlanId;
    /// <summary>冻结的方案版本Id</summary>
    [DisplayName("冻结的方案版本Id")]
    [Description("冻结的方案版本Id")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("PlanId", "冻结的方案版本Id", "")]
    public Int32 PlanId { get => _PlanId; set { if (OnPropertyChanging("PlanId", value)) { _PlanId = value; OnPropertyChanged("PlanId"); } } }

    private Int32 _OrderQty;
    /// <summary>订单行数量</summary>
    [DisplayName("订单行数量")]
    [Description("订单行数量")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderQty", "订单行数量", "")]
    public Int32 OrderQty { get => _OrderQty; set { if (OnPropertyChanging("OrderQty", value)) { _OrderQty = value; OnPropertyChanged("OrderQty"); } } }

    private Int32 _ReceivedQty;
    /// <summary>本行实收数量</summary>
    [DisplayName("本行实收数量")]
    [Description("本行实收数量")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ReceivedQty", "本行实收数量", "")]
    public Int32 ReceivedQty { get => _ReceivedQty; set { if (OnPropertyChanging("ReceivedQty", value)) { _ReceivedQty = value; OnPropertyChanged("ReceivedQty"); } } }

    private Int32 _InspectCount;
    /// <summary>当前检验次数</summary>
    [DisplayName("当前检验次数")]
    [Description("当前检验次数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("InspectCount", "当前检验次数", "")]
    public Int32 InspectCount { get => _InspectCount; set { if (OnPropertyChanging("InspectCount", value)) { _InspectCount = value; OnPropertyChanged("InspectCount"); } } }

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
            "ReceiptId" => _ReceiptId,
            "RCNumber" => _RCNumber,
            "RCLineNo" => _RCLineNo,
            "PONumber" => _PONumber,
            "POLineNo" => _POLineNo,
            "SequenceNo" => _SequenceNo,
            "ItemCode" => _ItemCode,
            "ProductionBatchNo" => _ProductionBatchNo,
            "PlanId" => _PlanId,
            "OrderQty" => _OrderQty,
            "ReceivedQty" => _ReceivedQty,
            "InspectCount" => _InspectCount,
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
                case "ReceiptId": _ReceiptId = value.ToInt(); break;
                case "RCNumber": _RCNumber = value?.ToString() ?? ""; break;
                case "RCLineNo": _RCLineNo = value.ToInt(); break;
                case "PONumber": _PONumber = value?.ToString() ?? ""; break;
                case "POLineNo": _POLineNo = value?.ToString() ?? ""; break;
                case "SequenceNo": _SequenceNo = value.ToInt(); break;
                case "ItemCode": _ItemCode = value?.ToString() ?? ""; break;
                case "ProductionBatchNo": _ProductionBatchNo = value?.ToString() ?? ""; break;
                case "PlanId": _PlanId = value.ToInt(); break;
                case "OrderQty": _OrderQty = value.ToInt(); break;
                case "ReceivedQty": _ReceivedQty = value.ToInt(); break;
                case "InspectCount": _InspectCount = value.ToInt(); break;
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
    public static ReceiptLine FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据收货单号、收货单行号查找</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <returns>实体对象</returns>
    public static ReceiptLine FindByRCNumberAndRCLineNo(String rCNumber, Int32 rCLineNo)
    {
        if (rCNumber.IsNullOrEmpty()) return null;
        if (rCLineNo < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.RCNumber.EqualIgnoreCase(rCNumber) && e.RCLineNo == rCLineNo);

        return Find(_.RCNumber == rCNumber & _.RCLineNo == rCLineNo);
    }

    /// <summary>根据收货单号查找</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <returns>实体列表</returns>
    public static IList<ReceiptLine> FindAllByRCNumber(String rCNumber)
    {
        if (rCNumber.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.RCNumber.EqualIgnoreCase(rCNumber));

        return FindAll(_.RCNumber == rCNumber);
    }

    /// <summary>根据收货单Id查找</summary>
    /// <param name="receiptId">收货单Id</param>
    /// <returns>实体列表</returns>
    public static IList<ReceiptLine> FindAllByReceiptId(Int32 receiptId)
    {
        if (receiptId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ReceiptId == receiptId);

        return FindAll(_.ReceiptId == receiptId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="receiptId">收货单Id</param>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<ReceiptLine> Search(Int32 receiptId, String rCNumber, Int32 rCLineNo, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (receiptId >= 0) exp &= _.ReceiptId == receiptId;
        if (!rCNumber.IsNullOrEmpty()) exp &= _.RCNumber == rCNumber;
        if (rCLineNo >= 0) exp &= _.RCLineNo == rCLineNo;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得收货单行(一一对应POLine下的一个Sequence)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>收货单Id</summary>
        public static readonly Field ReceiptId = FindByName("ReceiptId");

        /// <summary>收货单号</summary>
        public static readonly Field RCNumber = FindByName("RCNumber");

        /// <summary>收货单行号</summary>
        public static readonly Field RCLineNo = FindByName("RCLineNo");

        /// <summary>采购订单号</summary>
        public static readonly Field PONumber = FindByName("PONumber");

        /// <summary>采购订单行号</summary>
        public static readonly Field POLineNo = FindByName("POLineNo");

        /// <summary>到货序次</summary>
        public static readonly Field SequenceNo = FindByName("SequenceNo");

        /// <summary>料号</summary>
        public static readonly Field ItemCode = FindByName("ItemCode");

        /// <summary>生产批号(供应商生产批次，随行带入检验单)</summary>
        public static readonly Field ProductionBatchNo = FindByName("ProductionBatchNo");

        /// <summary>冻结的方案版本Id</summary>
        public static readonly Field PlanId = FindByName("PlanId");

        /// <summary>订单行数量</summary>
        public static readonly Field OrderQty = FindByName("OrderQty");

        /// <summary>本行实收数量</summary>
        public static readonly Field ReceivedQty = FindByName("ReceivedQty");

        /// <summary>当前检验次数</summary>
        public static readonly Field InspectCount = FindByName("InspectCount");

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

    /// <summary>取得收货单行(一一对应POLine下的一个Sequence)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>收货单Id</summary>
        public const String ReceiptId = "ReceiptId";

        /// <summary>收货单号</summary>
        public const String RCNumber = "RCNumber";

        /// <summary>收货单行号</summary>
        public const String RCLineNo = "RCLineNo";

        /// <summary>采购订单号</summary>
        public const String PONumber = "PONumber";

        /// <summary>采购订单行号</summary>
        public const String POLineNo = "POLineNo";

        /// <summary>到货序次</summary>
        public const String SequenceNo = "SequenceNo";

        /// <summary>料号</summary>
        public const String ItemCode = "ItemCode";

        /// <summary>生产批号(供应商生产批次，随行带入检验单)</summary>
        public const String ProductionBatchNo = "ProductionBatchNo";

        /// <summary>冻结的方案版本Id</summary>
        public const String PlanId = "PlanId";

        /// <summary>订单行数量</summary>
        public const String OrderQty = "OrderQty";

        /// <summary>本行实收数量</summary>
        public const String ReceivedQty = "ReceivedQty";

        /// <summary>当前检验次数</summary>
        public const String InspectCount = "InspectCount";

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
