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

/// <summary>报告发送日志(发给供应商)</summary>
[Serializable]
[DataObject]
[Description("报告发送日志(发给供应商)")]
[BindIndex("IX_IQC_SendLog_OrderId", false, "OrderId")]
[BindIndex("IX_IQC_SendLog_SendTime", false, "SendTime")]
[BindTable("IQC_SendLog", Description = "报告发送日志(发给供应商)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class SendLog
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
    /// <summary>检验单编号</summary>
    [DisplayName("检验单编号")]
    [Description("检验单编号")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderId", "检验单编号", "")]
    public Int32 OrderId { get => _OrderId; set { if (OnPropertyChanging("OrderId", value)) { _OrderId = value; OnPropertyChanged("OrderId"); } } }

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
            "Channel" => _Channel,
            "Receiver" => _Receiver,
            "RecipientEmail" => _RecipientEmail,
            "Subject" => _Subject,
            "Sender" => _Sender,
            "SendTime" => _SendTime,
            "Status" => _Status,
            "Message" => _Message,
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
                case "Channel": _Channel = value?.ToString() ?? ""; break;
                case "Receiver": _Receiver = value?.ToString() ?? ""; break;
                case "RecipientEmail": _RecipientEmail = value?.ToString() ?? ""; break;
                case "Subject": _Subject = value?.ToString() ?? ""; break;
                case "Sender": _Sender = value?.ToString() ?? ""; break;
                case "SendTime": _SendTime = value.ToDateTime(); break;
                case "Status": _Status = value?.ToString() ?? ""; break;
                case "Message": _Message = value?.ToString() ?? ""; break;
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
    public static SendLog FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据检验单编号查找</summary>
    /// <param name="orderId">检验单编号</param>
    /// <returns>实体列表</returns>
    public static IList<SendLog> FindAllByOrderId(Int32 orderId)
    {
        if (orderId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderId == orderId);

        return FindAll(_.OrderId == orderId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单编号</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">发送时间开始</param>
    /// <param name="end">发送时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<SendLog> Search(Int32 orderId, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderId == orderId;
        if (enable != null) exp &= _.Enable == enable;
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
        public static readonly Field Id = FindByName("Id");

        /// <summary>检验单编号</summary>
        public static readonly Field OrderId = FindByName("OrderId");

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

    /// <summary>取得报告发送日志(发给供应商)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>检验单编号</summary>
        public const String OrderId = "OrderId";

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
