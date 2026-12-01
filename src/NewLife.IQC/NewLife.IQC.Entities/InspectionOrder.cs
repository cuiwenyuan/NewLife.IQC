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

/// <summary>检验单(一 RC Line = 一检验单；复检 InspectCount+1)</summary>
[Serializable]
[DataObject]
[Description("检验单(一 RC Line = 一检验单；复检 InspectCount+1)")]
[BindIndex("IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount", true, "RCNumber,RCLineNo,InspectCount")]
[BindIndex("IX_IQC_InspectionOrder_SupplierCode", false, "SupplierCode")]
[BindIndex("IX_IQC_InspectionOrder_Status", false, "Status")]
[BindIndex("IX_IQC_InspectionOrder_ProductionBatchNo", false, "ProductionBatchNo")]
[BindTable("IQC_InspectionOrder", Description = "检验单(一 RC Line = 一检验单；复检 InspectCount+1)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class InspectionOrder
{
    #region 属性
    private Int32 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int32 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private String _OrderNo;
    /// <summary>检验单号(业务)</summary>
    [DisplayName("检验单号(业务)")]
    [Description("检验单号(业务)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("OrderNo", "检验单号(业务)", "")]
    public String OrderNo { get => _OrderNo; set { if (OnPropertyChanging("OrderNo", value)) { _OrderNo = value; OnPropertyChanged("OrderNo"); } } }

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

    private Int32 _InspectCount;
    /// <summary>检验次数(同RC Line复检递增)</summary>
    [DisplayName("检验次数(同RCLine复检递增)")]
    [Description("检验次数(同RC Line复检递增)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("InspectCount", "检验次数(同RC Line复检递增)", "")]
    public Int32 InspectCount { get => _InspectCount; set { if (OnPropertyChanging("InspectCount", value)) { _InspectCount = value; OnPropertyChanged("InspectCount"); } } }

    private String _ItemCode;
    /// <summary>料号</summary>
    [DisplayName("料号")]
    [Description("料号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ItemCode", "料号", "")]
    public String ItemCode { get => _ItemCode; set { if (OnPropertyChanging("ItemCode", value)) { _ItemCode = value; OnPropertyChanged("ItemCode"); } } }

    private String _SupplierCode;
    /// <summary>供应商编码</summary>
    [DisplayName("供应商编码")]
    [Description("供应商编码")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("SupplierCode", "供应商编码", "")]
    public String SupplierCode { get => _SupplierCode; set { if (OnPropertyChanging("SupplierCode", value)) { _SupplierCode = value; OnPropertyChanged("SupplierCode"); } } }

    private String _ProductionBatchNo;
    /// <summary>生产批号(供应商生产批次，跨 RC 追溯)</summary>
    [DisplayName("生产批号(供应商生产批次")]
    [Description("生产批号(供应商生产批次，跨 RC 追溯)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ProductionBatchNo", "生产批号(供应商生产批次，跨 RC 追溯)", "")]
    public String ProductionBatchNo { get => _ProductionBatchNo; set { if (OnPropertyChanging("ProductionBatchNo", value)) { _ProductionBatchNo = value; OnPropertyChanged("ProductionBatchNo"); } } }

    private Int32 _PlanId;
    /// <summary>方案版本Id(快照引用，取三模板中第一个，兼容旧字段)</summary>
    [DisplayName("方案版本Id(快照引用")]
    [Description("方案版本Id(快照引用，取三模板中第一个，兼容旧字段)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("PlanId", "方案版本Id(快照引用，取三模板中第一个，兼容旧字段)", "")]
    public Int32 PlanId { get => _PlanId; set { if (OnPropertyChanging("PlanId", value)) { _PlanId = value; OnPropertyChanged("PlanId"); } } }

    private Int32 _PlanVersion;
    /// <summary>方案版本号(取三模板中第一个)</summary>
    [DisplayName("方案版本号(取三模板中第一个)")]
    [Description("方案版本号(取三模板中第一个)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("PlanVersion", "方案版本号(取三模板中第一个)", "")]
    public Int32 PlanVersion { get => _PlanVersion; set { if (OnPropertyChanging("PlanVersion", value)) { _PlanVersion = value; OnPropertyChanged("PlanVersion"); } } }

    private Int32 _VisualPlanId;
    /// <summary>外观模板版本Id(快照引用；0=该类不检)</summary>
    [DisplayName("外观模板版本Id(快照引用")]
    [Description("外观模板版本Id(快照引用；0=该类不检)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("VisualPlanId", "外观模板版本Id(快照引用；0=该类不检)", "")]
    public Int32 VisualPlanId { get => _VisualPlanId; set { if (OnPropertyChanging("VisualPlanId", value)) { _VisualPlanId = value; OnPropertyChanged("VisualPlanId"); } } }

    private Int32 _FunctionPlanId;
    /// <summary>功能模板版本Id(快照引用；0=该类不检)</summary>
    [DisplayName("功能模板版本Id(快照引用")]
    [Description("功能模板版本Id(快照引用；0=该类不检)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("FunctionPlanId", "功能模板版本Id(快照引用；0=该类不检)", "")]
    public Int32 FunctionPlanId { get => _FunctionPlanId; set { if (OnPropertyChanging("FunctionPlanId", value)) { _FunctionPlanId = value; OnPropertyChanged("FunctionPlanId"); } } }

    private Int32 _DimensionPlanId;
    /// <summary>测量模板版本Id(快照引用；0=该类不检)</summary>
    [DisplayName("测量模板版本Id(快照引用")]
    [Description("测量模板版本Id(快照引用；0=该类不检)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("DimensionPlanId", "测量模板版本Id(快照引用；0=该类不检)", "")]
    public Int32 DimensionPlanId { get => _DimensionPlanId; set { if (OnPropertyChanging("DimensionPlanId", value)) { _DimensionPlanId = value; OnPropertyChanged("DimensionPlanId"); } } }

    private String _SampleMode;
    /// <summary>抽样模式：Category/Unified</summary>
    [DisplayName("抽样模式")]
    [Description("抽样模式：Category/Unified")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("SampleMode", "抽样模式：Category/Unified", "")]
    public String SampleMode { get => _SampleMode; set { if (OnPropertyChanging("SampleMode", value)) { _SampleMode = value; OnPropertyChanged("SampleMode"); } } }

    private Int32 _SampleCountVisual;
    /// <summary>外观抽检数</summary>
    [DisplayName("外观抽检数")]
    [Description("外观抽检数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SampleCountVisual", "外观抽检数", "")]
    public Int32 SampleCountVisual { get => _SampleCountVisual; set { if (OnPropertyChanging("SampleCountVisual", value)) { _SampleCountVisual = value; OnPropertyChanged("SampleCountVisual"); } } }

    private Int32 _SampleCountDimension;
    /// <summary>尺寸抽检数</summary>
    [DisplayName("尺寸抽检数")]
    [Description("尺寸抽检数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SampleCountDimension", "尺寸抽检数", "")]
    public Int32 SampleCountDimension { get => _SampleCountDimension; set { if (OnPropertyChanging("SampleCountDimension", value)) { _SampleCountDimension = value; OnPropertyChanged("SampleCountDimension"); } } }

    private Int32 _SampleCountFunction;
    /// <summary>性能抽检数</summary>
    [DisplayName("性能抽检数")]
    [Description("性能抽检数")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SampleCountFunction", "性能抽检数", "")]
    public Int32 SampleCountFunction { get => _SampleCountFunction; set { if (OnPropertyChanging("SampleCountFunction", value)) { _SampleCountFunction = value; OnPropertyChanged("SampleCountFunction"); } } }

    private String _Status;
    /// <summary>状态：Pending/InProgress/Review/Completed/Voided</summary>
    [DisplayName("状态")]
    [Description("状态：Pending/InProgress/Review/Completed/Voided")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Status", "状态：Pending/InProgress/Review/Completed/Voided", "")]
    public String Status { get => _Status; set { if (OnPropertyChanging("Status", value)) { _Status = value; OnPropertyChanged("Status"); } } }

    private String _Disposition;
    /// <summary>结论：Accept/Reject/Concession/Pending</summary>
    [DisplayName("结论")]
    [Description("结论：Accept/Reject/Concession/Pending")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Disposition", "结论：Accept/Reject/Concession/Pending", "")]
    public String Disposition { get => _Disposition; set { if (OnPropertyChanging("Disposition", value)) { _Disposition = value; OnPropertyChanged("Disposition"); } } }

    private String _DispositionApprover;
    /// <summary>处置批准人(拒收/特采必填)</summary>
    [DisplayName("处置批准人(拒收_特采必填)")]
    [Description("处置批准人(拒收/特采必填)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("DispositionApprover", "处置批准人(拒收/特采必填)", "")]
    public String DispositionApprover { get => _DispositionApprover; set { if (OnPropertyChanging("DispositionApprover", value)) { _DispositionApprover = value; OnPropertyChanged("DispositionApprover"); } } }

    private DateTime _DispositionDate;
    /// <summary>处置日期</summary>
    [DisplayName("处置日期")]
    [Description("处置日期")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("DispositionDate", "处置日期", "")]
    public DateTime DispositionDate { get => _DispositionDate; set { if (OnPropertyChanging("DispositionDate", value)) { _DispositionDate = value; OnPropertyChanged("DispositionDate"); } } }

    private String _ConcessionScope;
    /// <summary>让步范围(订单号/数量，让步接收专填)</summary>
    [DisplayName("让步范围(订单号_数量")]
    [Description("让步范围(订单号/数量，让步接收专填)")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("ConcessionScope", "让步范围(订单号/数量，让步接收专填)", "")]
    public String ConcessionScope { get => _ConcessionScope; set { if (OnPropertyChanging("ConcessionScope", value)) { _ConcessionScope = value; OnPropertyChanged("ConcessionScope"); } } }

    private Boolean _IsolationRequired;
    /// <summary>让步件是否需隔离标识</summary>
    [DisplayName("让步件是否需隔离标识")]
    [Description("让步件是否需隔离标识")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsolationRequired", "让步件是否需隔离标识", "")]
    public Boolean IsolationRequired { get => _IsolationRequired; set { if (OnPropertyChanging("IsolationRequired", value)) { _IsolationRequired = value; OnPropertyChanged("IsolationRequired"); } } }

    private String _ExtraVerification;
    /// <summary>让步额外验证要求</summary>
    [DisplayName("让步额外验证要求")]
    [Description("让步额外验证要求")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("ExtraVerification", "让步额外验证要求", "")]
    public String ExtraVerification { get => _ExtraVerification; set { if (OnPropertyChanging("ExtraVerification", value)) { _ExtraVerification = value; OnPropertyChanged("ExtraVerification"); } } }

    private Boolean _SupplierActionRequired;
    /// <summary>是否要求供应商整改</summary>
    [DisplayName("是否要求供应商整改")]
    [Description("是否要求供应商整改")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SupplierActionRequired", "是否要求供应商整改", "")]
    public Boolean SupplierActionRequired { get => _SupplierActionRequired; set { if (OnPropertyChanging("SupplierActionRequired", value)) { _SupplierActionRequired = value; OnPropertyChanged("SupplierActionRequired"); } } }

    private Boolean _IsLocked;
    /// <summary>是否锁定(完成后true)</summary>
    [DisplayName("是否锁定(完成后true)")]
    [Description("是否锁定(完成后true)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("IsLocked", "是否锁定(完成后true)", "")]
    public Boolean IsLocked { get => _IsLocked; set { if (OnPropertyChanging("IsLocked", value)) { _IsLocked = value; OnPropertyChanged("IsLocked"); } } }

    private DateTime _SubmitTime;
    /// <summary>提交时间</summary>
    [DisplayName("提交时间")]
    [Description("提交时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("SubmitTime", "提交时间", "")]
    public DateTime SubmitTime { get => _SubmitTime; set { if (OnPropertyChanging("SubmitTime", value)) { _SubmitTime = value; OnPropertyChanged("SubmitTime"); } } }

    private String _OriginalOrderNo;
    /// <summary>原检验单号(复检单指向原单)</summary>
    [DisplayName("原检验单号(复检单指向原单)")]
    [Description("原检验单号(复检单指向原单)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("OriginalOrderNo", "原检验单号(复检单指向原单)", "")]
    public String OriginalOrderNo { get => _OriginalOrderNo; set { if (OnPropertyChanging("OriginalOrderNo", value)) { _OriginalOrderNo = value; OnPropertyChanged("OriginalOrderNo"); } } }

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
            "OrderNo" => _OrderNo,
            "RCNumber" => _RCNumber,
            "RCLineNo" => _RCLineNo,
            "PONumber" => _PONumber,
            "POLineNo" => _POLineNo,
            "SequenceNo" => _SequenceNo,
            "InspectCount" => _InspectCount,
            "ItemCode" => _ItemCode,
            "SupplierCode" => _SupplierCode,
            "ProductionBatchNo" => _ProductionBatchNo,
            "PlanId" => _PlanId,
            "PlanVersion" => _PlanVersion,
            "VisualPlanId" => _VisualPlanId,
            "FunctionPlanId" => _FunctionPlanId,
            "DimensionPlanId" => _DimensionPlanId,
            "SampleMode" => _SampleMode,
            "SampleCountVisual" => _SampleCountVisual,
            "SampleCountDimension" => _SampleCountDimension,
            "SampleCountFunction" => _SampleCountFunction,
            "Status" => _Status,
            "Disposition" => _Disposition,
            "DispositionApprover" => _DispositionApprover,
            "DispositionDate" => _DispositionDate,
            "ConcessionScope" => _ConcessionScope,
            "IsolationRequired" => _IsolationRequired,
            "ExtraVerification" => _ExtraVerification,
            "SupplierActionRequired" => _SupplierActionRequired,
            "IsLocked" => _IsLocked,
            "SubmitTime" => _SubmitTime,
            "OriginalOrderNo" => _OriginalOrderNo,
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
                case "OrderNo": _OrderNo = value?.ToString() ?? ""; break;
                case "RCNumber": _RCNumber = value?.ToString() ?? ""; break;
                case "RCLineNo": _RCLineNo = value.ToInt(); break;
                case "PONumber": _PONumber = value?.ToString() ?? ""; break;
                case "POLineNo": _POLineNo = value?.ToString() ?? ""; break;
                case "SequenceNo": _SequenceNo = value.ToInt(); break;
                case "InspectCount": _InspectCount = value.ToInt(); break;
                case "ItemCode": _ItemCode = value?.ToString() ?? ""; break;
                case "SupplierCode": _SupplierCode = value?.ToString() ?? ""; break;
                case "ProductionBatchNo": _ProductionBatchNo = value?.ToString() ?? ""; break;
                case "PlanId": _PlanId = value.ToInt(); break;
                case "PlanVersion": _PlanVersion = value.ToInt(); break;
                case "VisualPlanId": _VisualPlanId = value.ToInt(); break;
                case "FunctionPlanId": _FunctionPlanId = value.ToInt(); break;
                case "DimensionPlanId": _DimensionPlanId = value.ToInt(); break;
                case "SampleMode": _SampleMode = value?.ToString() ?? ""; break;
                case "SampleCountVisual": _SampleCountVisual = value.ToInt(); break;
                case "SampleCountDimension": _SampleCountDimension = value.ToInt(); break;
                case "SampleCountFunction": _SampleCountFunction = value.ToInt(); break;
                case "Status": _Status = value?.ToString() ?? ""; break;
                case "Disposition": _Disposition = value?.ToString() ?? ""; break;
                case "DispositionApprover": _DispositionApprover = value?.ToString() ?? ""; break;
                case "DispositionDate": _DispositionDate = value.ToDateTime(); break;
                case "ConcessionScope": _ConcessionScope = value?.ToString() ?? ""; break;
                case "IsolationRequired": _IsolationRequired = value.ToBoolean(); break;
                case "ExtraVerification": _ExtraVerification = value?.ToString() ?? ""; break;
                case "SupplierActionRequired": _SupplierActionRequired = value.ToBoolean(); break;
                case "IsLocked": _IsLocked = value.ToBoolean(); break;
                case "SubmitTime": _SubmitTime = value.ToDateTime(); break;
                case "OriginalOrderNo": _OriginalOrderNo = value?.ToString() ?? ""; break;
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
    public static InspectionOrder FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据收货单号、收货单行号、检验次数(同RCLine复检递增)查找</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <param name="inspectCount">检验次数(同RCLine复检递增)</param>
    /// <returns>实体对象</returns>
    public static InspectionOrder FindByRCNumberAndRCLineNoAndInspectCount(String rCNumber, Int32 rCLineNo, Int32 inspectCount)
    {
        if (rCNumber.IsNullOrEmpty()) return null;
        if (rCLineNo < 0) return null;
        if (inspectCount < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.RCNumber.EqualIgnoreCase(rCNumber) && e.RCLineNo == rCLineNo && e.InspectCount == inspectCount);

        return Find(_.RCNumber == rCNumber & _.RCLineNo == rCLineNo & _.InspectCount == inspectCount);
    }

    /// <summary>根据收货单号查找</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <returns>实体列表</returns>
    public static IList<InspectionOrder> FindAllByRCNumber(String rCNumber)
    {
        if (rCNumber.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.RCNumber.EqualIgnoreCase(rCNumber));

        return FindAll(_.RCNumber == rCNumber);
    }

    /// <summary>根据收货单号、收货单行号查找</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <returns>实体列表</returns>
    public static IList<InspectionOrder> FindAllByRCNumberAndRCLineNo(String rCNumber, Int32 rCLineNo)
    {
        if (rCNumber.IsNullOrEmpty()) return [];
        if (rCLineNo < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.RCNumber.EqualIgnoreCase(rCNumber) && e.RCLineNo == rCLineNo);

        return FindAll(_.RCNumber == rCNumber & _.RCLineNo == rCLineNo);
    }

    /// <summary>根据供应商编码查找</summary>
    /// <param name="supplierCode">供应商编码</param>
    /// <returns>实体列表</returns>
    public static IList<InspectionOrder> FindAllBySupplierCode(String supplierCode)
    {
        if (supplierCode.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.SupplierCode.EqualIgnoreCase(supplierCode));

        return FindAll(_.SupplierCode == supplierCode);
    }

    /// <summary>根据状态查找</summary>
    /// <param name="status">状态</param>
    /// <returns>实体列表</returns>
    public static IList<InspectionOrder> FindAllByStatus(String status)
    {
        if (status.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.Status.EqualIgnoreCase(status));

        return FindAll(_.Status == status);
    }

    /// <summary>根据生产批号(供应商生产批次查找</summary>
    /// <param name="productionBatchNo">生产批号(供应商生产批次</param>
    /// <returns>实体列表</returns>
    public static IList<InspectionOrder> FindAllByProductionBatchNo(String productionBatchNo)
    {
        if (productionBatchNo.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.ProductionBatchNo.EqualIgnoreCase(productionBatchNo));

        return FindAll(_.ProductionBatchNo == productionBatchNo);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <param name="inspectCount">检验次数(同RC Line复检递增)</param>
    /// <param name="supplierCode">供应商编码</param>
    /// <param name="productionBatchNo">生产批号(供应商生产批次，跨 RC 追溯)</param>
    /// <param name="status">状态：Pending/InProgress/Review/Completed/Voided</param>
    /// <param name="isolationRequired">让步件是否需隔离标识</param>
    /// <param name="supplierActionRequired">是否要求供应商整改</param>
    /// <param name="isLocked">是否锁定(完成后true)</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<InspectionOrder> Search(String rCNumber, Int32 rCLineNo, Int32 inspectCount, String supplierCode, String productionBatchNo, String status, Boolean? isolationRequired, Boolean? supplierActionRequired, Boolean? isLocked, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!rCNumber.IsNullOrEmpty()) exp &= _.RCNumber == rCNumber;
        if (rCLineNo >= 0) exp &= _.RCLineNo == rCLineNo;
        if (inspectCount >= 0) exp &= _.InspectCount == inspectCount;
        if (!supplierCode.IsNullOrEmpty()) exp &= _.SupplierCode == supplierCode;
        if (!productionBatchNo.IsNullOrEmpty()) exp &= _.ProductionBatchNo == productionBatchNo;
        if (!status.IsNullOrEmpty()) exp &= _.Status == status;
        if (isolationRequired != null) exp &= _.IsolationRequired == isolationRequired;
        if (supplierActionRequired != null) exp &= _.SupplierActionRequired == supplierActionRequired;
        if (isLocked != null) exp &= _.IsLocked == isLocked;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得检验单(一RCLine=一检验单字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>检验单号(业务)</summary>
        public static readonly Field OrderNo = FindByName("OrderNo");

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

        /// <summary>检验次数(同RC Line复检递增)</summary>
        public static readonly Field InspectCount = FindByName("InspectCount");

        /// <summary>料号</summary>
        public static readonly Field ItemCode = FindByName("ItemCode");

        /// <summary>供应商编码</summary>
        public static readonly Field SupplierCode = FindByName("SupplierCode");

        /// <summary>生产批号(供应商生产批次，跨 RC 追溯)</summary>
        public static readonly Field ProductionBatchNo = FindByName("ProductionBatchNo");

        /// <summary>方案版本Id(快照引用，取三模板中第一个，兼容旧字段)</summary>
        public static readonly Field PlanId = FindByName("PlanId");

        /// <summary>方案版本号(取三模板中第一个)</summary>
        public static readonly Field PlanVersion = FindByName("PlanVersion");

        /// <summary>外观模板版本Id(快照引用；0=该类不检)</summary>
        public static readonly Field VisualPlanId = FindByName("VisualPlanId");

        /// <summary>功能模板版本Id(快照引用；0=该类不检)</summary>
        public static readonly Field FunctionPlanId = FindByName("FunctionPlanId");

        /// <summary>测量模板版本Id(快照引用；0=该类不检)</summary>
        public static readonly Field DimensionPlanId = FindByName("DimensionPlanId");

        /// <summary>抽样模式：Category/Unified</summary>
        public static readonly Field SampleMode = FindByName("SampleMode");

        /// <summary>外观抽检数</summary>
        public static readonly Field SampleCountVisual = FindByName("SampleCountVisual");

        /// <summary>尺寸抽检数</summary>
        public static readonly Field SampleCountDimension = FindByName("SampleCountDimension");

        /// <summary>性能抽检数</summary>
        public static readonly Field SampleCountFunction = FindByName("SampleCountFunction");

        /// <summary>状态：Pending/InProgress/Review/Completed/Voided</summary>
        public static readonly Field Status = FindByName("Status");

        /// <summary>结论：Accept/Reject/Concession/Pending</summary>
        public static readonly Field Disposition = FindByName("Disposition");

        /// <summary>处置批准人(拒收/特采必填)</summary>
        public static readonly Field DispositionApprover = FindByName("DispositionApprover");

        /// <summary>处置日期</summary>
        public static readonly Field DispositionDate = FindByName("DispositionDate");

        /// <summary>让步范围(订单号/数量，让步接收专填)</summary>
        public static readonly Field ConcessionScope = FindByName("ConcessionScope");

        /// <summary>让步件是否需隔离标识</summary>
        public static readonly Field IsolationRequired = FindByName("IsolationRequired");

        /// <summary>让步额外验证要求</summary>
        public static readonly Field ExtraVerification = FindByName("ExtraVerification");

        /// <summary>是否要求供应商整改</summary>
        public static readonly Field SupplierActionRequired = FindByName("SupplierActionRequired");

        /// <summary>是否锁定(完成后true)</summary>
        public static readonly Field IsLocked = FindByName("IsLocked");

        /// <summary>提交时间</summary>
        public static readonly Field SubmitTime = FindByName("SubmitTime");

        /// <summary>原检验单号(复检单指向原单)</summary>
        public static readonly Field OriginalOrderNo = FindByName("OriginalOrderNo");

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

    /// <summary>取得检验单(一RCLine=一检验单字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>检验单号(业务)</summary>
        public const String OrderNo = "OrderNo";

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

        /// <summary>检验次数(同RC Line复检递增)</summary>
        public const String InspectCount = "InspectCount";

        /// <summary>料号</summary>
        public const String ItemCode = "ItemCode";

        /// <summary>供应商编码</summary>
        public const String SupplierCode = "SupplierCode";

        /// <summary>生产批号(供应商生产批次，跨 RC 追溯)</summary>
        public const String ProductionBatchNo = "ProductionBatchNo";

        /// <summary>方案版本Id(快照引用，取三模板中第一个，兼容旧字段)</summary>
        public const String PlanId = "PlanId";

        /// <summary>方案版本号(取三模板中第一个)</summary>
        public const String PlanVersion = "PlanVersion";

        /// <summary>外观模板版本Id(快照引用；0=该类不检)</summary>
        public const String VisualPlanId = "VisualPlanId";

        /// <summary>功能模板版本Id(快照引用；0=该类不检)</summary>
        public const String FunctionPlanId = "FunctionPlanId";

        /// <summary>测量模板版本Id(快照引用；0=该类不检)</summary>
        public const String DimensionPlanId = "DimensionPlanId";

        /// <summary>抽样模式：Category/Unified</summary>
        public const String SampleMode = "SampleMode";

        /// <summary>外观抽检数</summary>
        public const String SampleCountVisual = "SampleCountVisual";

        /// <summary>尺寸抽检数</summary>
        public const String SampleCountDimension = "SampleCountDimension";

        /// <summary>性能抽检数</summary>
        public const String SampleCountFunction = "SampleCountFunction";

        /// <summary>状态：Pending/InProgress/Review/Completed/Voided</summary>
        public const String Status = "Status";

        /// <summary>结论：Accept/Reject/Concession/Pending</summary>
        public const String Disposition = "Disposition";

        /// <summary>处置批准人(拒收/特采必填)</summary>
        public const String DispositionApprover = "DispositionApprover";

        /// <summary>处置日期</summary>
        public const String DispositionDate = "DispositionDate";

        /// <summary>让步范围(订单号/数量，让步接收专填)</summary>
        public const String ConcessionScope = "ConcessionScope";

        /// <summary>让步件是否需隔离标识</summary>
        public const String IsolationRequired = "IsolationRequired";

        /// <summary>让步额外验证要求</summary>
        public const String ExtraVerification = "ExtraVerification";

        /// <summary>是否要求供应商整改</summary>
        public const String SupplierActionRequired = "SupplierActionRequired";

        /// <summary>是否锁定(完成后true)</summary>
        public const String IsLocked = "IsLocked";

        /// <summary>提交时间</summary>
        public const String SubmitTime = "SubmitTime";

        /// <summary>原检验单号(复检单指向原单)</summary>
        public const String OriginalOrderNo = "OriginalOrderNo";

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
