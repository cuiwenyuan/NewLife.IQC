using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>物料组→产品族映射维护（LN ItemGroup 自动归族，Doc/18 P1）。</summary>
/// <remarks>
/// ERP 侧 LN 物料组（<c>tcibd001.t_citg</c>）与本系统产品族的对应关系，一组一行；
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

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(ItemGroupMap.SortCode));
        ListFields.RemoveField(nameof(ItemGroupMap.Deleted));
        ListFields.RemoveField(nameof(ItemGroupMap.Enabled));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(ItemGroupMap.Deleted));
        AddFormFields.RemoveField(nameof(ItemGroupMap.Enabled));
        AddFormFields.RemoveField(nameof(ItemGroupMap.Enable));
        EditFormFields.RemoveField(nameof(ItemGroupMap.Deleted));
        EditFormFields.RemoveField(nameof(ItemGroupMap.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
