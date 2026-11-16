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

/// <summary>质检报告(按 RC Line/Sequence 逐份)</summary>
[Serializable]
[DataObject]
[Description("质检报告(按 RC Line/Sequence 逐份)")]
[BindIndex("IU_InspectReport_OrderID", true, "OrderID")]
[BindIndex("IX_InspectReport_RCNumber_RCLineNo", false, "RCNumber,RCLineNo")]
[BindTable("InspectReport", Description = "质检报告(按 RC Line/Sequence 逐份)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class InspectReport
{
    #region 属性
    private Int32 _ID;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("ID", "编号", "")]
    public Int32 ID { get => _ID; set { if (OnPropertyChanging("ID", value)) { _ID = value; OnPropertyChanged("ID"); } } }

    private Int32 _OrderID;
    /// <summary>检验单ID</summary>
    [DisplayName("检验单ID")]
    [Description("检验单ID")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderID", "检验单ID", "")]
    public Int32 OrderID { get => _OrderID; set { if (OnPropertyChanging("OrderID", value)) { _OrderID = value; OnPropertyChanged("OrderID"); } } }

    private String _ReportNo;
    /// <summary>报告编号</summary>
    [DisplayName("报告编号")]
    [Description("报告编号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("ReportNo", "报告编号", "")]
    public String ReportNo { get => _ReportNo; set { if (OnPropertyChanging("ReportNo", value)) { _ReportNo = value; OnPropertyChanged("ReportNo"); } } }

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

    private String _FilePathPdf;
    /// <summary>PDF路径</summary>
    [DisplayName("PDF路径")]
    [Description("PDF路径")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("FilePathPdf", "PDF路径", "")]
    public String FilePathPdf { get => _FilePathPdf; set { if (OnPropertyChanging("FilePathPdf", value)) { _FilePathPdf = value; OnPropertyChanged("FilePathPdf"); } } }

    private String _FilePathExcel;
    /// <summary>Excel路径</summary>
    [DisplayName("Excel路径")]
    [Description("Excel路径")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("FilePathExcel", "Excel路径", "")]
    public String FilePathExcel { get => _FilePathExcel; set { if (OnPropertyChanging("FilePathExcel", value)) { _FilePathExcel = value; OnPropertyChanged("FilePathExcel"); } } }

    private String _Generator;
    /// <summary>生成人</summary>
    [DisplayName("生成人")]
    [Description("生成人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Generator", "生成人", "")]
    public String Generator { get => _Generator; set { if (OnPropertyChanging("Generator", value)) { _Generator = value; OnPropertyChanged("Generator"); } } }

    private DateTime _GenerateTime;
    /// <summary>生成时间</summary>
    [DisplayName("生成时间")]
    [Description("生成时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("GenerateTime", "生成时间", "")]
    public DateTime GenerateTime { get => _GenerateTime; set { if (OnPropertyChanging("GenerateTime", value)) { _GenerateTime = value; OnPropertyChanged("GenerateTime"); } } }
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
            "OrderID" => _OrderID,
            "ReportNo" => _ReportNo,
            "RCNumber" => _RCNumber,
            "RCLineNo" => _RCLineNo,
            "PONumber" => _PONumber,
            "POLineNo" => _POLineNo,
            "SequenceNo" => _SequenceNo,
            "FilePathPdf" => _FilePathPdf,
            "FilePathExcel" => _FilePathExcel,
            "Generator" => _Generator,
            "GenerateTime" => _GenerateTime,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToInt(); break;
                case "OrderID": _OrderID = value.ToInt(); break;
                case "ReportNo": _ReportNo = Convert.ToString(value); break;
                case "RCNumber": _RCNumber = Convert.ToString(value); break;
                case "RCLineNo": _RCLineNo = value.ToInt(); break;
                case "PONumber": _PONumber = Convert.ToString(value); break;
                case "POLineNo": _POLineNo = Convert.ToString(value); break;
                case "SequenceNo": _SequenceNo = value.ToInt(); break;
                case "FilePathPdf": _FilePathPdf = Convert.ToString(value); break;
                case "FilePathExcel": _FilePathExcel = Convert.ToString(value); break;
                case "Generator": _Generator = Convert.ToString(value); break;
                case "GenerateTime": _GenerateTime = value.ToDateTime(); break;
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
    public static InspectReport FindByID(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据检验单ID查找</summary>
    /// <param name="orderId">检验单ID</param>
    /// <returns>实体对象</returns>
    public static InspectReport FindByOrderID(Int32 orderId)
    {
        if (orderId < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.OrderID == orderId);

        return Find(_.OrderID == orderId);
    }

    /// <summary>根据收货单号、收货单行号查找</summary>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <returns>实体列表</returns>
    public static IList<InspectReport> FindAllByRCNumberAndRCLineNo(String rCNumber, Int32 rCLineNo)
    {
        if (rCNumber.IsNullOrEmpty()) return [];
        if (rCLineNo < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.RCNumber.EqualIgnoreCase(rCNumber) && e.RCLineNo == rCLineNo);

        return FindAll(_.RCNumber == rCNumber & _.RCLineNo == rCLineNo);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单ID</param>
    /// <param name="rCNumber">收货单号</param>
    /// <param name="rCLineNo">收货单行号</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<InspectReport> Search(Int32 orderId, String rCNumber, Int32 rCLineNo, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderID == orderId;
        if (!rCNumber.IsNullOrEmpty()) exp &= _.RCNumber == rCNumber;
        if (rCLineNo >= 0) exp &= _.RCLineNo == rCLineNo;
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得质检报告(按RCLine_Sequence逐份)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>检验单ID</summary>
        public static readonly Field OrderID = FindByName("OrderID");

        /// <summary>报告编号</summary>
        public static readonly Field ReportNo = FindByName("ReportNo");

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

        /// <summary>PDF路径</summary>
        public static readonly Field FilePathPdf = FindByName("FilePathPdf");

        /// <summary>Excel路径</summary>
        public static readonly Field FilePathExcel = FindByName("FilePathExcel");

        /// <summary>生成人</summary>
        public static readonly Field Generator = FindByName("Generator");

        /// <summary>生成时间</summary>
        public static readonly Field GenerateTime = FindByName("GenerateTime");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得质检报告(按RCLine_Sequence逐份)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>检验单ID</summary>
        public const String OrderID = "OrderID";

        /// <summary>报告编号</summary>
        public const String ReportNo = "ReportNo";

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

        /// <summary>PDF路径</summary>
        public const String FilePathPdf = "FilePathPdf";

        /// <summary>Excel路径</summary>
        public const String FilePathExcel = "FilePathExcel";

        /// <summary>生成人</summary>
        public const String Generator = "Generator";

        /// <summary>生成时间</summary>
        public const String GenerateTime = "GenerateTime";
    }
    #endregion
}
