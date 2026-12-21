using System;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Services;

/// <summary>
/// 处置（审核）服务：落最终处置结论并锁定检验单（FR-06 / FR-07）。
/// </summary>
/// <remarks>
/// 提交只产生系统判定，最终「接收 / 拒收 / 让步接收」由人工决定。本服务负责该动作的规则与落库：
/// <list type="bullet">
///   <item><description>已锁定的单不可再改，须走复检流程。</description></item>
///   <item><description>反向覆盖不被允许：拒收不可直接改接收、接收不可直接改拒收。</description></item>
///   <item><description>让步接收必须给批准人与让步范围（没有范围的让步等于没有边界的特采），
///   且存在禁止让步的强制不合格项时不可让步。</description></item>
///   <item><description>接收/拒收时清空四个让步边界字段，避免旧值残留让人误读成「这单还在特采」。</description></item>
/// </list>
/// 审核是 FR-11 最需要追溯的动作：改前 <c>Snapshot</c> → 改后 <c>Diff</c>，字段级留痕。
/// </remarks>
public class DispositionService
{
    private const String DispAccept = "Accept";
    private const String DispReject = "Reject";
    private const String DispConcession = "Concession";

    /// <summary>
    /// 提交处置/审核结论。
    /// </summary>
    /// <param name="id">检验单编号。</param>
    /// <param name="dto">处置请求（结论 / 批准人 / 让步边界）。</param>
    /// <returns>
    /// 处置结果；结论缺失或非法返回 <see cref="ServiceStatus.Invalid"/>，
    /// 检验单不存在返回 <see cref="ServiceStatus.NotFound"/>，
    /// 已锁定 / 反向覆盖 / 禁止让步项不合格返回 <see cref="ServiceStatus.Conflict"/>。
    /// </returns>
    public ServiceResult<DispositionResultDto> Review(Int32 id, DispositionReviewDto dto)
    {
        if (dto == null || String.IsNullOrWhiteSpace(dto.Disposition))
            return ServiceResult<DispositionResultDto>.Invalid("处置结论不能为空");

        var order = InspectionOrder.FindById(id);
        if (order == null)
            return ServiceResult<DispositionResultDto>.NotFound($"检验单 {id} 不存在");

        if (order.IsLocked)
            return ServiceResult<DispositionResultDto>.Conflict($"检验单 {order.OrderNo} 已锁定处置，如需调整请走复检流程");

        // 只有系统判定完成、等待人工结论的 Review 单可审核。草稿/待检/检验中直接调本接口
        // 会绕过三级判定和逐件实测值，把空网格锁成 Completed，属质量事故隐患。
        if (order.Status != "Review")
            return ServiceResult<DispositionResultDto>.Conflict(
                $"检验单 {order.OrderNo} 当前为 {order.Status} 状态，不能审核；请先提交检验单");

        var disp = dto.Disposition.Trim();
        if (disp != DispAccept && disp != DispReject && disp != DispConcession)
            return ServiceResult<DispositionResultDto>.Invalid("处置结论必须是 Accept / Reject / Concession 之一");

        // 反向覆盖须走复检：拒收不可直接改为接收，接收不可直接改为拒收
        if (order.Disposition == DispReject && disp == DispAccept)
            return ServiceResult<DispositionResultDto>.Conflict("判定为拒收不可直接改为接收，请走复检流程");
        if (order.Disposition == DispAccept && disp == DispReject)
            return ServiceResult<DispositionResultDto>.Conflict("判定为接收不可直接改为拒收，请走复检流程");

        // 让步接收：批准人必填 + 让步范围必填 + 禁止让步项校验
        if (disp == DispConcession)
        {
            if (String.IsNullOrWhiteSpace(dto.Approver))
                return ServiceResult<DispositionResultDto>.Invalid("让步接收必须填写批准人");
            // 范围是让步能被追溯和被审计的前提：哪批货、多少件，事后必须查得到
            if (String.IsNullOrWhiteSpace(dto.ConcessionScope))
                return ServiceResult<DispositionResultDto>.Invalid("让步接收必须填写让步范围（订单号 / 数量）");
            if (dto.ConcessionScope.Trim().Length > 200)
                return ServiceResult<DispositionResultDto>.Invalid("让步范围最多 200 个字符");
            if (dto.ExtraVerification != null && dto.ExtraVerification.Trim().Length > 200)
                return ServiceResult<DispositionResultDto>.Invalid("额外验证要求最多 200 个字符");

            var forbidden = InspectOrderItem.FindAllForbiddenConcessionFails(order.Id, InspectionJudger.Fail);
            if (forbidden.Count > 0)
                return ServiceResult<DispositionResultDto>.Conflict("存在禁止让步的强制不合格项，不可让步接收");
        }

        // 审核是 FR-11 最需要追溯的动作：改前快照 → 改后 diff，字段级留痕
        var before = ChangeLogService.Snapshot(order, ChangeLogService.ObjectInspectionOrder);

        order.Disposition = disp;
        order.DispositionApprover = dto.Approver;
        order.DispositionDate = DateTime.Now;
        // 四个边界字段只在让步时保留；接收/拒收一律清空，避免旧值残留让人误读成「这单还在特采」
        order.ConcessionScope = disp == DispConcession ? dto.ConcessionScope?.Trim() : null;
        order.IsolationRequired = disp == DispConcession && dto.IsolationRequired;
        order.ExtraVerification = disp == DispConcession ? dto.ExtraVerification?.Trim() : null;
        order.SupplierActionRequired = disp == DispConcession && dto.SupplierActionRequired;
        order.IsLocked = true;
        order.Status = "Completed";
        order.Update();

        new ChangeLogService().Diff(ChangeLogService.ObjectInspectionOrder, order.Id.ToString(), before, order);

        return ServiceResult<DispositionResultDto>.Ok(new DispositionResultDto
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            Disposition = order.Disposition,
            Approver = order.DispositionApprover,
            DispositionDate = order.DispositionDate,
            IsLocked = order.IsLocked,
            ConcessionScope = order.ConcessionScope,
            IsolationRequired = order.IsolationRequired,
            ExtraVerification = order.ExtraVerification,
            SupplierActionRequired = order.SupplierActionRequired
        });
    }
}
