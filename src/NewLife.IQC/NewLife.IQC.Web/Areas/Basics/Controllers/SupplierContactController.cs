using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 供应商联系人 Cube 后台维护（B3）。
/// </summary>
/// <remarks>
/// 报告发送的收件人默认取本表的主联系人邮箱（<see cref="NewLife.IQC.Services.ReportSendService"/> 的自动解析）。
/// 这张表是「本地质量字段」，主数据同步不会覆盖它，因此必须有人工维护入口，
/// 否则发送功能会一直停在「供应商未维护联系人」。
/// </remarks>
[BasicsArea]
[Menu(62, true, Icon = "fa-address-book")]
[DisplayName("供应商联系人")]
public class SupplierContactController : EntityController<SupplierContact>
{
    static SupplierContactController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/14 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(SupplierContact.SortCode));
        ListFields.RemoveField(nameof(SupplierContact.Deleted));
        ListFields.RemoveField(nameof(SupplierContact.Enabled));

        // 兼容字段表单规则（Doc/14 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(SupplierContact.Deleted));
        AddFormFields.RemoveField(nameof(SupplierContact.Enabled));
        AddFormFields.RemoveField(nameof(SupplierContact.Enable));
        EditFormFields.RemoveField(nameof(SupplierContact.Deleted));
        EditFormFields.RemoveField(nameof(SupplierContact.Enabled));

        // 审计留痕字段规则（Doc/14 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }
}
