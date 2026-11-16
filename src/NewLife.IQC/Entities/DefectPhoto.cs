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

/// <summary>缺陷照片(逐件级，可多张)</summary>
[Serializable]
[DataObject]
[Description("缺陷照片(逐件级，可多张)")]
[BindIndex("IU_DefectPhoto_OrderID_ItemID_PieceNo_SeqInPiece", true, "OrderID,ItemID,PieceNo,SeqInPiece")]
[BindIndex("IX_DefectPhoto_OrderID", false, "OrderID")]
[BindTable("DefectPhoto", Description = "缺陷照片(逐件级，可多张)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class DefectPhoto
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

    private Int32 _SeqInPiece;
    /// <summary>同一件内第几张</summary>
    [DisplayName("同一件内第几张")]
    [Description("同一件内第几张")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("SeqInPiece", "同一件内第几张", "")]
    public Int32 SeqInPiece { get => _SeqInPiece; set { if (OnPropertyChanging("SeqInPiece", value)) { _SeqInPiece = value; OnPropertyChanged("SeqInPiece"); } } }

    private String _FileName;
    /// <summary>文件名</summary>
    [DisplayName("文件名")]
    [Description("文件名")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("FileName", "文件名", "")]
    public String FileName { get => _FileName; set { if (OnPropertyChanging("FileName", value)) { _FileName = value; OnPropertyChanged("FileName"); } } }

    private String _FilePath;
    /// <summary>相对路径(落本地磁盘)</summary>
    [DisplayName("相对路径(落本地磁盘)")]
    [Description("相对路径(落本地磁盘)")]
    [DataObjectField(false, false, true, 500)]
    [BindColumn("FilePath", "相对路径(落本地磁盘)", "")]
    public String FilePath { get => _FilePath; set { if (OnPropertyChanging("FilePath", value)) { _FilePath = value; OnPropertyChanged("FilePath"); } } }

    private String _Uploader;
    /// <summary>上传人</summary>
    [DisplayName("上传人")]
    [Description("上传人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Uploader", "上传人", "")]
    public String Uploader { get => _Uploader; set { if (OnPropertyChanging("Uploader", value)) { _Uploader = value; OnPropertyChanged("Uploader"); } } }

    private DateTime _UploadTime;
    /// <summary>上传时间</summary>
    [DisplayName("上传时间")]
    [Description("上传时间")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("UploadTime", "上传时间", "")]
    public DateTime UploadTime { get => _UploadTime; set { if (OnPropertyChanging("UploadTime", value)) { _UploadTime = value; OnPropertyChanged("UploadTime"); } } }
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
            "SeqInPiece" => _SeqInPiece,
            "FileName" => _FileName,
            "FilePath" => _FilePath,
            "Uploader" => _Uploader,
            "UploadTime" => _UploadTime,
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
                case "SeqInPiece": _SeqInPiece = value.ToInt(); break;
                case "FileName": _FileName = Convert.ToString(value); break;
                case "FilePath": _FilePath = Convert.ToString(value); break;
                case "Uploader": _Uploader = Convert.ToString(value); break;
                case "UploadTime": _UploadTime = value.ToDateTime(); break;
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
    public static DefectPhoto FindByID(Int32 id)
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
    public static IList<DefectPhoto> FindAllByOrderID(Int32 orderId)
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
    /// <param name="itemId">检验项ID</param>
    /// <param name="pieceNo">第几件</param>
    /// <param name="seqInPiece">同一件内第几张</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<DefectPhoto> Search(Int32 orderId, Int32 itemId, Int32 pieceNo, Int32 seqInPiece, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderID == orderId;
        if (itemId >= 0) exp &= _.ItemID == itemId;
        if (pieceNo >= 0) exp &= _.PieceNo == pieceNo;
        if (seqInPiece >= 0) exp &= _.SeqInPiece == seqInPiece;
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得缺陷照片(逐件级字段信息的快捷方式</summary>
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

        /// <summary>同一件内第几张</summary>
        public static readonly Field SeqInPiece = FindByName("SeqInPiece");

        /// <summary>文件名</summary>
        public static readonly Field FileName = FindByName("FileName");

        /// <summary>相对路径(落本地磁盘)</summary>
        public static readonly Field FilePath = FindByName("FilePath");

        /// <summary>上传人</summary>
        public static readonly Field Uploader = FindByName("Uploader");

        /// <summary>上传时间</summary>
        public static readonly Field UploadTime = FindByName("UploadTime");

        static Field FindByName(String name) => Meta.Table.FindByName(name);
    }

    /// <summary>取得缺陷照片(逐件级字段名称的快捷方式</summary>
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

        /// <summary>同一件内第几张</summary>
        public const String SeqInPiece = "SeqInPiece";

        /// <summary>文件名</summary>
        public const String FileName = "FileName";

        /// <summary>相对路径(落本地磁盘)</summary>
        public const String FilePath = "FilePath";

        /// <summary>上传人</summary>
        public const String Uploader = "Uploader";

        /// <summary>上传时间</summary>
        public const String UploadTime = "UploadTime";
    }
    #endregion
}
