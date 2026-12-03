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

/// <summary>量具台账(C-6，校准有效期约束，Doc/27)</summary>
[Serializable]
[DataObject]
[Description("量具台账(C-6，校准有效期约束，Doc/27)")]
[BindIndex("IU_IQC_Gauge_GaugeCode", true, "GaugeCode")]
[BindIndex("IX_IQC_Gauge_Status", false, "Status")]
[BindIndex("IX_IQC_Gauge_NextCalibrationDate", false, "NextCalibrationDate")]
[BindTable("IQC_Gauge", Description = "量具台账(C-6，校准有效期约束，Doc/27)", ConnName = "Default", DbType = DatabaseType.None)]
public partial class Gauge
{
    #region 属性
    private Int32 _Id;
    /// <summary>编号</summary>
    [DisplayName("编号")]
    [Description("编号")]
    [DataObjectField(true, true, false, 0)]
    [BindColumn("Id", "编号", "")]
    public Int32 Id { get => _Id; set { if (OnPropertyChanging("Id", value)) { _Id = value; OnPropertyChanged("Id"); } } }

    private String _GaugeCode;
    /// <summary>量具编号（企业资产编号，唯一键）</summary>
    [DisplayName("量具编号（企业资产编号")]
    [Description("量具编号（企业资产编号，唯一键）")]
    [DataObjectField(false, false, false, 50)]
    [BindColumn("GaugeCode", "量具编号（企业资产编号，唯一键）", "")]
    public String GaugeCode { get => _GaugeCode; set { if (OnPropertyChanging("GaugeCode", value)) { _GaugeCode = value; OnPropertyChanged("GaugeCode"); } } }

    private String _Name;
    /// <summary>量具名称</summary>
    [DisplayName("量具名称")]
    [Description("量具名称")]
    [DataObjectField(false, false, false, 100)]
    [BindColumn("Name", "量具名称", "", Master = true)]
    public String Name { get => _Name; set { if (OnPropertyChanging("Name", value)) { _Name = value; OnPropertyChanged("Name"); } } }

    private String _Type;
    /// <summary>类型(固定词表：卡尺/千分尺/塞规/环规/高度规/天平/硬度计/样板/其他)</summary>
    [DisplayName("类型(固定词表")]
    [Description("类型(固定词表：卡尺/千分尺/塞规/环规/高度规/天平/硬度计/样板/其他)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Type", "类型(固定词表：卡尺/千分尺/塞规/环规/高度规/天平/硬度计/样板/其他)", "")]
    public String Type { get => _Type; set { if (OnPropertyChanging("Type", value)) { _Type = value; OnPropertyChanged("Type"); } } }

    private String _Range;
    /// <summary>量程(如 0-150mm)</summary>
    [DisplayName("量程(如0-150mm)")]
    [Description("量程(如 0-150mm)")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Range", "量程(如 0-150mm)", "")]
    public String Range { get => _Range; set { if (OnPropertyChanging("Range", value)) { _Range = value; OnPropertyChanged("Range"); } } }

    private String _Resolution;
    /// <summary>分辨率(如 0.02mm)</summary>
    [DisplayName("分辨率(如0")]
    [Description("分辨率(如 0.02mm)")]
    [DataObjectField(false, false, true, 20)]
    [BindColumn("Resolution", "分辨率(如 0.02mm)", "")]
    public String Resolution { get => _Resolution; set { if (OnPropertyChanging("Resolution", value)) { _Resolution = value; OnPropertyChanged("Resolution"); } } }

    private Int32 _CalibrationCycleMonths;
    /// <summary>校准周期(月；0=免校准)</summary>
    [DisplayName("校准周期(月")]
    [Description("校准周期(月；0=免校准)")]
    [DataObjectField(false, false, false, 0)]
    [BindColumn("CalibrationCycleMonths", "校准周期(月；0=免校准)", "", DefaultValue = "0")]
    public Int32 CalibrationCycleMonths { get => _CalibrationCycleMonths; set { if (OnPropertyChanging("CalibrationCycleMonths", value)) { _CalibrationCycleMonths = value; OnPropertyChanged("CalibrationCycleMonths"); } } }

    private DateTime _LastCalibrationDate;
    /// <summary>最近校准日期</summary>
    [DisplayName("最近校准日期")]
    [Description("最近校准日期")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("LastCalibrationDate", "最近校准日期", "")]
    public DateTime LastCalibrationDate { get => _LastCalibrationDate; set { if (OnPropertyChanging("LastCalibrationDate", value)) { _LastCalibrationDate = value; OnPropertyChanged("LastCalibrationDate"); } } }

    private DateTime _NextCalibrationDate;
    /// <summary>下次校准到期日(空=未登记校准)</summary>
    [DisplayName("下次校准到期日(空=未登记校准)")]
    [Description("下次校准到期日(空=未登记校准)")]
    [DataObjectField(false, false, true, 0)]
    [BindColumn("NextCalibrationDate", "下次校准到期日(空=未登记校准)", "")]
    public DateTime NextCalibrationDate { get => _NextCalibrationDate; set { if (OnPropertyChanging("NextCalibrationDate", value)) { _NextCalibrationDate = value; OnPropertyChanged("NextCalibrationDate"); } } }

    private String _CertificateNo;
    /// <summary>最近校准证书号</summary>
    [DisplayName("最近校准证书号")]
    [Description("最近校准证书号")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("CertificateNo", "最近校准证书号", "")]
    public String CertificateNo { get => _CertificateNo; set { if (OnPropertyChanging("CertificateNo", value)) { _CertificateNo = value; OnPropertyChanged("CertificateNo"); } } }

    private String _Status;
    /// <summary>状态：InUse在用/Repair维修中/Retired停用封存</summary>
    [DisplayName("状态")]
    [Description("状态：InUse在用/Repair维修中/Retired停用封存")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Status", "状态：InUse在用/Repair维修中/Retired停用封存", "", DefaultValue = "'InUse'")]
    public String Status { get => _Status; set { if (OnPropertyChanging("Status", value)) { _Status = value; OnPropertyChanged("Status"); } } }

    private String _Keeper;
    /// <summary>保管人</summary>
    [DisplayName("保管人")]
    [Description("保管人")]
    [DataObjectField(false, false, true, 50)]
    [BindColumn("Keeper", "保管人", "")]
    public String Keeper { get => _Keeper; set { if (OnPropertyChanging("Keeper", value)) { _Keeper = value; OnPropertyChanged("Keeper"); } } }

    private String _Location;
    /// <summary>存放位置</summary>
    [DisplayName("存放位置")]
    [Description("存放位置")]
    [DataObjectField(false, false, true, 100)]
    [BindColumn("Location", "存放位置", "")]
    public String Location { get => _Location; set { if (OnPropertyChanging("Location", value)) { _Location = value; OnPropertyChanged("Location"); } } }

    private String _Remark;
    /// <summary>备注</summary>
    [DisplayName("备注")]
    [Description("备注")]
    [DataObjectField(false, false, true, 200)]
    [BindColumn("Remark", "备注", "")]
    public String Remark { get => _Remark; set { if (OnPropertyChanging("Remark", value)) { _Remark = value; OnPropertyChanged("Remark"); } } }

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
            "GaugeCode" => _GaugeCode,
            "Name" => _Name,
            "Type" => _Type,
            "Range" => _Range,
            "Resolution" => _Resolution,
            "CalibrationCycleMonths" => _CalibrationCycleMonths,
            "LastCalibrationDate" => _LastCalibrationDate,
            "NextCalibrationDate" => _NextCalibrationDate,
            "CertificateNo" => _CertificateNo,
            "Status" => _Status,
            "Keeper" => _Keeper,
            "Location" => _Location,
            "Remark" => _Remark,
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
                case "GaugeCode": _GaugeCode = value?.ToString() ?? ""; break;
                case "Name": _Name = value?.ToString() ?? ""; break;
                case "Type": _Type = value?.ToString() ?? ""; break;
                case "Range": _Range = value?.ToString() ?? ""; break;
                case "Resolution": _Resolution = value?.ToString() ?? ""; break;
                case "CalibrationCycleMonths": _CalibrationCycleMonths = value.ToInt(); break;
                case "LastCalibrationDate": _LastCalibrationDate = value.ToDateTime(); break;
                case "NextCalibrationDate": _NextCalibrationDate = value.ToDateTime(); break;
                case "CertificateNo": _CertificateNo = value?.ToString() ?? ""; break;
                case "Status": _Status = value?.ToString() ?? ""; break;
                case "Keeper": _Keeper = value?.ToString() ?? ""; break;
                case "Location": _Location = value?.ToString() ?? ""; break;
                case "Remark": _Remark = value?.ToString() ?? ""; break;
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
    public static Gauge FindById(Int32 id)
    {
        if (id < 0) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.Id == id);

        // 单对象缓存
        return Meta.SingleCache[id];

        //return Find(_.Id == id);
    }

    /// <summary>根据量具编号（企业资产编号查找</summary>
    /// <param name="gaugeCode">量具编号（企业资产编号</param>
    /// <returns>实体对象</returns>
    public static Gauge FindByGaugeCode(String gaugeCode)
    {
        if (gaugeCode.IsNullOrEmpty()) return null;

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.Find(e => e.GaugeCode.EqualIgnoreCase(gaugeCode));

        return Find(_.GaugeCode == gaugeCode);
    }

    /// <summary>根据状态查找</summary>
    /// <param name="status">状态</param>
    /// <returns>实体列表</returns>
    public static IList<Gauge> FindAllByStatus(String status)
    {
        if (status.IsNullOrEmpty()) return [];

        // 实体缓存
        if (Meta.Session.Count < MaxCacheCount) return Meta.Cache.FindAll(e => e.Status.EqualIgnoreCase(status));

        return FindAll(_.Status == status);
    }
    #endregion

    #region 高级查询
    /// <summary>高级查询</summary>
    /// <param name="gaugeCode">量具编号（企业资产编号，唯一键）</param>
    /// <param name="status">状态：InUse在用/Repair维修中/Retired停用封存</param>
    /// <param name="enable">是否启用</param>
    /// <param name="start">下次校准到期日(空=未登记校准)开始</param>
    /// <param name="end">下次校准到期日(空=未登记校准)结束</param>
    /// <param name="key">关键字</param>
    /// <param name="page">分页参数信息。可携带统计和数据权限扩展查询等信息</param>
    /// <returns>实体列表</returns>
    public static IList<Gauge> Search(String gaugeCode, String status, Boolean? enable, DateTime start, DateTime end, String key, PageParameter page)
    {
        var exp = new WhereExpression();

        if (!gaugeCode.IsNullOrEmpty()) exp &= _.GaugeCode == gaugeCode;
        if (!status.IsNullOrEmpty()) exp &= _.Status == status;
        if (enable != null) exp &= _.Enable == enable;
        exp &= _.NextCalibrationDate.Between(start, end);
        if (!key.IsNullOrEmpty()) exp &= SearchWhereByKeys(key);

        return FindAll(exp, page);
    }
    #endregion

    #region 字段名
    /// <summary>取得量具台账(C-6字段信息的快捷方式</summary>
    public partial class _
    {
        /// <summary>编号</summary>
        public static readonly Field Id = FindByName("Id");

        /// <summary>量具编号（企业资产编号，唯一键）</summary>
        public static readonly Field GaugeCode = FindByName("GaugeCode");

        /// <summary>量具名称</summary>
        public static readonly Field Name = FindByName("Name");

        /// <summary>类型(固定词表：卡尺/千分尺/塞规/环规/高度规/天平/硬度计/样板/其他)</summary>
        public static readonly Field Type = FindByName("Type");

        /// <summary>量程(如 0-150mm)</summary>
        public static readonly Field Range = FindByName("Range");

        /// <summary>分辨率(如 0.02mm)</summary>
        public static readonly Field Resolution = FindByName("Resolution");

        /// <summary>校准周期(月；0=免校准)</summary>
        public static readonly Field CalibrationCycleMonths = FindByName("CalibrationCycleMonths");

        /// <summary>最近校准日期</summary>
        public static readonly Field LastCalibrationDate = FindByName("LastCalibrationDate");

        /// <summary>下次校准到期日(空=未登记校准)</summary>
        public static readonly Field NextCalibrationDate = FindByName("NextCalibrationDate");

        /// <summary>最近校准证书号</summary>
        public static readonly Field CertificateNo = FindByName("CertificateNo");

        /// <summary>状态：InUse在用/Repair维修中/Retired停用封存</summary>
        public static readonly Field Status = FindByName("Status");

        /// <summary>保管人</summary>
        public static readonly Field Keeper = FindByName("Keeper");

        /// <summary>存放位置</summary>
        public static readonly Field Location = FindByName("Location");

        /// <summary>备注</summary>
        public static readonly Field Remark = FindByName("Remark");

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

    /// <summary>取得量具台账(C-6字段名称的快捷方式</summary>
    public partial class __
    {
        /// <summary>编号</summary>
        public const String Id = "Id";

        /// <summary>量具编号（企业资产编号，唯一键）</summary>
        public const String GaugeCode = "GaugeCode";

        /// <summary>量具名称</summary>
        public const String Name = "Name";

        /// <summary>类型(固定词表：卡尺/千分尺/塞规/环规/高度规/天平/硬度计/样板/其他)</summary>
        public const String Type = "Type";

        /// <summary>量程(如 0-150mm)</summary>
        public const String Range = "Range";

        /// <summary>分辨率(如 0.02mm)</summary>
        public const String Resolution = "Resolution";

        /// <summary>校准周期(月；0=免校准)</summary>
        public const String CalibrationCycleMonths = "CalibrationCycleMonths";

        /// <summary>最近校准日期</summary>
        public const String LastCalibrationDate = "LastCalibrationDate";

        /// <summary>下次校准到期日(空=未登记校准)</summary>
        public const String NextCalibrationDate = "NextCalibrationDate";

        /// <summary>最近校准证书号</summary>
        public const String CertificateNo = "CertificateNo";

        /// <summary>状态：InUse在用/Repair维修中/Retired停用封存</summary>
        public const String Status = "Status";

        /// <summary>保管人</summary>
        public const String Keeper = "Keeper";

        /// <summary>存放位置</summary>
        public const String Location = "Location";

        /// <summary>备注</summary>
        public const String Remark = "Remark";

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
