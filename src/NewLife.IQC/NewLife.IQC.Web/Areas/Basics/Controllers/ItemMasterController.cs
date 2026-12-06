using System;
using System.ComponentModel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;
using NewLife.IQC.Services;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 物料主数据 Cube 后台维护（替代手工播种，Doc/06 下一步 §2）。
/// 注册 EntityController&lt;ItemMaster&gt; 后由 Cube 自动生成增删改查页面，菜单标签见 [DisplayName]。
/// </summary>
/// <remarks>
/// 三个分类模板指针（<see cref="ItemMaster.DefaultVisualPlanId"/> 等）刻意不在本页编辑：
/// <list type="bullet">
/// <item>它们是指向**具体方案版本行**的指针（Doc/13），裸数字既看不出指向哪一版，也容易填错；</item>
/// <item>直接改会绕过「只有已发布版本才能被绑定」与类别匹配校验，绑到草稿/冻结版本后建单会静默挂起。</item>
/// </list>
/// 列表改用只读关联字段显示三个「方案编码 v版本」；改绑定统一走「方案绑定」页（<c>/Basics/InspectPlanBinding</c>）。
/// 产品族/规格族归属（<see cref="ItemMaster.ProductFamilyId"/> / <see cref="ItemMaster.SpecFamilyId"/>）仍在本页维护。
/// LN 物料组（<see cref="ItemMaster.ItemGroup"/>，Doc/18 P1）随 ERP 同步写入，不在表单编辑；
/// 归族入口见 <see cref="FamilyRecalc"/>（登录后地址栏直达 <c>/Basics/ItemMaster/FamilyRecalc</c>，与自建运维页同模式）。
/// </remarks>
[BasicsArea]
[Menu(60, true, Icon = "fa-cubes")]
[DisplayName("物料主数据")]
public class ItemMasterController : EntityController<ItemMaster>
{
    static ItemMasterController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(ItemMaster.SortCode));
        ListFields.RemoveField(nameof(ItemMaster.Deleted));
        ListFields.RemoveField(nameof(ItemMaster.Enabled));

        // 列表：三个模板指针用只读字段显示标题（形如 PLAN-VIS v2），不显示裸 Id
        ListFields.RemoveField(nameof(ItemMaster.DefaultVisualPlanId));
        ListFields.RemoveField(nameof(ItemMaster.DefaultFunctionPlanId));
        ListFields.RemoveField(nameof(ItemMaster.DefaultDimensionPlanId));
        ListFields.AddField(nameof(ItemMaster.VisualPlanTitle));
        ListFields.AddField(nameof(ItemMaster.FunctionPlanTitle));
        ListFields.AddField(nameof(ItemMaster.DimensionPlanTitle));

        // 表单：不给直接改指针的入口，避免绕过「只有已发布版本可绑定」的校验（见类注释）
        AddFormFields.RemoveField(nameof(ItemMaster.DefaultVisualPlanId));
        AddFormFields.RemoveField(nameof(ItemMaster.DefaultFunctionPlanId));
        AddFormFields.RemoveField(nameof(ItemMaster.DefaultDimensionPlanId));
        EditFormFields.RemoveField(nameof(ItemMaster.DefaultVisualPlanId));
        EditFormFields.RemoveField(nameof(ItemMaster.DefaultFunctionPlanId));
        EditFormFields.RemoveField(nameof(ItemMaster.DefaultDimensionPlanId));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(ItemMaster.Deleted));
        AddFormFields.RemoveField(nameof(ItemMaster.Enabled));
        AddFormFields.RemoveField(nameof(ItemMaster.Enable));
        EditFormFields.RemoveField(nameof(ItemMaster.Deleted));
        EditFormFields.RemoveField(nameof(ItemMaster.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }

    // 重算归族已拆为独立控制器 FamilyRecalcController，页面与动作见 Doc/21。
}
