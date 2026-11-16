namespace NewLife.IQC.Web.Security;

/// <summary>
/// IQC 业务权限点。Cube 内置 PermissionFlags 仅提供 Detail/Insert/Update/Delete/All 五类粗粒度位，
/// 无法表达「审核」「发送报告」等业务动作，故在此定义按角色判定的细粒度权限点。
/// </summary>
public enum IqcPermission
{
    /// <summary>创建检验单 / 收货建单。</summary>
    CreateOrder,

    /// <summary>录入检验结果（含存草稿）。</summary>
    EnterResult,

    /// <summary>提交检验单。</summary>
    SubmitOrder,

    /// <summary>审核处置结论（Accept / Reject / Concession）。</summary>
    ReviewDisposition,

    /// <summary>配置检验方案与基础数据。</summary>
    ConfigurePlan,

    /// <summary>系统管理（Cube 后台等）。</summary>
    SystemAdmin,

    /// <summary>查看内部检验报告（含 Sequence 与逐件明细）。</summary>
    ViewReport,

    /// <summary>查看供应商 PO Line 层级报告（不含 Sequence 与内部判定细节）。</summary>
    ViewSupplierReport,

    /// <summary>发送检验报告。</summary>
    SendReport
}
