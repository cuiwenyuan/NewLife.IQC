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

/// <summary>缺陷照片(逐件级，可多张)</summary>
[Serializable]
[DataObject]
[Description("缺陷照片(逐件级，可多张)")]
[BindIndex("IU_IQC_DefectPhoto_OrderId_ItemId_PieceNo_SeqInPiece", true, "OrderId,ItemId,PieceNo,SeqInPiece")]
[BindIndex("IX_IQC_DefectPhoto_OrderId", false, "OrderId")]
[BindTable("IQC_DefectPhoto", Description = "缺陷照片(逐件级，可多张)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class DefectPhoto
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
    /// <summary>检验单Id</summary>
    [DisplayName("检验单Id")]
    [Description("检验单Id")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("OrderId", "检验单Id", "")]
    public Int32 OrderId { get => _OrderId; set { if (OnPropertyChanging("OrderId", value)) { _OrderId = value; OnPropertyChanged("OrderId"); } } }

    private Int32 _ItemId;
    /// <summary>检验项Id</summary>
    [DisplayName("检验项Id")]
    [Description("检验项Id")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("ItemId", "检验项Id", "")]
    public Int32 ItemId { get => _ItemId; set { if (OnPropertyChanging("ItemId", value)) { _ItemId = value; OnPropertyChanged("ItemId"); } } }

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

    private String _PhotoType;
    /// <summary>照片类型：Defect缺陷/Package包装/Label标签/Batch整批</summary>
    [DisplayName("照片类型")]
    [Description("照片类型：Defect缺陷/Package包装/Label标签/Batch整批")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("PhotoType", "照片类型：Defect缺陷/Package包装/Label标签/Batch整批", "", DefaultValue = "'Defect'")]
    public String PhotoType { get => _PhotoType; set { if (OnPropertyChanging("PhotoType", value)) { _PhotoType = value; OnPropertyChanged("PhotoType"); } } }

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
            "ItemId" => _ItemId,
            "PieceNo" => _PieceNo,
            "SeqInPiece" => _SeqInPiece,
            "PhotoType" => _PhotoType,
            "FileName" => _FileName,
            "FilePath" => _FilePath,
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
                case "ItemId": _ItemId = value.ToInt(); break;
                case "PieceNo": _PieceNo = value.ToInt(); break;
                case "SeqInPiece": _SeqInPiece = value.ToInt(); break;
                case "PhotoType": _PhotoType = value?.ToString() ?? ""; break;
                case "FileName": _FileName = value?.ToString() ?? ""; break;
                case "FilePath": _FilePath = value?.ToString() ?? ""; break;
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
    public static DefectPhoto FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据检验单Id查找</summary>
    /// <param name="orderId">检验单Id</param>
    /// <returns>实体列表</returns>
    public static IList<DefectPhoto> FindAllByOrderId(Int32 orderId)
    {
        if (orderId < 0) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.OrderId == orderId);

        return FindAll(_.OrderId == orderId);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="orderId">检验单Id</param>
    /// <param name="itemId">检验项Id</param>
    /// <param name="pieceNo">第几件</param>
    /// <param name="seqInPiece">同一件内第几张</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">最后更新时间开始</param>
    /// <param name="end">最后更新时间结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<DefectPhoto> Search(Int32 orderId, Int32 itemId, Int32 pieceNo, Int32 seqInPiece, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (orderId >= 0) exp &= _.OrderId == orderId;
        if (itemId >= 0) exp &= _.ItemId == itemId;
        if (pieceNo >= 0) exp &= _.PieceNo == pieceNo;
        if (seqInPiece >= 0) exp &= _.SeqInPiece == seqInPiece;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.UpdateTime.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得缺陷照片(逐件级字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>检验单Id</summary>
        public static readonly Field OrderId = FindByName("OrderId");

        /// <summary>检验项Id</summary>
        public static readonly Field ItemId = FindByName("ItemId");

        /// <summary>第几件</summary>
        public static readonly Field PieceNo = FindByName("PieceNo");

        /// <summary>同一件内第几张</summary>
        public static readonly Field SeqInPiece = FindByName("SeqInPiece");

        /// <summary>照片类型：Defect缺陷/Package包装/Label标签/Batch整批</summary>
        public static readonly Field PhotoType = FindByName("PhotoType");

        /// <summary>文件名</summary>
        public static readonly Field FileName = FindByName("FileName");

        /// <summary>相对路径(落本地磁盘)</summary>
        public static readonly Field FilePath = FindByName("FilePath");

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

    /// <summary>取得缺陷照片(逐件级字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>检验单Id</summary>
        public const String OrderId = "OrderId";

        /// <summary>检验项Id</summary>
        public const String ItemId = "ItemId";

        /// <summary>第几件</summary>
        public const String PieceNo = "PieceNo";

        /// <summary>同一件内第几张</summary>
        public const String SeqInPiece = "SeqInPiece";

        /// <summary>照片类型：Defect缺陷/Package包装/Label标签/Batch整批</summary>
        public const String PhotoType = "PhotoType";

        /// <summary>文件名</summary>
        public const String FileName = "FileName";

        /// <summary>相对路径(落本地磁盘)</summary>
        public const String FilePath = "FilePath";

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
