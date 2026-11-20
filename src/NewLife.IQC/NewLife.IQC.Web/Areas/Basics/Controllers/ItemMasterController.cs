using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 物料主数据 Cube 后台维护（替代手工播种，Doc/08 下一步 §2）。
/// 注册 EntityController&lt;ItemMaster&gt; 后由 Cube 自动生成增删改查页面，菜单标签见 [DisplayName]。
/// </summary>
/// <remarks>
/// 默认检验方案（<see cref="ItemMaster.DefaultPlanID"/>）刻意不在本页编辑：
/// <list type="bullet">
/// <item>它是指向**具体方案版本行**的指针（Doc/01 §FR-03-02d），裸数字既看不出指向哪一版，也容易填错；</item>
/// <item>直接改它会绕过「只有已发布版本才能被绑定」的校验，绑到草稿/冻结版本后建单会静默挂起。</item>
/// </list>
/// 因此列表改用只读关联字段显示「方案编码 v版本」，改绑定统一走「方案绑定」页（<c>/Basics/InspectPlanBinding</c>）。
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

        // 列表：默认方案用只读字段显示标题（形如 P-MOTOR v2），不显示裸 ID
        ListFields.RemoveField(nameof(ItemMaster.DefaultPlanID));
        ListFields.AddField(nameof(ItemMaster.DefaultPlanTitle));

        // 表单：不给直接改指针的入口，避免绕过「只有已发布版本可绑定」的校验（见类注释）
        AddFormFields.RemoveField(nameof(ItemMaster.DefaultPlanID));
        EditFormFields.RemoveField(nameof(ItemMaster.DefaultPlanID));
    }
}
