using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>量具台账维护（C-6，Doc/27）。</summary>
/// <remarks>
/// 量具编号/名称/类型/量程/分辨率/校准周期/最近与下次校准日期/证书号/状态/保管人/存放位置的登记与维护。
/// 检验录入页检具下拉（<c>GET /api/gauge/options</c>）与提交端校准有效期硬拦截均读本表。
/// <para>
/// 维护口径：台账量级小，QE 直接在页面登记，不做批量导入；
/// 「状态」停用（Retired）/维修中（Repair）的量具不出现在录入下拉，提交也会被拦；
/// 校准完成后更新「最近校准日期」与「下次校准到期日」两个日期（一期不做校准记录流水，决策⑤）。
/// </para>
/// </remarks>
[BasicsArea]
[Menu(71, true, Icon = "fa-toolbox")]
[DisplayName("量具台账")]
public class GaugeController : EntityController<Gauge>
{
    static GaugeController()
    {
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/14 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(Gauge.SortCode));
        ListFields.RemoveField(nameof(Gauge.Deleted));
        ListFields.RemoveField(nameof(Gauge.Enabled));

            // SPA 皮肤的新增表单不回填数据库默认值（空着误导，见 Doc/27 §9 差异 5），
            // 新增时移除框架字段与状态，落库默认由 EntityDefaults 构造函数兜底：Enable=true、Enabled=1、Status=InUse——
            // 新登记的量具一律「在用」，要转维修/停用走编辑页；校准周期留空 = 0 = 免校准。
            // 编辑表单加载的是库里真实值，不存在此问题：保留 Enable 与 Status 供停用/状态流转。
            // 兼容字段表单规则（Doc/14 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除。
            AddFormFields.RemoveField(nameof(Gauge.Deleted));
            AddFormFields.RemoveField(nameof(Gauge.Enable));
            AddFormFields.RemoveField(nameof(Gauge.Enabled));
            AddFormFields.RemoveField(nameof(Gauge.Status));
            EditFormFields.RemoveField(nameof(Gauge.Deleted));
            EditFormFields.RemoveField(nameof(Gauge.Enabled));

            // 审计留痕字段规则（Doc/14 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
            // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
            foreach (var f in AuditFields.StampFields)
            {
                AddFormFields.RemoveField(f);
                EditFormFields.RemoveField(f);
            }
    }
}
