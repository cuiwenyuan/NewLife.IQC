using System;
using System.Collections.Generic;

namespace NewLife.IQC.Contracts;

/// <summary>供应商同步行（API-02 输入契约，<c>POST /api/integrations/suppliers</c>）。</summary>
/// <remarks>
/// 推送与拉取共用同一套字段：上游推过来的行与本系统拉回来的行是同一份数据，
/// 没必要为方向不同定义两套类型。
/// </remarks>
public class SupplierSyncItem
{
    /// <summary>供应商编码（自然键，必填）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>供应商名称。</summary>
    public String Name { get; set; }

    /// <summary>英文名。</summary>
    public String EnglishName { get; set; }

    /// <summary>简称。</summary>
    public String ShortName { get; set; }

    /// <summary>ERP 侧的启用状态；为空时新建默认启用、更新保持原值。</summary>
    /// <remarks>
    /// 这是**外部系统字段**，契约名固定为 <c>isActive</c>，不随本地字段改名。
    /// 同步时映射到本地的启停标志 <c>Enable</c>（见 Doc/03 §1.2），
    /// 二者语义相邻但来源不同：ERP 停用是上游决定，本地停用是本公司管理动作。
    /// </remarks>
    public Boolean? IsActive { get; set; }
}

/// <summary>料号主数据同步行（API-03 输入契约，<c>POST /api/integrations/item-masters</c>）。</summary>
public class ItemMasterSyncItem
{
    /// <summary>料号编码（自然键，必填）。</summary>
    public String ItemCode { get; set; }

    /// <summary>料号名称。</summary>
    public String ItemName { get; set; }

    /// <summary>规格。</summary>
    public String Specification { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>LN 物料组编码（ERP 侧 <c>tcibd001.t_citg</c> 物料组，Doc/18 P1）。</summary>
    /// <remarks>
    /// 用于外观/功能检验模板的自动归族：同步落库后查物料组映射表，
    /// 仅当料号产品族为空缺（0）时写入，人工已设的归属不被覆盖（见 <c>MasterDataSyncService</c>）。
    /// </remarks>
    public String ItemGroup { get; set; }

    /// <summary>ERP 侧的启用状态；为空时新建默认启用、更新保持原值。</summary>
    /// <remarks>
    /// 这是**外部系统字段**，契约名固定为 <c>isActive</c>，不随本地字段改名。
    /// 同步时映射到本地的启停标志 <c>Enable</c>（见 Doc/03 §1.2）。
    /// </remarks>
    public Boolean? IsActive { get; set; }
}

/// <summary>供应商分页返回（拉取模式契约，API-08）。</summary>
public class SupplierSyncPage
{
    /// <summary>符合条件的总条数（上游可分页时返回；0 表示未知）。</summary>
    public Int32 Total { get; set; }

    /// <summary>当前页供应商集合。</summary>
    public IList<SupplierSyncItem> Items { get; set; } = new List<SupplierSyncItem>();
}

/// <summary>料号分页返回（拉取模式契约，API-09）。</summary>
public class ItemMasterSyncPage
{
    /// <summary>符合条件的总条数（上游可分页时返回；0 表示未知）。</summary>
    public Int32 Total { get; set; }

    /// <summary>当前页料号集合。</summary>
    public IList<ItemMasterSyncItem> Items { get; set; } = new List<ItemMasterSyncItem>();
}
