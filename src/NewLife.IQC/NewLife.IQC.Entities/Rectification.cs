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

/// <summary>整改记录(原因→临时措施→长期措施→下批验证的轻量闭环)</summary>
[Serializable]
[DataObject]
[Description("整改记录(原因→临时措施→长期措施→下批验证的轻量闭环)")]
[BindIndex("IX_IQC_Rectification_OrderId", false, "OrderId")]
[BindIndex("IX_IQC_Rectification_RCNumber_RCLineNo", false, "RCNumber,RCLineNo")]
[BindIndex("IX_IQC_Rectification_Status", false, "Status")]
[BindIndex("IX_IQC_Rectification_SupplierCode", false, "SupplierCode")]
[BindTable("IQC_Rectification", Description = "整改记录(原因→临时措施→长期措施→下批验证的轻量闭环)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class Rectification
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
    /// <summary>检验单Id(整改挂在不合格单上)</summary>
    [DisplayName("检验单Id(整改挂在不合格单上)")]
    [Description("检验单Id(整改挂在不合格单上)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderId", "检验单Id(整改挂在不合格单上)", "")]
    public Int32 OrderId { get => _OrderId; set { if (OnPropertyChanging("OrderId", value)) { _OrderId = value; OnPropertyChanged("OrderId"); } } }

    private String _OrderNo;
    /// <summary>检验单号(快照，台账展示用)</summary>
    [DisplayName("检验单号(快照")]
    [Description("检验单号(快照，台账展示用)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("OrderNo", "检验单号(快照，台账展示用)", "")]
    public String OrderNo { get => _OrderNo; set { if (OnPropertyChanging("OrderNo", value)) { _OrderNo = value; OnPropertyChanged("OrderNo"); } } }

    private String _RCNumber;
    /// <summary>收货单号(快照，复检带出按此聚合)</summary>
    [DisplayName("收货单号(快照")]
    [Description("收货单号(快照，复检带出按此聚合)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("RCNumber", "收货单号(快照，复检带出按此聚合)", "")]
    public String RCNumber { get => _RCNumber; set { if (OnPropertyChanging("RCNumber", value)) { _RCNumber = value; OnPropertyChanged("RCNumber"); } } }

    private Int32 _RCLineNo;
    /// <summary>收货单行号</summary>
    [DisplayName("收货单行号")]
    [Description("收货单行号")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("RCLineNo", "收货单行号", "")]
    public Int32 RCLineNo { get => _RCLineNo; set { if (OnPropertyChanging("RCLineNo", value)) { _RCLineNo = value; OnPropertyChanged("RCLineNo"); } } }

    private String _SupplierCode;
    /// <summary>供应商编码(快照)</summary>
    [DisplayName("供应商编码(快照)")]
    [Description("供应商编码(快照)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("SupplierCode", "供应商编码(快照)", "")]
    public String SupplierCode { get => _SupplierCode; set { if (OnPropertyChanging("SupplierCode", value)) { _SupplierCode = value; OnPropertyChanged("SupplierCode"); } } }

    private String _ItemCode;
    /// <summary>料号(快照)</summary>
    [DisplayName("料号(快照)")]
    [Description("料号(快照)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ItemCode", "料号(快照)", "")]
    public String ItemCode { get => _ItemCode; set { if (OnPropertyChanging("ItemCode", value)) { _ItemCode = value; OnPropertyChanged("ItemCode"); } } }

    private String _Cause;
    /// <summary>原因分析</summary>
    [DisplayName("原因分析")]
    [Description("原因分析")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("Cause", "原因分析", "")]
    public String Cause { get => _Cause; set { if (OnPropertyChanging("Cause", value)) { _Cause = value; OnPropertyChanged("Cause"); } } }

    private String _InterimAction;
    /// <summary>临时措施(本批如何处置)</summary>
    [DisplayName("临时措施(本批如何处置)")]
    [Description("临时措施(本批如何处置)")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("InterimAction", "临时措施(本批如何处置)", "")]
    public String InterimAction { get => _InterimAction; set { if (OnPropertyChanging("InterimAction", value)) { _InterimAction = value; OnPropertyChanged("InterimAction"); } } }

    private String _LongTermAction;
    /// <summary>长期措施(供应商整改方案)</summary>
    [DisplayName("长期措施(供应商整改方案)")]
    [Description("长期措施(供应商整改方案)")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("LongTermAction", "长期措施(供应商整改方案)", "")]
    public String LongTermAction { get => _LongTermAction; set { if (OnPropertyChanging("LongTermAction", value)) { _LongTermAction = value; OnPropertyChanged("LongTermAction"); } } }

    private String _Owner;
    /// <summary>责任人</summary>
    [DisplayName("责任人")]
    [Description("责任人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Owner", "责任人", "")]
    public String Owner { get => _Owner; set { if (OnPropertyChanging("Owner", value)) { _Owner = value; OnPropertyChanged("Owner"); } } }

    private DateTime _DueDate;
    /// <summary>要求完成日期</summary>
    [DisplayName("要求完成日期")]
    [Description("要求完成日期")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("DueDate", "要求完成日期", "")]
    public DateTime DueDate { get => _DueDate; set { if (OnPropertyChanging("DueDate", value)) { _DueDate = value; OnPropertyChanged("DueDate"); } } }

    private String _Status;
    /// <summary>状态：Open/Closed</summary>
    [DisplayName("状态")]
    [Description("状态：Open/Closed")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Status", "状态：Open/Closed", "")]
    public String Status { get => _Status; set { if (OnPropertyChanging("Status", value)) { _Status = value; OnPropertyChanged("Status"); } } }

    private String _VerifyBatchNo;
    /// <summary>验证批号(下批到货的生产批号)</summary>
    [DisplayName("验证批号(下批到货的生产批号)")]
    [Description("验证批号(下批到货的生产批号)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("VerifyBatchNo", "验证批号(下批到货的生产批号)", "")]
    public String VerifyBatchNo { get => _VerifyBatchNo; set { if (OnPropertyChanging("VerifyBatchNo", value)) { _VerifyBatchNo = value; OnPropertyChanged("VerifyBatchNo"); } } }

    private String _VerifyResult;
    /// <summary>验证结论：Pending/Pass/Fail</summary>
    [DisplayName("验证结论")]
    [Description("验证结论：Pending/Pass/Fail")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("VerifyResult", "验证结论：Pending/Pass/Fail", "")]
    public String VerifyResult { get => _VerifyResult; set { if (OnPropertyChanging("VerifyResult", value)) { _VerifyResult = value; OnPropertyChanged("VerifyResult"); } } }

    private DateTime _VerifyDate;
    /// <summary>验证日期</summary>
    [DisplayName("验证日期")]
    [Description("验证日期")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("VerifyDate", "验证日期", "")]
    public DateTime VerifyDate { get => _VerifyDate; set { if (OnPropertyChanging("VerifyDate", value)) { _VerifyDate = value; OnPropertyChanged("VerifyDate"); } } }

    private String _VerifyRemark;
    /// <summary>验证说明</summary>
    [DisplayName("验证说明")]
    [Description("验证说明")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("VerifyRemark", "验证说明", "")]
    public String VerifyRemark { get => _VerifyRemark; set { if (OnPropertyChanging("VerifyRemark", value)) { _VerifyRemark = value; OnPropertyChanged("VerifyRemark"); } } }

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
            "OrderNo" => _OrderNo,
            "RCNumber" => _RCNumber,
            "RCLineNo" => _RCLineNo,
            "SupplierCode" => _SupplierCode,
            "ItemCode" => _ItemCode,
            "Cause" => _Cause,
            "InterimAction" => _InterimAction,
            "LongTermAction" => _LongTermAction,
            "Owner" => _Owner,
            "DueDate" => _DueDate,
            "Status" => _Status,
            "VerifyBatchNo" => _VerifyBatchNo,
            "VerifyResult" => _VerifyResult,
            "VerifyDate" => _VerifyDate,
            "VerifyRemark" => _VerifyRemark,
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
                case "OrderNo": _OrderNo = value?.ToString() ?? ""; break;
                case "RCNumber": _RCNumber = value?.ToString() ?? ""; break;
                case "RCLineNo": _RCLineNo = value.ToInt(); break;
                case "SupplierCode": _SupplierCode = value?.ToString() ?? ""; break;
                case "ItemCode": _ItemCode = value?.ToString() ?? ""; break;
                case "Cause": _Cause = value?.ToString() ?? ""; break;
                case "InterimAction": _InterimAction = value?.ToString() ?? ""; break;
                case "LongTermAction": _LongTermAction = value?.ToString() ?? ""; break;
                case "Owner": _Owner = value?.ToString() ?? ""; break;
                case "DueDate": _DueDate = value.ToDateTime(); break;
                case "Status": _Status = value?.ToString() ?? ""; break;
                case "VerifyBatchNo": _VerifyBatchNo = value?.ToString() ?? ""; break;
                case "VerifyResult": _VerifyResult = value?.ToString() ?? ""; break;
                case "VerifyDate": _VerifyDate = value.ToDateTime(); break;
                case "VerifyRemark": _VerifyRemark = value?.ToString() ?? ""; break;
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
    public static Rectification FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据检验单Id(整改挂在不合格单上)查找</summary>
    /// <param name="orderId">检验单Id(整改挂在不合格单上)</param>
    /// <returns>实体列表</returns>
    public static IList<Rectification> FindAllByOrderId(Int32 orderId)
    {
        if (orderId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderId == orderId);

        return FindAll(_.OrderId == orderId);
    }

    /// <summary>根据收货单号(快照、收货单行号查找</summary>
    /// <param name="rCNumber">收货单号(快照</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <returns>实体列表</returns>
    public static IList<Rectification> FindAllByRCNumberAndRCLineNo(String rCNumber, Int32 rCLineNo)
    {
        if (rCNumber.IsNullOrEmpty()) return [];
        if (rCLineNo < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.RCNumber.EqualIgnoreCase(rCNumber) && e.RCLineNo == rCLineNo);

        return FindAll(_.RCNumber == rCNumber & _.RCLineNo == rCLineNo);
    }

    /// <summary>根据状态查找</summary>
    /// <param name="status">状态</param>
    /// <returns>实体列表</returns>
    public static IList<Rectification> FindAllByStatus(String status)
    {
        if (status.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.Status.EqualIgnoreCase(status));

        return FindAll(_.Status == status);
    }

    /// <summary>根据供应商编码(快照)查找</summary>
    /// <param name="supplierCode">供应商编码(快照)</param>
    /// <returns>实体列表</returns>
    public static IList<Rectification> FindAllBySupplierCode(String supplierCode)
    {
        if (supplierCode.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.SupplierCode.EqualIgnoreCase(supplierCode));

        return FindAll(_.SupplierCode == supplierCode);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单Id(整改挂在不合格单上)</param>
    /// <param name="rCNumber">收货单号(快照，复检带出按此聚合)</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <param name="supplierCode">供应商编码(快照)</param>
    /// <param name="status">状态：Open/Closed</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<Rectification> Search(Int32 orderId, String rCNumber, Int32 rCLineNo, String supplierCode, String status, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderId == orderId;
        if (!rCNumber.IsNullOrEmpty()) exp &= _.RCNumber == rCNumber;
        if (rCLineNo >= 0) exp &= _.RCLineNo == rCLineNo;
        if (!supplierCode.IsNullOrEmpty()) exp &= _.SupplierCode == supplierCode;
        if (!status.IsNullOrEmpty()) exp &= _.Status == status;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得整改记录(原因→临时措施→长期措施→下批验证的轻量闭环)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>检验单Id(整改挂在不合格单上)</summary>
        public static readonly Field OrderId = FindByName("OrderId");

        /// <summary>检验单号(快照，台账展示用)</summary>
        public static readonly Field OrderNo = FindByName("OrderNo");

        /// <summary>收货单号(快照，复检带出按此聚合)</summary>
        public static readonly Field RCNumber = FindByName("RCNumber");

        /// <summary>收货单行号</summary>
        public static readonly Field RCLineNo = FindByName("RCLineNo");

        /// <summary>供应商编码(快照)</summary>
        public static readonly Field SupplierCode = FindByName("SupplierCode");

        /// <summary>料号(快照)</summary>
        public static readonly Field ItemCode = FindByName("ItemCode");

        /// <summary>原因分析</summary>
        public static readonly Field Cause = FindByName("Cause");

        /// <summary>临时措施(本批如何处置)</summary>
        public static readonly Field InterimAction = FindByName("InterimAction");

        /// <summary>长期措施(供应商整改方案)</summary>
        public static readonly Field LongTermAction = FindByName("LongTermAction");

        /// <summary>责任人</summary>
        public static readonly Field Owner = FindByName("Owner");

        /// <summary>要求完成日期</summary>
        public static readonly Field DueDate = FindByName("DueDate");

        /// <summary>状态：Open/Closed</summary>
        public static readonly Field Status = FindByName("Status");

        /// <summary>验证批号(下批到货的生产批号)</summary>
        public static readonly Field VerifyBatchNo = FindByName("VerifyBatchNo");

        /// <summary>验证结论：Pending/Pass/Fail</summary>
        public static readonly Field VerifyResult = FindByName("VerifyResult");

        /// <summary>验证日期</summary>
        public static readonly Field VerifyDate = FindByName("VerifyDate");

        /// <summary>验证说明</summary>
        public static readonly Field VerifyRemark = FindByName("VerifyRemark");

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

    /// <summary>取得整改记录(原因→临时措施→长期措施→下批验证的轻量闭环)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>检验单Id(整改挂在不合格单上)</summary>
        public const String OrderId = "OrderId";

        /// <summary>检验单号(快照，台账展示用)</summary>
        public const String OrderNo = "OrderNo";

        /// <summary>收货单号(快照，复检带出按此聚合)</summary>
        public const String RCNumber = "RCNumber";

        /// <summary>收货单行号</summary>
        public const String RCLineNo = "RCLineNo";

        /// <summary>供应商编码(快照)</summary>
        public const String SupplierCode = "SupplierCode";

        /// <summary>料号(快照)</summary>
        public const String ItemCode = "ItemCode";

        /// <summary>原因分析</summary>
        public const String Cause = "Cause";

        /// <summary>临时措施(本批如何处置)</summary>
        public const String InterimAction = "InterimAction";

        /// <summary>长期措施(供应商整改方案)</summary>
        public const String LongTermAction = "LongTermAction";

        /// <summary>责任人</summary>
        public const String Owner = "Owner";

        /// <summary>要求完成日期</summary>
        public const String DueDate = "DueDate";

        /// <summary>状态：Open/Closed</summary>
        public const String Status = "Status";

        /// <summary>验证批号(下批到货的生产批号)</summary>
        public const String VerifyBatchNo = "VerifyBatchNo";

        /// <summary>验证结论：Pending/Pass/Fail</summary>
        public const String VerifyResult = "VerifyResult";

        /// <summary>验证日期</summary>
        public const String VerifyDate = "VerifyDate";

        /// <summary>验证说明</summary>
        public const String VerifyRemark = "VerifyRemark";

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
