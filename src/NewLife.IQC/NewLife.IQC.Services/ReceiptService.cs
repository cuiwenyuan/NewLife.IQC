using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Contracts;

namespace NewLife.IQC.Services;

/// <summary>
/// 收货建单服务：将仓库收货单（Receipt + 收货单行）转换为检验单（InspectionOrder）及录入网格。
/// </summary>
/// <remarks>
/// 核心流程（对应需求 FR-03 / FR-09）：
/// <list type="number">
///   <item><description>幂等：以业务自然键「收货单号」为主、<c>ExternalReceiptId</c> 为辅，重复推送返回已存在结果。</description></item>
///   <item><description>查物料默认“已发布”检验方案并冻结版本号到检验单（标准快照，历史可重现）。</description></item>
///   <item><description>无方案 → 降级建空单（PlanId=0、无快照行，警告提示），不中断收货建单——
///   前端录入页已支持「未配置方案 → 首次手动添加检验项」，两条路径口径一致（2026-12-04 用户定调）；
///   料号主数据缺失仍失败（上游同步问题，建了空单也无法配置）。</description></item>
///   <item><description>按抽样双模式计算三类件数（默认 5/3/1，钳制到系统上限），生成检验单项标准快照与逐件空网格（默认合格）。</description></item>
///   <item><description>物料级 N/A（<c>InspectPlanLine.IsApplicable=false</c>）项目排除，不进网格、不进判定分母。</description></item>
/// </list>
/// 全部写入包在同一数据库事务内，保证跨实体一致性。
/// </remarks>
public class ReceiptService
{
    #region 字段
    private readonly Int32 _maxSampleCount;
    #endregion

    #region 构造
    /// <summary>
    /// 初始化收货建单服务。
    /// </summary>
    /// <param name="maxSampleCount">抽样件数上限（系统参数 MaxSampleCount，当前 10）。</param>
    public ReceiptService(Int32 maxSampleCount = 10) => _maxSampleCount = maxSampleCount;
    #endregion

    #region 主流程
    /// <summary>
    /// 收货建单结果（服务端内部结果，携带实体）。
    /// </summary>
    /// <remarks>
    /// ★ 与对外契约 <see cref="NewLife.IQC.Contracts.ReceiptGenResult"/> 刻意区分：
    /// 那个只有「是否重复 + 检验单号」，是不带 XCode 依赖的响应体；本类型含 <see cref="Receipt"/>
    /// 与 <see cref="InspectionOrder"/> 实体，只在服务端内部流转。
    /// </remarks>
    public class ReceiptImportResult
    {
        /// <summary>是否为重复推送（幂等命中）。</summary>
        public Boolean IsDuplicate { get; set; }
        /// <summary>收货单（新建或已存在）。</summary>
        public Receipt Receipt { get; set; }
        /// <summary>本次生成的检验单集合（幂等命中时为空）。</summary>
        public IList<InspectionOrder> Orders { get; set; } = new List<InspectionOrder>();
        /// <summary>缺规格警告（Doc/18 P2）：按单据行记录「料号缺 N 项尺寸规格」；宽松模式下不阻塞建单，质检员就地补录后可检。</summary>
        public IList<String> MissingSpecWarnings { get; set; } = new List<String>();

        /// <summary>无方案降级警告（2026-12-04 用户定调）：按单据行记录「料号暂无可用检验方案，已建空单」；
        /// 建单不再因方案缺失中断，QE 在检验录入页手动添加检验项或在后台绑定方案后下次建单自动带出。</summary>
        public IList<String> NoPlanWarnings { get; set; } = new List<String>();
    }

    /// <summary>
    /// 由收货单 + 收货单行生成检验单与录入网格。
    /// </summary>
    /// <param name="receipt">收货单（RCNumber 必填；ExternalReceiptId 用于幂等）。</param>
    /// <param name="lines">收货单行集合（每行绑定一个 Sequence = 一检验单）。</param>
    /// <returns>建单结果（含生成或已存在的检验单）。</returns>
    /// <remarks>
    /// 创建人/创建时间不在这里传参：由实体 <c>OnInsert</c> 钩子从 <c>AuditContext</c> 统一填充，
    /// 避免控制器、外部接口、复检、后台维护页各写一套口径（见 Doc/09）。
    /// </remarks>
    /// <exception cref="ArgumentException">收货单号为空或行集合为空。</exception>
    /// <exception cref="IqcBusinessException">某行物料缺少主数据，或同一张单内行号重复。</exception>
    public ReceiptImportResult GenerateFromReceipt(Receipt receipt, IList<ReceiptLine> lines)
    {
        if (String.IsNullOrEmpty(receipt.RCNumber))
            throw new ArgumentException("收货单号(RCNumber)不能为空", nameof(receipt));
        if (lines == null || lines.Count == 0)
            throw new ArgumentException("收货单行不能为空", nameof(lines));

        // 幂等（2026-12-08 加固）：先按业务自然键「收货单号」判重，再按外部单据标识判重。
        //
        // 只认 ExternalReceiptId 会漏判：ERP 侧该字段可能随推送批次变化（带时间戳/批次号），
        // 于是同一张 RC 被当成新单重建——收货单抬头能插进去，但检验单会撞
        // IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount 唯一索引，异常冒泡成 HTTP 500。
        // SyncAgent 把 5xx 当链路故障 → 整轮中断且水位不推进 → 下一轮再推同样的单再炸，
        // 现场表现就是「每次同步都报服务器内部错误」（2026-12-08）。
        var duplicate = Receipt.Finder.FindByRCNumber(receipt.RCNumber);
        if (duplicate == null && !String.IsNullOrEmpty(receipt.ExternalReceiptId))
            duplicate = Receipt.FindByExternalReceiptId(receipt.ExternalReceiptId);
        if (duplicate != null) return DuplicateResult(duplicate);

        // 同一张单内行号必须唯一：在撞唯一索引之前给出可读原因（400），不靠数据库报错兜底
        var dupLineNos = lines.GroupBy(e => e.RCLineNo).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        if (dupLineNos.Length > 0)
            throw new IqcBusinessException($"收货单 {receipt.RCNumber} 行号重复（{String.Join("、", dupLineNos)}），请核对上游数据后重推");

        var result = new ReceiptImportResult { Receipt = receipt };

        // 检验项目字典一次预载：一张收货单多行、每行多个方案项时，原实现逐项 FindByInspectItemCode，
        // 是多行建单的主要查询放大点。字典表量级小，整表一次读取即可。
        var inspectItems = InspectItem.FindAll().ToDictionary(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);

        // 料号主数据一次预载（分块 IN，避开 SQL Server 参数上限）：多行收货单不再逐行 FindByItemCode，
        // 同一份实体同时交给方案解析复用，省掉 FindEffectivePlans 内部对同一料号的二次查询。
        var itemByCode = new Dictionary<String, ItemMaster>(StringComparer.OrdinalIgnoreCase);
        var itemCodes = lines
            .Select(e => e.ItemCode?.Trim())
            .Where(code => !String.IsNullOrEmpty(code))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        const Int32 ItemCodeBatchSize = 800;
        for (var i = 0; i < itemCodes.Count; i += ItemCodeBatchSize)
        {
            var chunk = itemCodes.GetRange(i, Math.Min(ItemCodeBatchSize, itemCodes.Count - i));
            foreach (var item in ItemMaster.Finder.FindByCodes(chunk))
                itemByCode[item.ItemCode] = item;
        }

        // 跨实体事务：所有实体共享 Default 连接，取该连接的 DAL 开启事务（BeginTransaction 计数语义）
        var dal = Receipt.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            receipt.Status = "Pending";
            if (String.IsNullOrEmpty(receipt.Source)) receipt.Source = "Manual";
            receipt.Insert();

            foreach (var line in lines)
            {
                line.ReceiptId = receipt.Id;
                line.RCNumber = receipt.RCNumber;

                // 分类模板解析：料号例外 > 产品分类默认，三模板汇总成一张检验单（Doc/13 v2.0）。
                // 宽松化（2026-12-04 用户定调）：前端录入页已支持「未配置方案 → 首次手动添加检验项」，
                // 收货建单不再因无方案/未发布/停用中断——降级建空单（PlanId=0、无快照行）+ 警告提示。
                // 料号主数据缺失仍失败：那是上游同步问题，建了空单录入页也无法配置。
                var itemCode = line.ItemCode?.Trim();
                if (itemCode == null || !itemByCode.TryGetValue(itemCode, out var itemMaster))
                    throw new IqcBusinessException($"料号 {line.ItemCode} 不存在，请先同步物料主数据后再建单");

                var resolver = new PlanResolveService();
                EffectivePlanSet plans;
                try
                {
                    plans = resolver.FindEffectivePlans(itemMaster);
                }
                catch (IqcBusinessException ex)
                {
                    plans = null;
                    result.NoPlanWarnings.Add(
                        $"{line.RCNumber}/{line.RCLineNo} 料号 {line.ItemCode} 暂无可用检验方案（{ex.Message}），已建空单，请在检验录入页手动添加检验项");
                }

                var primaryPlan = plans?.Primary;
                line.PlanId = primaryPlan?.Id ?? 0;

                var order = BuildOrder(receipt, line, primaryPlan);
                order.VisualPlanId = plans?.Visual?.Id ?? 0;
                order.FunctionPlanId = plans?.Function?.Id ?? 0;
                order.DimensionPlanId = plans?.Dimension?.Id ?? 0;
                order.Insert();
                line.InspectCount = order.InspectCount;
                line.Insert();

                // 汇总后的适用明细 → 检验项标准快照 + 逐件网格。
                // 宽松模式（Doc/18 P2）：缺规格测量项跳过不建快照行（不按 0 建快照，0 会误判合格），
                // 收货建单不再因缺规格中断；质检员在录入页就地补录后，配置区可补加该项。
                // 无方案降级单：无快照行，录入页手动添加检验项后提交。
                if (plans != null)
                {
                    var missing = new List<MissingSpecItem>();
                    // 复用上面已解析的方案集合：原实现再调 FindEffectiveItemsLenient(itemCode) 会把
                    // 料号/分类/模板/明细整套再解析一遍，多行收货单上每行都翻倍
                    var planItems = resolver.FindEffectiveItemsLenient(line.ItemCode, plans, missing);
                    if (missing.Count > 0)
                        result.MissingSpecWarnings.Add(
                            $"{line.RCNumber}/{line.RCLineNo} 料号 {line.ItemCode} 缺 {missing.Count} 项尺寸规格（{String.Join("、", missing.Select(m => m.ItemName))}），已在录入页就地补录后可用");
                    foreach (var pi in planItems)
                    {
                        if (pi.IsApplicable == false) continue;

                        inspectItems.TryGetValue(pi.InspectItemCode, out var dict);
                        var itemName = dict?.ItemName ?? pi.InspectItemCode;
                        var sampleCount = ResolveItemSampleCount(pi, order);

                        var oi = SamplingService.CreateOrderItemFromPlan(pi, itemName, sampleCount, SamplingService.SourceFromPlan);
                        oi.OrderId = order.Id;
                        oi.Insert();

                        var valueType = SamplingService.ResolveValueType(pi.Category);
                        var grid = SamplingService.CreateRecordGrid(order.Id, oi.Id, sampleCount, valueType);
                        foreach (var rec in grid) rec.Insert();
                    }
                }

                result.Orders.Add(order);
            }

            dal.Commit();
        }
        catch (Exception ex)
        {
            dal.Rollback();
            throw NormalizeConflict(ex, receipt.RCNumber);
        }

        return result;
    }

    /// <summary>构造幂等命中结果：不回带检验单号（沿用既有契约，调用方据 IsDuplicate 跳过建单）。</summary>
    /// <param name="receipt">库中已存在的收货单。</param>
    /// <returns>幂等命中结果。</returns>
    private static ReceiptImportResult DuplicateResult(Receipt receipt) => new() { IsDuplicate = true, Receipt = receipt };

    /// <summary>把唯一键/主键冲突归一为业务异常（HTTP 400）。</summary>
    /// <remarks>
    /// 约束冲突属于「这一张单的数据有问题」（重复推送、行号重复），不是链路故障。
    /// 若让它冒泡成 500，SyncAgent 会按 <c>IsChainFailure</c> 判定整轮同步失败、水位不推进，
    /// 下一轮再推同一张单再失败，形成永久卡死（2026-12-08 现场）。
    /// <para>
    /// XCode 把数据库异常包成 <c>XSqlException</c>，它本身不带错误号，真正的编号在内层
    /// <c>SqlException.Number</c>（2601 唯一索引、2627 唯一约束）。这里沿 InnerException 链找它；
    /// 没命中则原样抛出——连接断开之类的真故障仍应是 500。
    /// </para>
    /// </remarks>
    /// <param name="ex">事务内抛出的原始异常。</param>
    /// <param name="rcNumber">收货单号（用于给出可定位的文案）。</param>
    /// <returns>归一后的异常。</returns>
    private static Exception NormalizeConflict(Exception ex, String rcNumber)
    {
        if (!IsDuplicateKey(ex)) return ex;

        return new IqcBusinessException(
            $"收货单 {rcNumber} 与库中已有数据冲突（唯一键重复），本次已回滚。请核对该收货单是否重复推送、或行号是否重复。");
    }

    /// <summary>判断异常链里是否有唯一键/唯一约束冲突（SQL Server 2601 / 2627）。</summary>
    /// <param name="ex">待判定的异常。</param>
    /// <returns>命中返回 true。</returns>
    private static Boolean IsDuplicateKey(Exception ex)
    {
        for (var e = ex; e != null; e = e.InnerException)
        {
            var pi = e.GetType().GetProperty("Number");
            if (pi == null || pi.PropertyType != typeof(Int32)) continue;

            if (pi.GetValue(e) is Int32 number && (number == 2601 || number == 2627)) return true;
        }

        return false;
    }
    #endregion

    /// <summary>
    /// 由「接口契约」收货单生成检验单（API-00 推送与 API-07 拉取共用入口）。
    /// </summary>
    /// <param name="item">收货单同步行（含抬头与行）。</param>
    /// <returns>建单结果（含生成或已存在的检验单）。</returns>
    /// <remarks>
    /// 与 <see cref="GenerateFromReceipt"/> 的分工：本方法只做「契约 → 实体」映射与入参校验，
    /// 幂等、方案冻结、抽样、事务全部复用后者。两条链路（上游推、本系统拉）因此只有一套建单口径。
    /// <para>
    /// <see cref="ReceiptSyncItem.Source"/> 为空时置为 <c>Sync</c>，与 API-00 默认的 <c>Api</c> 区分，
    /// 便于事后统计「这张单是推过来的还是拉过来的」。
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">收货单号或行集合为空。</exception>
    /// <exception cref="IqcBusinessException">某行物料缺少主数据（方案缺失已降级建空单，不再失败）。</exception>
    public ReceiptImportResult Import(ReceiptSyncItem item)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (String.IsNullOrWhiteSpace(item.RCNumber))
            throw new ArgumentException("收货单号(RCNumber)不能为空", nameof(item));
        if (item.Lines == null || item.Lines.Count == 0)
            throw new ArgumentException("收货单行不能为空", nameof(item));

        var receipt = new Receipt
        {
            RCNumber = item.RCNumber.Trim(),
            PONumber = item.PONumber,
            SupplierCode = item.SupplierCode,
            ReceivedQty = item.ReceivedQty,
            ReceiptDate = item.ReceiptDate,
            ExternalReceiptId = item.ExternalReceiptId,
            Source = String.IsNullOrEmpty(item.Source) ? "Sync" : item.Source
        };

        var lines = new List<ReceiptLine>(item.Lines.Count);
        foreach (var line in item.Lines)
        {
            lines.Add(new ReceiptLine
            {
                RCNumber = receipt.RCNumber,
                RCLineNo = line.RCLineNo,
                PONumber = String.IsNullOrEmpty(line.PONumber) ? item.PONumber : line.PONumber,
                POLineNo = line.POLineNo,
                SequenceNo = line.SequenceNo,
                ItemCode = line.ItemCode,
                ProductionBatchNo = line.ProductionBatchNo?.Trim(),
                OrderQty = line.OrderQty,
                ReceivedQty = line.ReceivedQty,
                InspectCount = 0
            });
        }

        return GenerateFromReceipt(receipt, lines);
    }

    #region 内部：检验单构造
    /// <summary>
    /// 构造一张检验单抬头（状态 Pending，抽样双模式默认 5/3/1，钳制上限）。
    /// </summary>
    /// <param name="receipt">收货单抬头（单号快照来源）。</param>
    /// <param name="line">收货单行（行号/料号/数量快照来源，InspectCount 就地递增回写）。</param>
    /// <param name="plan">主方案快照来源；null 表示无方案降级单（PlanId=0、版本 0，录入页首次手动配置）。</param>
    private InspectionOrder BuildOrder(Receipt receipt, ReceiptLine line, InspectPlan plan)
    {
        var counts = SamplingService.ResolveSampleCounts(
            SamplingService.ModeCategory,
            unified: 0,
            visual: 5, dimension: 3, function: 1,
            maxLimit: _maxSampleCount);

        var inspectCount = line.InspectCount > 0 ? line.InspectCount : 1;
        line.InspectCount = inspectCount;

        return new InspectionOrder
        {
            OrderNo = GenerateOrderNo(),
            RCNumber = receipt.RCNumber,
            RCLineNo = line.RCLineNo,
            PONumber = line.PONumber,
            POLineNo = line.POLineNo,
            SequenceNo = line.SequenceNo,
            InspectCount = inspectCount,
            ItemCode = line.ItemCode,
            SupplierCode = receipt.SupplierCode,
            // 生产批号随行快照：同批到货可能拆多个 RC 行，抬头上带着才能跨行追溯
            ProductionBatchNo = line.ProductionBatchNo?.Trim(),
            PlanId = plan?.Id ?? 0,
            PlanVersion = plan?.Version ?? 0,
            SampleMode = SamplingService.ModeCategory,
            SampleCountVisual = counts.Visual,
            SampleCountDimension = counts.Dimension,
            SampleCountFunction = counts.Function,
            Status = "Pending",
            Disposition = "Pending",
            IsLocked = false
        };
    }

    /// <summary>
    /// 按检验类别取该项的抽检件数（落在该项所属类别的区块件数上）。
    /// </summary>
    private static Int32 ResolveItemSampleCount(InspectPlanLine planItem, InspectionOrder order)
    {
        return planItem.Category switch
        {
            InspectionJudger.CategoryVisual => order.SampleCountVisual,
            InspectionJudger.CategoryDimension => order.SampleCountDimension,
            InspectionJudger.CategoryFunction => order.SampleCountFunction,
            _ => order.SampleCountVisual
        };
    }

    /// <summary>
    /// 生成检验单号（委托 <see cref="SamplingService.GenerateOrderNo"/>，保证两处单号规则一致）。
    /// </summary>
    private static String GenerateOrderNo() => SamplingService.GenerateOrderNo();
    #endregion

    #region 取消收货单
    /// <summary>
    /// 收货单取消结果。
    /// </summary>
    public class CancellationResult
    {
        /// <summary>被取消的收货单。</summary>
        public Receipt Receipt { get; set; }

        /// <summary>本次置为已作废的检验单数量。</summary>
        public Int32 AffectedOrders { get; set; }
    }

    /// <summary>
    /// 取消收货单（FR-09 API-05）：整单作废，关联检验单全部置为已作废。
    /// </summary>
    /// <param name="rcNumber">收货单号。</param>
    /// <returns>取消结果；收货单不存在返回 <c>null</c>。</returns>
    /// <remarks>
    /// 幂等：已作废的检验单会被跳过，重复调用不报错，返回的 <see cref="CancellationResult.AffectedOrders"/> 为本次实际变更数。
    /// 取消原因当前不落库（<see cref="InspectionOrder"/> 与 <see cref="Receipt"/> 均无备注字段），
    /// 由调用方通过接口日志（<see cref="ApiLog"/>）留存。
    /// </remarks>
    public CancellationResult CancelByRCNumber(String rcNumber)
    {
        if (String.IsNullOrWhiteSpace(rcNumber)) return null;

        var receipt = Receipt.FindByRCNumber(rcNumber.Trim());
        if (receipt == null) return null;

        var affected = InspectionOrder.VoidByRCNumber(receipt.RCNumber);

        receipt.Status = "Voided";
        receipt.Update();

        return new CancellationResult { Receipt = receipt, AffectedOrders = affected };
    }
    #endregion
}
