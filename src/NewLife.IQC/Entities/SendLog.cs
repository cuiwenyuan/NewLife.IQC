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

/// <summary>报告发送日志(发给供应商)</summary>
[Serializable]
[DataObject]
[Description("报告发送日志(发给供应商)")]
[BindIndex("IX_SendLog_OrderID", false, "OrderID")]
[BindIndex("IX_SendLog_SendTime", false, "SendTime")]
[BindTable("SendLog", Description = "报告发送日志(发给供应商)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class SendLog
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
    /// <summary>检验单编号</summary>
    [DisplayName("检验单编号")]
    [Description("检验单编号")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderID", "检验单编号", "")]
    public Int32 OrderID { get => _OrderID; set { if (OnPropertyChanging("OrderID", value)) { _OrderID = value; OnPropertyChanged("OrderID"); } } }

    private String _OrderNo;
    /// <summary>检验单号</summary>
    [DisplayName("检验单号")]
    [Description("检验单号")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("OrderNo", "检验单号", "")]
    public String OrderNo { get => _OrderNo; set { if (OnPropertyChanging("OrderNo", value)) { _OrderNo = value; OnPropertyChanged("OrderNo"); } } }

    private String _Channel;
    /// <summary>发送渠道：Screen/Email/Print</summary>
    [DisplayName("发送渠道")]
    [Description("发送渠道：Screen/Email/Print")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Channel", "发送渠道：Screen/Email/Print", "")]
    public String Channel { get => _Channel; set { if (OnPropertyChanging("Channel", value)) { _Channel = value; OnPropertyChanged("Channel"); } } }

    private String _Receiver;
    /// <summary>收件人(联系人姓名，多个以分号分隔)</summary>
    [DisplayName("收件人(联系人姓名")]
    [Description("收件人(联系人姓名，多个以分号分隔)")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("Receiver", "收件人(联系人姓名，多个以分号分隔)", "")]
    public String Receiver { get => _Receiver; set { if (OnPropertyChanging("Receiver", value)) { _Receiver = value; OnPropertyChanged("Receiver"); } } }

    private String _RecipientEmail;
    /// <summary>收件人邮箱(多个以分号分隔)</summary>
    [DisplayName("收件人邮箱(多个以分号分隔)")]
    [Description("收件人邮箱(多个以分号分隔)")]
    [DataObjectField(false, false, true, 300)]
    [BindColumn("RecipientEmail", "收件人邮箱(多个以分号分隔)", "")]
    public String RecipientEmail { get => _RecipientEmail; set { if (OnPropertyChanging("RecipientEmail", value)) { _RecipientEmail = value; OnPropertyChanged("RecipientEmail"); } } }

    private String _Subject;
    /// <summary>主题</summary>
    [DisplayName("主题")]
    [Description("主题")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("Subject", "主题", "")]
    public String Subject { get => _Subject; set { if (OnPropertyChanging("Subject", value)) { _Subject = value; OnPropertyChanged("Subject"); } } }

    private String _Sender;
    /// <summary>发送人</summary>
    [DisplayName("发送人")]
    [Description("发送人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Sender", "发送人", "")]
    public String Sender { get => _Sender; set { if (OnPropertyChanging("Sender", value)) { _Sender = value; OnPropertyChanged("Sender"); } } }

    private DateTime _SendTime;
    /// <summary>发送时间</summary>
    [DisplayName("发送时间")]
    [Description("发送时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("SendTime", "发送时间", "")]
    public DateTime SendTime { get => _SendTime; set { if (OnPropertyChanging("SendTime", value)) { _SendTime = value; OnPropertyChanged("SendTime"); } } }

    private String _Status;
    /// <summary>状态：Success/Fail</summary>
    [DisplayName("状态")]
    [Description("状态：Success/Fail")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Status", "状态：Success/Fail", "")]
    public String Status { get => _Status; set { if (OnPropertyChanging("Status", value)) { _Status = value; OnPropertyChanged("Status"); } } }

    private String _Message;
    /// <summary>结果说明(失败原因)</summary>
    [DisplayName("结果说明(失败原因)")]
    [Description("结果说明(失败原因)")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("Message", "结果说明(失败原因)", "")]
    public String Message { get => _Message; set { if (OnPropertyChanging("Message", value)) { _Message = value; OnPropertyChanged("Message"); } } }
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
            "OrderNo" => _OrderNo,
            "Channel" => _Channel,
            "Receiver" => _Receiver,
            "RecipientEmail" => _RecipientEmail,
            "Subject" => _Subject,
            "Sender" => _Sender,
            "SendTime" => _SendTime,
            "Status" => _Status,
            "Message" => _Message,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToInt(); break;
                case "OrderID": _OrderID = value.ToInt(); break;
                case "OrderNo": _OrderNo = Convert.ToString(value); break;
                case "Channel": _Channel = Convert.ToString(value); break;
                case "Receiver": _Receiver = Convert.ToString(value); break;
                case "RecipientEmail": _RecipientEmail = Convert.ToString(value); break;
                case "Subject": _Subject = Convert.ToString(value); break;
                case "Sender": _Sender = Convert.ToString(value); break;
                case "SendTime": _SendTime = value.ToDateTime(); break;
                case "Status": _Status = Convert.ToString(value); break;
                case "Message": _Message = Convert.ToString(value); break;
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
    public static SendLog FindByID(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据检验单编号查找</summary>
    /// <param name="orderId">检验单编号</param>
    /// <returns>实体列表</returns>
    public static IList<SendLog> FindAllByOrderID(Int32 orderId)
    {
        if (orderId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderID == orderId);

        return FindAll(_.OrderID == orderId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单编号</param>
    /// <param name="start">发送时间开始</param>
    /// <param name="end">发送时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<SendLog> Search(Int32 orderId, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderID == orderId;
        exp &= _.SendTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得报告发送日志(发给供应商)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>检验单编号</summary>
        public static readonly Field OrderID = FindByName("OrderID");

        /// <summary>检验单号</summary>
        public static readonly Field OrderNo = FindByName("OrderNo");

        /// <summary>发送渠道：Screen/Email/Print</summary>
        public static readonly Field Channel = FindByName("Channel");

        /// <summary>收件人(联系人姓名，多个以分号分隔)</summary>
        public static readonly Field Receiver = FindByName("Receiver");

        /// <summary>收件人邮箱(多个以分号分隔)</summary>
        public static readonly Field RecipientEmail = FindByName("RecipientEmail");

        /// <summary>主题</summary>
        public static readonly Field Subject = FindByName("Subject");

        /// <summary>发送人</summary>
        public static readonly Field Sender = FindByName("Sender");

        /// <summary>发送时间</summary>
        public static readonly Field SendTime = FindByName("SendTime");

        /// <summary>状态：Success/Fail</summary>
        public static readonly Field Status = FindByName("Status");

        /// <summary>结果说明(失败原因)</summary>
        public static readonly Field Message = FindByName("Message");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得报告发送日志(发给供应商)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>检验单编号</summary>
        public const String OrderID = "OrderID";

        /// <summary>检验单号</summary>
        public const String OrderNo = "OrderNo";

        /// <summary>发送渠道：Screen/Email/Print</summary>
        public const String Channel = "Channel";

        /// <summary>收件人(联系人姓名，多个以分号分隔)</summary>
        public const String Receiver = "Receiver";

        /// <summary>收件人邮箱(多个以分号分隔)</summary>
        public const String RecipientEmail = "RecipientEmail";

        /// <summary>主题</summary>
        public const String Subject = "Subject";

        /// <summary>发送人</summary>
        public const String Sender = "Sender";

        /// <summary>发送时间</summary>
        public const String SendTime = "SendTime";

        /// <summary>状态：Success/Fail</summary>
        public const String Status = "Status";

        /// <summary>结果说明(失败原因)</summary>
        public const String Message = "Message";
    }
    #endregion
}
