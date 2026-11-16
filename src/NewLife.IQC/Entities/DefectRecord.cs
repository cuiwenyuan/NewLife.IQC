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

/// <summary>不合格描述(按 检验项+第几件 维度)</summary>
[Serializable]
[DataObject]
[Description("不合格描述(按 检验项+第几件 维度)")]
[BindIndex("IU_DefectRecord_OrderID_ItemID_PieceNo", true, "OrderID,ItemID,PieceNo")]
[BindTable("DefectRecord", Description = "不合格描述(按 检验项+第几件 维度)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class DefectRecord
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

    private Int32 _ItemID;
    /// <summary>检验项ID</summary>
    [DisplayName("检验项ID")]
    [Description("检验项ID")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ItemID", "检验项ID", "")]
    public Int32 ItemID { get => _ItemID; set { if (OnPropertyChanging("ItemID", value)) { _ItemID = value; OnPropertyChanged("ItemID"); } } }

    private Int32 _PieceNo;
    /// <summary>第几件</summary>
    [DisplayName("第几件")]
    [Description("第几件")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("PieceNo", "第几件", "")]
    public Int32 PieceNo { get => _PieceNo; set { if (OnPropertyChanging("PieceNo", value)) { _PieceNo = value; OnPropertyChanged("PieceNo"); } } }

    private String _Description;
    /// <summary>不合格描述</summary>
    [DisplayName("不合格描述")]
    [Description("不合格描述")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("Description", "不合格描述", "")]
    public String Description { get => _Description; set { if (OnPropertyChanging("Description", value)) { _Description = value; OnPropertyChanged("Description"); } } }

    private DateTime _CreateTime;
    /// <summary>创建时间</summary>
    [DisplayName("创建时间")]
    [Description("创建时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("CreateTime", "创建时间", "")]
    public DateTime CreateTime { get => _CreateTime; set { if (OnPropertyChanging("CreateTime", value)) { _CreateTime = value; OnPropertyChanged("CreateTime"); } } }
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
            "ItemID" => _ItemID,
            "PieceNo" => _PieceNo,
            "Description" => _Description,
            "CreateTime" => _CreateTime,
            _ => base[name]
        };
        set
        {
            switch (name)
            {
                case "ID": _ID = value.ToInt(); break;
                case "OrderID": _OrderID = value.ToInt(); break;
                case "ItemID": _ItemID = value.ToInt(); break;
                case "PieceNo": _PieceNo = value.ToInt(); break;
                case "Description": _Description = Convert.ToString(value); break;
                case "CreateTime": _CreateTime = value.ToDateTime(); break;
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
    public static DefectRecord FindByID(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.ID == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.ID == id);
    }

    /// <summary>根据检验单ID、检验项ID、第几件查找</summary>
    /// <param name="orderId">检验单ID</param>
    /// <param name="itemId">检验项ID</param>
    /// <param name="pieceNo">第几件</param>
    /// <returns>实体对象</returns>
    public static DefectRecord FindByOrderIDAndItemIDAndPieceNo(Int32 orderId, Int32 itemId, Int32 pieceNo)
    {
        if (orderId < 0) return null;
        if (itemId < 0) return null;
        if (pieceNo < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.OrderID == orderId && e.ItemID == itemId && e.PieceNo == pieceNo);

        return Find(_.OrderID == orderId & _.ItemID == itemId & _.PieceNo == pieceNo);
    }

    /// <summary>根据检验单ID查找</summary>
    /// <param name="orderId">检验单ID</param>
    /// <returns>实体列表</returns>
    public static IList<DefectRecord> FindAllByOrderID(Int32 orderId)
    {
        if (orderId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderID == orderId);

        return FindAll(_.OrderID == orderId);
    }

    /// <summary>根据检验单ID、检验项ID查找</summary>
    /// <param name="orderId">检验单ID</param>
    /// <param name="itemId">检验项ID</param>
    /// <returns>实体列表</returns>
    public static IList<DefectRecord> FindAllByOrderIDAndItemID(Int32 orderId, Int32 itemId)
    {
        if (orderId < 0) return [];
        if (itemId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderID == orderId && e.ItemID == itemId);

        return FindAll(_.OrderID == orderId & _.ItemID == itemId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单ID</param>
    /// <param name="itemId">检验项ID</param>
    /// <param name="pieceNo">第几件</param>
    /// <param name="start">创建时间开始</param>
    /// <param name="end">创建时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<DefectRecord> Search(Int32 orderId, Int32 itemId, Int32 pieceNo, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderID == orderId;
        if (itemId >= 0) exp &= _.ItemID == itemId;
        if (pieceNo >= 0) exp &= _.PieceNo == pieceNo;
        exp &= _.CreateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得不合格描述(按检验项+第几件维度)字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field ID = FindByName("ID");

        /// <summary>检验单ID</summary>
        public static readonly Field OrderID = FindByName("OrderID");

        /// <summary>检验项ID</summary>
        public static readonly Field ItemID = FindByName("ItemID");

        /// <summary>第几件</summary>
        public static readonly Field PieceNo = FindByName("PieceNo");

        /// <summary>不合格描述</summary>
        public static readonly Field Description = FindByName("Description");

        /// <summary>创建时间</summary>
        public static readonly Field CreateTime = FindByName("CreateTime");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得不合格描述(按检验项+第几件维度)字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String ID = "ID";

        /// <summary>检验单ID</summary>
        public const String OrderID = "OrderID";

        /// <summary>检验项ID</summary>
        public const String ItemID = "ItemID";

        /// <summary>第几件</summary>
        public const String PieceNo = "PieceNo";

        /// <summary>不合格描述</summary>
        public const String Description = "Description";

        /// <summary>创建时间</summary>
        public const String CreateTime = "CreateTime";
    }
    #endregion
}
