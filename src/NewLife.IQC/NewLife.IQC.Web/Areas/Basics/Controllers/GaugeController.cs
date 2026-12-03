using System.ComponentModel;
using NewLife.Cube;
using NewLife.IQC.Entities;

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
    }
}
