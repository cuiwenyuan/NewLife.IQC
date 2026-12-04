using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 收货单 Cube 后台维护：供开发/测试阶段手工录入 RC 数据，验证录入页「RC 快速带入」。
/// 远期由 ERP 通过 API-00 推送落库，后台入口仅作为本地联调与补录手段。
/// </summary>
/// <remarks>
/// 此类与 Web API 的 <c>NewLife.IQC.Web.Controllers.Api.ReceiptController</c> 同名但 namespace 不同，
/// 分别服务魔方后台页面与业务 SPA；菜单由 <see cref="BasicsArea"/> 自动扫描 [BasicsArea] 生成。
/// </remarks>
[BasicsArea]
[Menu(63, true, Icon = "fa-truck")]
[DisplayName("收货单")]
public class ReceiptController : EntityController<Receipt>
{
    static ReceiptController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(Receipt.SortCode));
        ListFields.RemoveField(nameof(Receipt.Deleted));
        ListFields.RemoveField(nameof(Receipt.Enabled));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(Receipt.Deleted));
        AddFormFields.RemoveField(nameof(Receipt.Enabled));
        AddFormFields.RemoveField(nameof(Receipt.Enable));
        EditFormFields.RemoveField(nameof(Receipt.Deleted));
        EditFormFields.RemoveField(nameof(Receipt.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
