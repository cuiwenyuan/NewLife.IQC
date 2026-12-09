using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>
/// 整改记录服务（对应 Doc/07 C-10）：不合格单上挂「原因 → 临时措施 → 长期措施 → 下批验证」的轻量闭环。
/// </summary>
/// <remarks>
/// <para><b>不是完整 NCR/CAPA</b>：只记四段文字 + 责任人与期限 + 一次验证结论，不建流程引擎、不做审批树。
/// 现场要的是「上一批承诺改什么、这一批验没验」，做不到就退化成 Excel 台账。</para>
/// <para><b>只允许挂在不合格单上</b>：<c>Disposition</c> 必须是 <c>Reject</c> 或 <c>Concession</c>。
/// 合格单挂整改会让「整改台账」混入无意义记录，也让供应商对账时说不清。</para>
/// <para><b>快照由服务端填</b>：<c>OrderNo / RCNumber / RCLineNo / SupplierCode / ItemCode</c> 一律从检验单取，
/// 不信任前端传值——否则整改台账可能与检验单对不上（改单号后尤其明显）。</para>
/// <para><b>不写变更日志</b>：四段文字本身就是变更内容，审计六列（<c>UpdateUserName/UpdateTime</c>）已能回答「谁最后改的」；
/// 再灌一层 <see cref="ChangeLog"/> 只会让表膨胀，价值有限。</para>
/// </remarks>
public class RectificationService
{
    /// <summary>整改状态：进行中。</summary>
    public const String StatusOpen = "Open";

    /// <summary>整改状态：已闭环。</summary>
    public const String StatusClosed = "Closed";

    /// <summary>验证结论：待验证（新建默认）。</summary>
    public const String VerifyPending = "Pending";

    /// <summary>验证结论：验证通过（闭环）。</summary>
    public const String VerifyPass = "Pass";

    /// <summary>验证结论：验证不通过（继续跟踪）。</summary>
    public const String VerifyFail = "Fail";

    /// <summary>长文本字段上限（与列宽一致：Cause / InterimAction / LongTermAction / VerifyRemark）。</summary>
    private const Int32 MaxTextLength = 500;

    /// <summary>责任人上限。</summary>
    private const Int32 MaxOwnerLength = 50;

    /// <summary>验证批号上限（与 <see cref="InspectionOrder.ProductionBatchNo"/> 同宽）。</summary>
    private const Int32 MaxBatchNoLength = 50;

    /// <summary>整改录入内容（新增与更新共用）。</summary>
    public class RectificationInput
    {
        /// <summary>记录 Id；0 表示新增。</summary>
        public Int32 Id { get; set; }

        /// <summary>检验单 Id（必填）。</summary>
        public Int32 OrderId { get; set; }

        /// <summary>原因分析。</summary>
        public String Cause { get; set; }

        /// <summary>临时措施（本批如何处置）。</summary>
        public String InterimAction { get; set; }

        /// <summary>长期措施（供应商整改方案）。</summary>
        public String LongTermAction { get; set; }

        /// <summary>责任人。</summary>
        public String Owner { get; set; }

        /// <summary>要求完成日期。</summary>
        public DateTime? DueDate { get; set; }
    }

    /// <summary>取某张检验单的整改记录（按创建时间倒序，最近的在最前）。</summary>
    /// <param name="orderId">检验单 Id。</param>
    /// <returns>整改记录列表；无记录返回空列表。</returns>
    public IList<Rectification> ListByOrder(Int32 orderId)
    {
        if (orderId <= 0) return [];

        return Rectification.Finder.FindAllByOrderId(orderId)
            .Where(e => e.Deleted == 0)
            .OrderByDescending(e => e.CreateTime)
            .ThenByDescending(e => e.Id)
            .ToList();
    }

    /// <summary>
    /// 取某 RC 行下**未闭环**的整改记录（复检 / 继续检验时带出提示）。
    /// </summary>
    /// <param name="rcNumber">收货单号。</param>
    /// <param name="rcLineNo">收货单行号。</param>
    /// <returns>未闭环整改，按创建时间倒序；无则空列表。</returns>
    /// <remarks>
    /// 按 RC 行而不是按单号查，是因为「下批验证」天然跨单：上一批的整改要在这批的复检单上验证，
    /// 此时两张单的 <c>OrderId</c> 不同、<c>RCNumber+RCLineNo</c> 相同。
    /// </remarks>
    public IList<Rectification> ListPendingByRCLine(String rcNumber, Int32 rcLineNo)
    {
        if (rcNumber.IsNullOrWhiteSpace() || rcLineNo <= 0) return [];

        return Rectification.Finder.FindAllByRCNumberAndRCLineNo(rcNumber.Trim(), rcLineNo)
            .Where(e => e.Deleted == 0 && e.Status != StatusClosed)
            .OrderByDescending(e => e.CreateTime)
            .ThenByDescending(e => e.Id)
            .ToList();
    }

    /// <summary>新增或更新一条整改记录。</summary>
    /// <param name="input">整改内容。</param>
    /// <returns>落库后的整改记录。</returns>
    /// <exception cref="IqcBusinessException">入参缺失、检验单不存在、单据不是不合格、整改已闭环。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public Rectification Save(RectificationInput input)
    {
        if (input == null) throw new IqcBusinessException("整改内容不能为空");
        if (input.OrderId <= 0) throw new IqcBusinessException("整改记录必须关联检验单");

        var order = InspectionOrder.FindById(input.OrderId)
            ?? throw new IqcBusinessException($"检验单 {input.OrderId} 不存在");

        // 只有不合格（拒收 / 让步接收）才需要整改；合格单挂整改只会污染台账
        if (order.Disposition != StatisticsService.DispositionReject && order.Disposition != StatisticsService.DispositionConcession)
            throw new IqcBusinessException($"检验单 {order.OrderNo} 的结论是「{order.Disposition}」，只有拒收或让步接收的单据才需要整改记录");

        var cause = CheckText(input.Cause, "原因分析", true);
        var interim = CheckText(input.InterimAction, "临时措施");
        var longer = CheckText(input.LongTermAction, "长期措施");
        var owner = CheckText(input.Owner, "责任人", false, MaxOwnerLength);

        Rectification entity;
        if (input.Id > 0)
        {
            entity = Rectification.FindById(input.Id)
                ?? throw new IqcBusinessException($"整改记录 {input.Id} 不存在");

            // 不允许把整改挪到另一张单上：快照字段全是按单填的，挪单等于造假
            if (entity.OrderId != order.Id)
                throw new IqcBusinessException("整改记录不能跨检验单修改");

            // 闭环后不可改：要再跟踪就新建一条，历史留痕
            if (entity.Status == StatusClosed)
                throw new IqcBusinessException("该整改已闭环，如需继续跟踪请新建一条整改记录");
        }
        else
        {
            entity = new Rectification
            {
                OrderId = order.Id,
                Status = StatusOpen,
                VerifyResult = VerifyPending
            };
        }

        // 快照：一律以检验单为准
        entity.OrderNo = order.OrderNo;
        entity.RCNumber = order.RCNumber;
        entity.RCLineNo = order.RCLineNo;
        entity.SupplierCode = order.SupplierCode;
        entity.ItemCode = order.ItemCode;

        entity.Cause = cause;
        entity.InterimAction = interim;
        entity.LongTermAction = longer;
        entity.Owner = owner;
        entity.DueDate = input.DueDate ?? default;

        if (input.Id > 0) entity.Update(); else entity.Insert();

        return entity;
    }

    /// <summary>登记下批验证结论：通过则闭环，不通过继续跟踪。</summary>
    /// <param name="id">整改记录 Id。</param>
    /// <param name="verifyBatchNo">验证批号（哪一批货验证的，必填）。</param>
    /// <param name="result">结论：Pass / Fail。</param>
    /// <param name="remark">验证说明（可选）。</param>
    /// <returns>更新后的整改记录。</returns>
    /// <exception cref="IqcBusinessException">记录不存在、已闭环、结论或批号不合法。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public Rectification Verify(Int32 id, String verifyBatchNo, String result, String remark)
    {
        var entity = Rectification.FindById(id)
            ?? throw new IqcBusinessException($"整改记录 {id} 不存在");

        if (entity.Status == StatusClosed)
            throw new IqcBusinessException("该整改已闭环，无需重复验证");

        var batchNo = CheckText(verifyBatchNo, "验证批号", true, MaxBatchNoLength);

        var conclusion = (result ?? String.Empty).Trim();
        if (!String.Equals(conclusion, VerifyPass, StringComparison.OrdinalIgnoreCase)
            && !String.Equals(conclusion, VerifyFail, StringComparison.OrdinalIgnoreCase))
            throw new IqcBusinessException("验证结论只能是 Pass 或 Fail");

        var note = CheckText(remark, "验证说明");

        entity.VerifyBatchNo = batchNo;
        entity.VerifyResult = String.Equals(conclusion, VerifyPass, StringComparison.OrdinalIgnoreCase) ? VerifyPass : VerifyFail;
        entity.VerifyDate = DateTime.Now;
        entity.VerifyRemark = note;
        // 通过才闭环；不通过保持 Open，让「未闭环整改」列表继续挂着这批货
        entity.Status = entity.VerifyResult == VerifyPass ? StatusClosed : StatusOpen;
        entity.Update();

        return entity;
    }

    /// <summary>去空格 + 长度校验；必填项为空时抛业务异常。</summary>
    private static String CheckText(String value, String field, Boolean required = false, Int32 max = MaxTextLength)
    {
        var text = value?.Trim();
        if (text.IsNullOrEmpty())
        {
            if (required) throw new IqcBusinessException($"{field}不能为空");
            return null;
        }

        if (text.Length > max) throw new IqcBusinessException($"{field}最多 {max} 个字符");

        return text;
    }
}
