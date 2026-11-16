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

/// <summary>不合格处置记录(二期，JSON 扩展)</summary>
[Serializable]
[DataObject]
[Description("不合格处置记录(二期，JSON 扩展)")]
[BindIndex("IX_DisposalRecord_OrderID", false, "OrderID")]
[BindTable("DisposalRecord", Description = "不合格处置记录(二期，JSON 扩展)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class DisposalRecord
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

    private String _DispositionType;
    /// <summary>处置方式：Return/Concession/Sort/Rework/Scrap</summary>
    [DisplayName("处置方式")]
    [Description("处置方式：Return/Concession/Sort/Rework/Scrap")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("DispositionType", "处置方式：Return/Concession/Sort/Rework/Scrap", "")]
    public String DispositionType { get => _DispositionType; set { if (OnPropertyChanging("DispositionType", value)) { _DispositionType = value; OnPropertyChanged("DispositionType"); } } }

    private String _Opinion;
    /// <summary>处置意见</summary>
    [DisplayName("处置意见")]
    [Description("处置意见")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("Opinion", "处置意见", "")]
    public String Opinion { get => _Opinion; set { if (OnPropertyChanging("Opinion", value)) { _Opinion = value; OnPropertyChanged("Opinion"); } } }

    private String _Handler;
    /// <summary>处理人</summary>
    [DisplayName("处理人")]
    [Description("处理人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Handler", "处理人", "")]
    public String Handler { get => _Handler; set { if (OnPropertyChanging("Handler", value)) { _Handler = value; OnPropertyChanged("Handler"); } } }

    private DateTime _HandleTime;
    /// <summary>处理时间</summary>
    [DisplayName("处理时间")]
    [Description("处理时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("HandleTime", "处理时间", "")]
    public DateTime HandleTime { get => _HandleTime; set { if (OnPropertyChanging("HandleTime", value)) { _HandleTime = value; OnPropertyChanged("HandleTime"); } } }

    private String _ExtJson;
    /// <summary>扩展JSON(二期不同选项不同字段)</summary>
    [DisplayName("扩展JSON(二期不同选项不同字段)")]
    [Description("扩展JSON(二期不同选项不同字段)")]
    [DataObjectField(false, false, true, 1000)]
    [BindColumn("ExtJson", "扩展JSON(二期不同选项不同字段)", "")]
    public String ExtJson { get => _ExtJson; set { if (OnPropertyChanging("ExtJson", value)) { _ExtJson = value; OnPropertyChanged("ExtJson"); } } }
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
            "DispositionType" => _DispositionType,
            "Opinion" => _Opinion,
            "Handler" => _Handler,
            "HandleTime" => _HandleTime,
            "ExtJson" => _ExtJson,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToInt(); break;
                case "OrderID": _OrderID = value.ToInt(); break;
                case "DispositionType": _DispositionType = Convert.ToString(value); break;
                case "Opinion": _Opinion = Convert.ToString(value); break;
                case "Handler": _Handler = Convert.ToString(value); break;
                case "HandleTime": _HandleTime = value.ToDateTime(); break;
                case "ExtJson": _ExtJson = Convert.ToString(value); break;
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
    public static DisposalRecord FindByID(Int32 id)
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
    /// <returns>实体列表</returns>
    public static IList<DisposalRecord> FindAllByOrderID(Int32 orderId)
    {
        if (orderId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderID == orderId);

        return FindAll(_.OrderID == orderId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单ID</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<DisposalRecord> Search(Int32 orderId, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderID == orderId;
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得不合格处置记录(二期字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>检验单ID</summary>
        public static readonly Field OrderID = FindByName("OrderID");

        /// <summary>处置方式：Return/Concession/Sort/Rework/Scrap</summary>
        public static readonly Field DispositionType = FindByName("DispositionType");

        /// <summary>处置意见</summary>
        public static readonly Field Opinion = FindByName("Opinion");

        /// <summary>处理人</summary>
        public static readonly Field Handler = FindByName("Handler");

        /// <summary>处理时间</summary>
        public static readonly Field HandleTime = FindByName("HandleTime");

        /// <summary>扩展JSON(二期不同选项不同字段)</summary>
        public static readonly Field ExtJson = FindByName("ExtJson");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得不合格处置记录(二期字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>检验单ID</summary>
        public const String OrderID = "OrderID";

        /// <summary>处置方式：Return/Concession/Sort/Rework/Scrap</summary>
        public const String DispositionType = "DispositionType";

        /// <summary>处置意见</summary>
        public const String Opinion = "Opinion";

        /// <summary>处理人</summary>
        public const String Handler = "Handler";

        /// <summary>处理时间</summary>
        public const String HandleTime = "HandleTime";

        /// <summary>扩展JSON(二期不同选项不同字段)</summary>
        public const String ExtJson = "ExtJson";
    }
    #endregion
}
