using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 收货单行 Cube 后台维护：与「收货单」配对使用，一行 = 一个 PO Line 下的一个 Sequence。
/// 手工录入时请确保 RCNumber 与收货单表头一致，否则「RC 快速带入」查不到该行。
/// </summary>
[BasicsArea]
[Menu(64, true, Icon = "fa-list-ol")]
[DisplayName("收货单行")]
public class ReceiptLineController : EntityController<ReceiptLine>
{
    static ReceiptLineController()
    {
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(ReceiptLine.SortCode));
        ListFields.RemoveField(nameof(ReceiptLine.Deleted));
        ListFields.RemoveField(nameof(ReceiptLine.Enabled));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(ReceiptLine.Deleted));
        AddFormFields.RemoveField(nameof(ReceiptLine.Enabled));
        AddFormFields.RemoveField(nameof(ReceiptLine.Enable));
        EditFormFields.RemoveField(nameof(ReceiptLine.Deleted));
        EditFormFields.RemoveField(nameof(ReceiptLine.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
