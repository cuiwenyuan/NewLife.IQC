using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>
/// 检验单写入编排服务：提交（含三级判定）、存草稿、删草稿。
/// </summary>
/// <remarks>
/// 从 <c>InspectionOrderController</c> 抽出来的原因：这些动作原本约 500 行「查重 → 事务 → 实体增删改 → 判定 → 留痕」
/// 全部写在控制器里，控制器既做 HTTP 适配又做业务编排，两件事互相干扰、也难单测。
/// 现在控制器只负责「路由 + 权限 + 结果映射成 HTTP」，业务编排集中在这里。
/// <para>
/// 失败语义用 <see cref="ServiceResult{T}"/> 表达（不合法 / 不存在 / 冲突），服务层不感知 HTTP 状态码；
/// 数据库异常等意外继续向上抛，由 <c>ApiExceptionFilter</c> 统一转 500。
/// </para>
/// <para>
/// 所有写入包在同一个数据库事务内（跨检验单 / 检验项 / 逐件记录 / 缺陷记录 / 变更日志），
/// 任一步失败整单回滚，不会留下半张单。
/// </para>
/// </remarks>
public class InspectionOrderSubmitService
{
    /// <summary>生产批号长度上限（与 <c>InspectionOrder.ProductionBatchNo</c> 列宽一致）。</summary>
    public const Int32 MaxProductionBatchNoLength = 50;

    /// <summary>抽样件数上限（系统参数 MaxSampleCount，当前 10）。</summary>
    public const Int32 MaxSampleCount = 10;

    #region 提交
    /// <summary>
    /// 提交检验单（含逐件值），服务端运行判定并落库。
    /// </summary>
    /// <param name="dto">检验单提交内容（检验项 + 逐件网格，可带继续检验的原单 Id）。</param>
    /// <returns>
    /// 判定结果；入参不合法返回 <see cref="ServiceStatus.Invalid"/>，
    /// 原单不存在返回 <see cref="ServiceStatus.NotFound"/>，
    /// 状态不符或 RC 行被占用返回 <see cref="ServiceStatus.Conflict"/>。
    /// </returns>
    /// <remarks>
    /// 带 <see cref="InspectionOrderSubmitDto.UpdateOrderId"/> 时对已有 Pending/InProgress/Draft 单就地提交，
    /// 用于查询页「继续检验」（预建单已占用 RC 行，不能新建）。
    /// </remarks>
    /// <example>
    /// 控制器只做状态码映射，判定与落库都在服务内完成：
    /// <code>
    /// var result = new InspectionOrderSubmitService().Submit(dto);
    /// if (!result.IsSuccess) return BadRequest(new { code = result.Status, message = result.Message });
    /// return Ok(new { orderId = result.Value.OrderId, orderNo = result.Value.OrderNo });
    /// </code>
    /// </example>
    public ServiceResult<OrderSubmitResultDto> Submit(InspectionOrderSubmitDto dto)
    {
        // 量具硬拦截与软提示共用同一份字典：原实现 Validate / CollectGaugeWarnings 各查一遍台账
        var gauges = LoadGauges(dto);
        var invalid = Validate(dto, gauges);
        if (invalid != null) return ServiceResult<OrderSubmitResultDto>.Invalid(invalid);

        // 非阻断提示（Doc/19 决议②）：台账量具未登记校准到期日 → 放行但随结果带回，前端弹一次提示
        var gaugeWarnings = CollectGaugeWarnings(dto, gauges);

        // 继续检验：对已存在的 Pending/InProgress/Draft 单就地提交，不新建、不删旧单。
        // 这类单由收货单/复检服务预建，已占用 RC 行；新建会撞唯一索引并留下孤儿单。
        InspectionOrder existingOrder = null;
        if (dto.UpdateOrderId is > 0)
        {
            existingOrder = InspectionOrder.FindById(dto.UpdateOrderId.Value);
            if (existingOrder == null)
                return ServiceResult<OrderSubmitResultDto>.NotFound($"检验单 {dto.UpdateOrderId} 不存在");

            // Draft 也允许就地提交：录入阶段存草稿后即可上传缺陷照片（照片按 OrderId 关联），
            // 若仍走「删草稿 + 新建单」会让照片变成孤儿。就地提交保留单号与照片关联。
            if (existingOrder.Status != "Pending" && existingOrder.Status != "InProgress" && existingOrder.Status != "Draft")
                return ServiceResult<OrderSubmitResultDto>.Conflict(
                    $"检验单 {existingOrder.OrderNo} 已是 {existingOrder.Status} 状态，不能继续提交");

            // 就地提交不允许把 RC 行改成另一张单占用的行
            var taken = InspectionOrder.FindByRCAndLine(dto.RCNumber.Trim(), dto.RCLineNo, existingOrder.InspectCount);
            if (taken != null && taken.Id != existingOrder.Id)
                return ServiceResult<OrderSubmitResultDto>.Conflict(
                    $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已存在检验单 {taken.OrderNo}，如需重检请走复检流程");
        }
        else
        {
            // 重复提交前置校验：同一 RC 行同一检验次序只能有一张检验单
            // （数据库有唯一约束 RCNumber+RCLineNo+InspectCount，此处提前拦截给出可读提示，避免落到 500）
            var exists = InspectionOrder.FindByRCAndLine(dto.RCNumber.Trim(), dto.RCLineNo, 0);
            if (exists != null)
                return ServiceResult<OrderSubmitResultDto>.Conflict(
                    $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已存在检验单 {exists.OrderNo}，如需重检请走复检流程");
        }

        // 继续检验路径的「改前快照」：新建单没有改前状态，保持空（创建事实由审计列表达）
        IDictionary<String, String> beforeChange = null;

        var dal = InspectionOrder.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            InspectionOrder order;
            // 就地提交会重建检验项（ItemId 变化）。草稿阶段已上传的缺陷照片按 ItemId 关联，
            // 子表删重建前先记下「检验项名称 → 照片」，保存后按名称重挂新 ItemId。
            Dictionary<String, List<DefectPhoto>> photosByItem = null;
            if (existingOrder != null)
            {
                // 保留原单号/创建时间/检验次序，仅覆盖业务字段并重建子表
                order = existingOrder;
                // 继续检验会改业务字段（料号/供应商/RC/方案快照），改前留快照，提交后 diff
                beforeChange = ChangeLogService.Snapshot(order, ChangeLogService.ObjectInspectionOrder);
                photosByItem = DefectPhoto.Finder.FindAllByOrderId(order.Id).ToList()
                    .GroupBy(p => InspectOrderItem.FindById(p.ItemId)?.ItemName ?? String.Empty)
                    .ToDictionary(g => g.Key, g => g.ToList());
                ApplyOrderFields(order, dto);
                order.Update();
                RemoveChildren(order.Id);
            }
            else
            {
                order = CreateOrder(dto);
                order.Insert();
            }

            var saved = SaveItemsAndRecords(order, dto);

            // 重建子表后把草稿阶段上传的照片重挂到新检验项；FilePath 保留原值（取图按路径，不受影响）
            if (photosByItem != null && photosByItem.Count > 0)
            {
                var newItems = InspectOrderItem.Finder.FindAllByOrderId(order.Id).ToList();
                foreach (var pair in photosByItem)
                {
                    var newItem = newItems.FirstOrDefault(i => i.ItemName == pair.Key);
                    if (newItem == null) continue;
                    foreach (var photo in pair.Value)
                    {
                        photo.ItemId = newItem.Id;
                        photo.Update();
                    }
                }
            }

            // L2 单项判定（含 N/A 不计入分母、未录默认合格）
            var l2 = new List<InspectionJudger.ItemL2Result>();
            var itemResults = new List<ItemResultDto>();
            foreach (var (oi, records) in saved)
            {
                var itemResult = InspectionJudger.JudgeItem(records, oi, InspectionJudger.NoValueJudgment.Pass);
                oi.ItemResult = itemResult;
                oi.Update();

                l2.Add(new InspectionJudger.ItemL2Result
                {
                    ItemResult = itemResult,
                    IsKeyItem = oi.IsKeyItem,
                    ForbidConcession = oi.ForbidConcession
                });
                itemResults.Add(new ItemResultDto
                {
                    InspectItemCode = oi.InspectItemCode,
                    ItemName = oi.ItemName,
                    ItemResult = itemResult
                });
            }

            // L3 整批判定（关键项一票否决 + 禁止让步）
            var batch = InspectionJudger.JudgeBatch(l2);
            order.Disposition = batch.Disposition;
            order.Status = "Review";  // 判定完成、待人工审核/处置（FR-06/FR-07）；审核端点锁定后转 Completed
            order.SubmitTime = DateTime.Now;
            order.Update();

            // 与业务写入同事务：日志跟着回滚，不会出现「单没提交但日志说有变更」
            if (beforeChange != null)
                new ChangeLogService().Diff(ChangeLogService.ObjectInspectionOrder, order.Id.ToString(), beforeChange, order);

            dal.Commit();

            return ServiceResult<OrderSubmitResultDto>.Ok(new OrderSubmitResultDto
            {
                OrderId = order.Id,
                OrderNo = order.OrderNo,
                Disposition = batch.Disposition,
                ForbidConcession = batch.ForbidConcession,
                HasKeyItemFail = batch.HasKeyItemFail,
                Items = itemResults,
                Warnings = gaugeWarnings
            });
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }
    #endregion

    #region 存草稿
    /// <summary>
    /// 中途存草稿：保存检验单/项/逐件记录，但跳过三级判定，状态置 Draft，供后续续录/提交。
    /// </summary>
    /// <param name="dto">
    /// 与提交相同的检验单内容。续录场景须带 <see cref="InspectionOrderSubmitDto.DraftId"/>，
    /// 服务端据此**就地更新**原草稿；不带动新建一张草稿。
    /// </param>
    /// <returns>
    /// 草稿结果；入参不合法返回 <see cref="ServiceStatus.Invalid"/>，
    /// 草稿不存在返回 <see cref="ServiceStatus.NotFound"/>，
    /// 已提交不可改回草稿 / RC 行被占用返回 <see cref="ServiceStatus.Conflict"/>。
    /// </returns>
    /// <remarks>
    /// 新建草稿同样校验 RC 行唯一性——数据库有唯一索引 (RCNumber,RCLineNo,InspectCount)，
    /// 不提前拦截会让重复草稿插入落到 500；命中时给冲突提示。
    /// </remarks>
    public ServiceResult<DraftResultDto> SaveDraft(InspectionOrderSubmitDto dto)
    {
        var invalid = Validate(dto, LoadGauges(dto));
        if (invalid != null) return ServiceResult<DraftResultDto>.Invalid(invalid);

        // 续录更新：校验放在事务外，避免 BeginTransaction 后 return 留下悬挂事务
        InspectionOrder existing = null;
        if (dto.DraftId is > 0)
        {
            existing = InspectionOrder.FindById(dto.DraftId.Value);
            if (existing == null)
                return ServiceResult<DraftResultDto>.NotFound($"草稿 {dto.DraftId} 不存在");
            if (existing.Status != "Draft")
                return ServiceResult<DraftResultDto>.Conflict(
                    $"检验单 {existing.OrderNo} 已是 {existing.Status} 状态，不能改回草稿；如需继续录入请新建检验单");
        }

        // 新建草稿同样要查重（与提交端点同口径）：数据库唯一索引
        // IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount 不允许同 RC 行同检验次数有两张单，
        // 不提前拦截就会在 Insert 阶段抛异常、被过滤器打成 500。
        // 必须放在 BeginTransaction 之前，避免提前 return 留下悬挂事务。
        if (existing == null)
        {
            var taken = InspectionOrder.FindByRCAndLine(dto.RCNumber.Trim(), dto.RCLineNo, 0);
            if (taken != null)
            {
                var message = taken.Status == "Draft"
                    ? $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已有草稿 {taken.OrderNo}，请到「检验单查询」继续录入（续录会就地更新原草稿）"
                    : $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已存在检验单 {taken.OrderNo}，如需重检请走复检流程";
                return ServiceResult<DraftResultDto>.Conflict(message);
            }
        }

        var dal = InspectionOrder.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            InspectionOrder order;
            if (existing != null)
            {
                // 就地更新：保留原单号与创建时间，清空子表后按新内容重建。
                // 这样不会插入第二条同 RC 行的单据，也就不会撞唯一索引。
                order = existing;
                ApplyOrderFields(order, dto);
                order.Update();
                RemoveChildren(order.Id);
            }
            else
            {
                order = CreateOrder(dto);
                order.Status = "Draft";
                order.Insert();
            }

            SaveItemsAndRecords(order, dto); // 仅落库，不判定

            dal.Commit();
            return ServiceResult<DraftResultDto>.Ok(new DraftResultDto
            {
                OrderId = order.Id,
                OrderNo = order.OrderNo,
                Status = order.Status
            });
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }
    #endregion

    #region 删草稿
    /// <summary>
    /// 删除草稿：仅允许删除 Status=Draft 的中间态，已提交/已处置的检验单不可删除（数据完整性）。
    /// 级联删除逐件记录、检验项与不合格描述。
    /// </summary>
    /// <param name="id">待删除检验单 Id。</param>
    /// <returns>删除结果；不存在返回 <see cref="ServiceStatus.NotFound"/>，非草稿返回 <see cref="ServiceStatus.Conflict"/>。</returns>
    public ServiceResult<Boolean> DeleteDraft(Int32 id)
    {
        var order = InspectionOrder.FindById(id);
        if (order == null)
            return ServiceResult<Boolean>.NotFound($"检验单 {id} 不存在");
        if (order.Status != "Draft")
            return ServiceResult<Boolean>.Conflict("仅草稿可删除；已提交/已处置的检验单不可删除");

        var dal = InspectionOrder.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            RemoveChildren(order.Id);
            order.Delete();
            dal.Commit();
            return ServiceResult<Boolean>.Ok(true);
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }
    #endregion

    #region 入参校验
    /// <summary>
    /// 提交与存草稿共用的入参校验（RC 必填、生产批号与缺陷编码列宽）。
    /// </summary>
    /// <param name="dto">提交内容。</param>
    /// <param name="gauges">本次涉及的量具字典（编号 → 台账行），由 <see cref="LoadGauges"/> 一次预载。</param>
    /// <returns>校验通过返回 null，否则返回可直接展示的失败提示。</returns>
    private static String Validate(InspectionOrderSubmitDto dto, IDictionary<String, Gauge> gauges)
    {
        if (dto == null || dto.Items == null || dto.Items.Count == 0)
            return "至少包含一个检验项";

        // JSON 显式传 null 会把列表属性置空，落库阶段 foreach 会抛 NullReferenceException（500）。
        // 逐件网格是必填结构（可以为空列表表示 0 件），这里提前拦成可读的 400。
        if (dto.Items.Any(i => i?.Pieces == null))
            return "检验项的逐件数据不能为空（无检验件请传空数组）";

        // RC 号必填：收货单号是检验单的业务主键之一（唯一索引 RCNumber+RCLineNo+InspectCount）。
        // 空值曾穿透到数据库撞唯一键报 500（空 RC 单天生只能存在一张），此处提前拦截为 400。
        if (String.IsNullOrWhiteSpace(dto.RCNumber))
            return "收货单号 RC 不能为空";

        // 生产批号列宽 nvarchar(50)：超长会被数据库截断或报错（落成 500），提前拦成可读的提示
        if (!String.IsNullOrWhiteSpace(dto.ProductionBatchNo) && dto.ProductionBatchNo.Trim().Length > MaxProductionBatchNoLength)
            return $"生产批号最多 {MaxProductionBatchNoLength} 个字符";

        // 缺陷类型编码长度前置校验：列宽 nvarchar(50)，超长到数据库会被截断或报错（落成 500）。
        var longDefectCode = dto.Items
            .Where(i => i.Pieces != null)
            .SelectMany(i => i.Pieces)
            .Select(p => p.DefectCode?.Trim())
            .FirstOrDefault(c => !String.IsNullOrEmpty(c) && c.Length > 50);
        if (longDefectCode != null)
            return $"缺陷类型编码最多 50 个字符：{longDefectCode}";

        // 缺规格兜底（Doc/18 P2）：测量项必须有标准值/上下限，否则落库快照全是 0/空，
        // 数值判定会把任何实测值误判成不合格（或全合格），这是质量事故隐患。
        // 兜底文案带就地补录指引，质检员在录入页尺寸区补录（POST /api/dimension-spec/quick）后重试。
        var noSpec = dto.Items.FirstOrDefault(i =>
            String.Equals(i.Category, "Dimension", StringComparison.OrdinalIgnoreCase)
            && i.StdValue == null && i.UpperLimit == null && i.LowerLimit == null);
        if (noSpec != null)
            return $"检验项「{noSpec.ItemName}」缺少尺寸规格（标准值/上下限为空）：请在检验录入页「尺寸」区就地补录后重试（补录一次永久复用）";

        // 量具台账校验（Doc/19 决议②硬拦截）：只校验 DTO 带了台账量具编号的项——
        // 手输检具（GaugeCode 为空）与改造前行为等价，不强推台账。提交与存草稿共用本方法：
        // 草稿同样拦，避免「草稿存了、提交时才发现检具过期」的返工。
        foreach (var group in dto.Items
            .Where(i => !String.IsNullOrWhiteSpace(i.GaugeCode))
            .GroupBy(i => i.GaugeCode.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            gauges.TryGetValue(group.Key, out var gauge);
            var first = group.First();
            if (gauge == null)
                return $"检验项「{first.ItemName}」的检具编号「{group.Key}」不在量具台账：请从台账下拉选择，或清空量具编号改用手输检具";
            if (!gauge.Enable || !String.Equals(gauge.Status, "InUse", StringComparison.OrdinalIgnoreCase))
                return $"检验项「{first.ItemName}」所用检具「{gauge.Name} {gauge.GaugeCode}」当前状态为 {gauge.Status}（非在用），不能用于检验";
            if (gauge.NextCalibrationDate.Year >= 2000 && gauge.NextCalibrationDate.Date < DateTime.Today)
                return $"检验项「{first.ItemName}」所用检具「{gauge.Name} {gauge.GaugeCode}」校准已过期（{gauge.NextCalibrationDate:yyyy-MM-dd} 到期）：请更换检具或完成校准登记后重试";
        }

        return null;
    }

    /// <summary>
    /// 收集量具相关的非阻断提示（Doc/19 决议②）：台账量具已选但未登记校准到期日 → 放行但提示，
    /// 推动补录台账，不卡现场检验。每个量具编号只提示一次。
    /// </summary>
    /// <param name="dto">提交内容。</param>
    /// <param name="gauges">本次涉及的量具字典（编号 → 台账行），由 <see cref="LoadGauges"/> 一次预载。</param>
    /// <returns>提示清单；无提示返回空集合。</returns>
    private static List<String> CollectGaugeWarnings(InspectionOrderSubmitDto dto, IDictionary<String, Gauge> gauges)
        => dto.Items
            .Where(i => !String.IsNullOrWhiteSpace(i.GaugeCode))
            .GroupBy(i => i.GaugeCode.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Gauge = gauges.TryGetValue(g.Key, out var gauge) ? gauge : null, g.First().ItemName })
            .Where(x => x.Gauge != null && x.Gauge.Enable
                && String.Equals(x.Gauge.Status, "InUse", StringComparison.OrdinalIgnoreCase)
                && x.Gauge.NextCalibrationDate.Year < 2000)
            .Select(x => $"检验项「{x.ItemName}」所用检具「{x.Gauge.Name} {x.Gauge.GaugeCode}」未登记校准到期日，请尽快在量具台账补录")
            .ToList();

    /// <summary>
    /// 一次预载本次提交涉及的全部台账量具：硬拦截与软提示共用同一份字典，
    /// 原实现两处各查一遍台账（缓存未命中时按量具数线性放大 DB 查询）。
    /// </summary>
    /// <param name="dto">提交内容；为 null 或无台账量具时返回空字典。</param>
    /// <returns>编号（忽略大小写）→ 台账行；未登记的编号不在字典中。</returns>
    private static IDictionary<String, Gauge> LoadGauges(InspectionOrderSubmitDto dto)
    {
        var result = new Dictionary<String, Gauge>(StringComparer.OrdinalIgnoreCase);
        var codes = dto?.Items?
            .Where(i => !String.IsNullOrWhiteSpace(i?.GaugeCode))
            .Select(i => i.GaugeCode.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (codes == null || codes.Count == 0) return result;

        foreach (var gauge in Gauge.Finder.FindByGaugeCodes(codes))
            result[gauge.GaugeCode] = gauge;
        return result;
    }
    #endregion

    #region 内部：实体构造与落库
    /// <summary>
    /// 把提交内容中的业务字段写入检验单实体（新建草稿与续录更新共用）。
    /// 单号、状态、创建时间由调用方决定，此处不覆盖。
    /// </summary>
    /// <param name="order">目标实体。</param>
    /// <param name="dto">提交内容。</param>
    private static void ApplyOrderFields(InspectionOrder order, InspectionOrderSubmitDto dto)
    {
        // 统一模式：前端把同一个件数写进三个字段（DTO 没有独立 unified 字段）。
        // 早期这里把 unified 硬编码为 0，导致 Unified 单的三类件数全部落 0，
        // 报告、查询页与复检网格都按 0 件重建。取视觉槽位作为统一值，保持 SampleMode 快照不变。
        var unified = String.Equals(dto.SampleMode, SamplingService.ModeUnified, StringComparison.OrdinalIgnoreCase)
            ? dto.SampleCountVisual
            : 0;
        var clamped = SamplingService.ResolveSampleCounts(
            dto.SampleMode, unified, dto.SampleCountVisual, dto.SampleCountDimension, dto.SampleCountFunction, MaxSampleCount);

        order.RCNumber = dto.RCNumber?.Trim();
        order.RCLineNo = dto.RCLineNo;
        order.ItemCode = dto.ItemCode;
        order.SupplierCode = dto.SupplierCode;
        // 生产批号可为空（ERP 未下发 + 检验员没填），有值才覆盖：
        // 续录时前端未带该字段的话不能把原值抹掉（与 PlanId 的处理同理）。
        if (!String.IsNullOrWhiteSpace(dto.ProductionBatchNo)) order.ProductionBatchNo = dto.ProductionBatchNo.Trim();
        order.SampleMode = dto.SampleMode;
        order.SampleCountVisual = clamped.Visual;
        order.SampleCountDimension = clamped.Dimension;
        order.SampleCountFunction = clamped.Function;

        // 分类模板快照：手工录入没有收货单行做载体，三份模板的版本在此补齐，否则报告与追溯拿不到版本号。
        // 查不到可用方案时保留 order 原值不清零——「未配置方案、手工添加检验项」是合法分支，
        // 收货单预建单（已带 PlanId）继续检验时也不能被抹掉。
        try
        {
            var plans = new PlanResolveService().FindEffectivePlans(dto.ItemCode);
            var primary = plans.Primary;
            order.PlanId = primary.Id;
            order.PlanVersion = primary.Version;
            order.VisualPlanId = plans.Visual?.Id ?? 0;
            order.FunctionPlanId = plans.Function?.Id ?? 0;
            order.DimensionPlanId = plans.Dimension?.Id ?? 0;
        }
        catch (IqcBusinessException)
        {
            // 未配置或不可用：保留原值，由前端继续走「手工添加检验项」路径
        }
    }

    /// <summary>
    /// 级联删除检验单的子表记录（检验项 + 逐件记录 + 不合格描述），供草稿更新与草稿删除共用。
    /// 不合格描述有唯一索引 (OrderId,ItemId,PieceNo)，续录必须先清旧再重建。
    /// </summary>
    /// <param name="orderId">检验单 Id。</param>
    private static void RemoveChildren(Int32 orderId)
    {
        foreach (var d in DefectRecord.Finder.FindAllByOrderId(orderId)) d.Delete();

        var items = InspectOrderItem.Finder.FindAllByOrderId(orderId);
        foreach (var oi in items)
        {
            var recs = InspectRecord.FindAllByItemId(oi.Id);
            foreach (var r in recs) r.Delete();
            oi.Delete();
        }
    }

    /// <summary>
    /// 构造检验单实体（不含判定相关状态）：生成单号、钳制件数、写入快照字段。
    /// </summary>
    /// <param name="dto">提交内容。</param>
    /// <returns>未落库的检验单实体。</returns>
    private static InspectionOrder CreateOrder(InspectionOrderSubmitDto dto)
    {
        var order = new InspectionOrder
        {
            OrderNo = SamplingService.GenerateOrderNo(),
            Status = "InProgress",
            Disposition = "Pending",
            IsLocked = false
        };
        ApplyOrderFields(order, dto);
        return order;
    }

    /// <summary>
    /// 落库检验项与逐件记录（提交与存草稿共用）；返回每项及其逐件记录，供三级判定。
    /// 设计决策 D-01：录入状态由 MeasureValue 是否有值决定（见 Doc/05）。
    /// </summary>
    /// <param name="order">已落库的检验单。</param>
    /// <param name="dto">提交内容。</param>
    /// <returns>检验项与其逐件记录。</returns>
    private static List<(InspectOrderItem oi, List<InspectRecord> records)> SaveItemsAndRecords(
        InspectionOrder order, InspectionOrderSubmitDto dto)
    {
        var saved = new List<(InspectOrderItem, List<InspectRecord>)>();
        foreach (var itemDto in dto.Items)
        {
            var oi = new InspectOrderItem
            {
                OrderId = order.Id,
                InspectItemCode = itemDto.InspectItemCode,
                ItemName = itemDto.ItemName,
                Category = itemDto.Category,
                Source = itemDto.Source,
                Equipment = itemDto.Equipment,
                // 量具编号随单据快照落库（Doc/19）：报告详情可追溯到具体台账量具与校准状态
                GaugeCode = itemDto.GaugeCode?.Trim(),
                StdValue = itemDto.StdValue ?? 0m,
                UpperLimit = itemDto.UpperLimit ?? 0m,
                LowerLimit = itemDto.LowerLimit ?? 0m,
                Unit = itemDto.Unit,
                DecimalPlaces = itemDto.DecimalPlaces,
                IncludeUpper = itemDto.IncludeUpper,
                IncludeLower = itemDto.IncludeLower,
                Ac = itemDto.Ac,
                IsKeyItem = itemDto.IsKeyItem,
                ForbidConcession = itemDto.ForbidConcession,
                DefaultSampleCount = itemDto.DefaultSampleCount,
                ReferenceValue = itemDto.ReferenceValue,
                // 关键项依据随单据快照落库（方案改版不影响已完成判定的依据追溯）
                Basis = itemDto.Basis?.Trim(),
                SampleCount = itemDto.SampleCount,
                ItemResult = InspectionJudger.Pending,
                OrderNo = 0
            };
            oi.Insert();

            var records = new List<InspectRecord>();
            foreach (var p in itemDto.Pieces)
            {
                // 契约词表双语兼容（英文 Category/ValueType 与内部中文均可），归一化为内部中文常量
                var vt = NormalizeValueType(p.ValueType);
                var rec = new InspectRecord
                {
                    OrderId = order.Id,
                    ItemId = oi.Id,
                    PieceNo = p.PieceNo,
                    ValueType = vt,
                    MeasureValue = p.MeasureValue ?? 0m,
                    IsNa = p.IsNa
                };

                // 设计决策 D-01：逐件 N/A → NA；目视/性能型直接采用录入切换判定；数值型有值 → Pass（已录入标记），无值 → None（未录）。
                if (p.IsNa)
                    rec.PassFail = InspectionJudger.NA;
                else if (vt == InspectionJudger.ValueTypeVisual || vt == InspectionJudger.ValueTypeFunction)
                    rec.PassFail = p.PassFail;
                else
                    rec.PassFail = p.MeasureValue.HasValue ? InspectionJudger.Pass : InspectionJudger.None;

                // 测值来源留痕（2026-12-11）：默认填标准值与人工录入在库里必须分得开，
                // 否则事后无法解释「这批到底量了没有」。未录 / N-A 不标来源（留空=未标记）。
                if (!p.IsNa && p.MeasureValue.HasValue)
                    rec.ValueSource = p.ValueSource.EqualIgnoreCase(MeasureValueSource.Default)
                        ? MeasureValueSource.Default
                        : MeasureValueSource.Manual;

                rec.Insert();
                records.Add(rec);

                // 缺陷类型编码 + 不合格描述同落一条 DefectRecord（唯一索引 OrderId+ItemId+PieceNo）。
                // 两者都可不填：现场有时只能写字、有时只在下拉里选一个类型；任一有值即落库。
                // 草稿续录由 RemoveChildren 先清旧描述再重建，不会撞唯一键。
                var defectCode = p.DefectCode?.Trim();
                var description = p.Description?.Trim();
                if (!String.IsNullOrEmpty(defectCode) || !String.IsNullOrEmpty(description))
                    new DefectRecord
                    {
                        OrderId = order.Id,
                        ItemId = oi.Id,
                        PieceNo = p.PieceNo,
                        DefectCode = defectCode,
                        Description = description
                    }.Insert();
            }
            saved.Add((oi, records));
        }
        return saved;
    }

    /// <summary>
    /// 归一化逐件值类型：契约允许英文（Visual/Numeric/Function）或内部中文（目视/数值/性能），
    /// 统一映射为 <see cref="InspectionJudger"/> 内部中文常量，避免前端词表与存储词表强耦合。
    /// </summary>
    /// <param name="valueType">原始值类型。</param>
    /// <returns>内部中文常量。</returns>
    private static String NormalizeValueType(String valueType)
    {
        return valueType switch
        {
            InspectionJudger.CategoryVisual or InspectionJudger.ValueTypeVisual or "Visual" or "目视" => InspectionJudger.ValueTypeVisual,
            InspectionJudger.CategoryFunction or InspectionJudger.ValueTypeFunction or "Function" or "性能" => InspectionJudger.ValueTypeFunction,
            InspectionJudger.CategoryDimension or InspectionJudger.ValueTypeNumeric or "Numeric" or "Dimension" or "数值" => InspectionJudger.ValueTypeNumeric,
            _ => InspectionJudger.ValueTypeNumeric
        };
    }
    #endregion
}
