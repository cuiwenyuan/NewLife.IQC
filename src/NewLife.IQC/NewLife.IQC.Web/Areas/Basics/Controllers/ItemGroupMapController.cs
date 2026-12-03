using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>物料组→产品族映射维护（LN ItemGroup 自动归族，Doc/26 P1）。</summary>
/// <remarks>
/// ERP 侧 LN 物料组（<c>tiitm001</c> ItemGroup）与本系统产品族的对应关系，一组一行；
/// 同步落库与「重算归族」按本表把空缺料号归入产品族（只填空缺、不覆盖人工）。
/// 增删改走 Cube 自动生成页面；ItemGroup 编码以 ERP 侧为准，本页只做映射登记。
/// </remarks>
[BasicsArea]
[Menu(70, true, Icon = "fa-sitemap")]
[DisplayName("物料组映射")]
public class ItemGroupMapController : EntityController<ItemGroupMap>
{
    static ItemGroupMapController()
    {
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();
    }
}
