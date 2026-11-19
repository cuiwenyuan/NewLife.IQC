using System;
using System.Collections.Generic;

namespace NewLife.IQC.Entities.Contracts;

/// <summary>供应商分页返回（拉取模式契约，API-08）。</summary>
/// <remarks>
/// 元素类型直接复用推送模式的 <see cref="SupplierSyncItem"/>：
/// 上游推过来的行与本系统拉回来的行是同一份数据，没必要为方向不同定义两套字段。
/// </remarks>
public class SupplierSyncPage
{
    /// <summary>符合条件的总条数（上游可分页时返回；0 表示未知）。</summary>
    public Int32 Total { get; set; }

    /// <summary>当前页供应商集合。</summary>
    public IList<SupplierSyncItem> Items { get; set; } = new List<SupplierSyncItem>();
}

/// <summary>物料分页返回（拉取模式契约，API-09）。</summary>
public class ItemMasterSyncPage
{
    /// <summary>符合条件的总条数（上游可分页时返回；0 表示未知）。</summary>
    public Int32 Total { get; set; }

    /// <summary>当前页物料集合。</summary>
    public IList<ItemMasterSyncItem> Items { get; set; } = new List<ItemMasterSyncItem>();
}
