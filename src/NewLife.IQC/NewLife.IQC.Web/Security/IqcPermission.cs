namespace NewLife.IQC.Web.Security;

/// <summary>
/// IQC 业务权限点。Cube 内置 PermissionFlags 仅提供 Detail/Insert/Update/Delete/All 五类粗粒度位，
/// 无法表达「审核」「发送报告」等业务动作，故在此定义业务权限点。
/// </summary>
/// <remarks>
/// 每个权限点对应 Cube 后台一条**隐藏菜单**（权限资源），角色的授权在「角色管理」里完成，
/// 映射关系见 <see cref="IqcPermissionCatalog"/>。新增权限点时三处必须同步：
/// ① 本枚举；② <see cref="IqcPermissionCatalog"/>（菜单名 + 所需权限位 + 显示名）；
/// ③ <see cref="IqcAccessPolicy.RoleMap"/>（仅作未初始化时的兼容回退）。
/// </remarks>
public enum IqcPermission
{
    /// <summary>创建检验单 / 收货建单。</summary>
    CreateOrder,

    /// <summary>录入检验结果（含存草稿）。</summary>
    EnterResult,

    /// <summary>提交检验单。</summary>
    SubmitOrder,

    /// <summary>删除检验单（草稿）。与「录入」分离：能录入不等于能删单。</summary>
    DeleteOrder,

    /// <summary>审核处置结论（Accept / Reject / Concession）。</summary>
    ReviewDisposition,

    /// <summary>登记 / 验证整改记录。</summary>
    ManageRectification,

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
