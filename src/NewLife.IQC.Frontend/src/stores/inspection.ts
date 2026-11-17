import { defineStore } from 'pinia';
import { ref, computed } from 'vue';
import { ElMessage } from 'element-plus';
import type {
  Category,
  ItemSource,
  DraftItem,
  DraftResultDto,
  InspectPlanDto,
  InspectionOrderListItemDto,
  InspectionOrderQueryDto,
  InspectionOrderSubmitDto,
  MaterialSummaryDto,
  OrderItemSubmitDto,
  OrderSubmitResultDto,
  PagedResult,
  PieceCell,
  SampleMode,
  DispositionResultDto,
} from '../types/api';
import { getInspectPlan } from '../api/inspectPlan';
import { getInspectionOrders, getInspectionOrder, saveDraft, deleteDraft, submitInspectionOrder } from '../api/inspectionOrder';
import { getMaterials } from '../api/materials';
import { reviewDisposition } from '../api/disposition';

let uidSeq = 0;
const nextUid = () => `it_${++uidSeq}`;

const DEFAULT_COUNTS: Record<Category, number> = { Visual: 5, Dimension: 3, Function: 1 };
const MAX_COUNT = 10;

/** 数值型按公差实时判定（含边界开关）；未录值默认合格。 */
function numericFail(item: DraftItem, cell: PieceCell): boolean {
  const v = cell.measureValue;
  if (v == null || cell.isNa) return false;
  const upper = item.upperLimit;
  const lower = item.lowerLimit;
  if (upper != null) {
    if (item.includeUpper ? v > upper : v >= upper) return true;
  }
  if (lower != null) {
    if (item.includeLower ? v < lower : v <= lower) return true;
  }
  return false;
}

/** 视觉/性能型：逐件判定（NA 不计入不合格）。 */
function visualFail(cell: PieceCell): boolean {
  return !cell.isNa && cell.passFail === 'Fail';
}

export const useInspectionStore = defineStore('inspection', () => {
  // ---- 阶段一：建立检验单 ----
  const stage = ref<1 | 2 | 3>(1);
  const material = ref('');
  const supplierCode = ref('');
  const poLine = ref('');
  const rcNumber = ref('');
  const rcLineNo = ref(1);
  const creator = ref('');

  const sampleMode = ref<SampleMode>('Category');
  const counts = ref<Record<Category, number>>({ ...DEFAULT_COUNTS });

  // ---- 阶段二/三：检验项与逐件网格 ----
  const plan = ref<InspectPlanDto | null>(null);
  const items = ref<DraftItem[]>([]);
  // uid -> 逐件单元格数组（长度 = 该类别抽检件数）
  const values = ref<Record<string, PieceCell[]>>({});

  const loading = ref(false);
  const planLoaded = ref(false);

  // ---- 物料主数据（GET /api/materials，替换骨架期 Mock） ----
  const materials = ref<MaterialSummaryDto[]>([]);
  const materialsLoading = ref(false);
  const materialsLoaded = ref(false);

  // ---- 提交结果 ----
  const submitting = ref(false);
  const result = ref<OrderSubmitResultDto | null>(null);
  const submitted = ref(false);

  // ---- 处置/审核（P1-3，独立审核端点 FR-06/FR-07） ----
  const disposition = ref<'accept' | 'reject' | 'deviation'>('accept');
  const approver = ref('');
  const remark = ref('');
  const reviewing = ref(false);
  const reviewResult = ref<DispositionResultDto | null>(null);
  const reviewed = computed(() => reviewResult.value != null);

  // ---- 草稿（P2-2：中途存草稿，不判定） ----
  const drafting = ref(false);
  const draftResult = ref<DraftResultDto | null>(null);
  const drafted = ref(false);
  // 续录中的草稿 ID（提交时先删除旧草稿再落新单，避免重复单）
  const continuingDraftId = ref<number | null>(null);

  // ---- 检验单查询/列表（P2-1：GET /api/inspection-order） ----
  const ordersQuery = ref<InspectionOrderQueryDto>({ pageIndex: 1, pageSize: 20 });
  const ordersLoading = ref(false);
  const orders = ref<InspectionOrderListItemDto[]>([]);
  const ordersTotal = ref(0);
  const ordersTotalPages = ref(0);
  const ordersPageIndex = ref(1);
  const ordersPageSize = ref(20);

  /** 某类别当前抽检件数（统一模式取外观件数）。 */
  function pieceCount(category: Category): number {
    return sampleMode.value === 'Unified' ? counts.value.Visual : counts.value[category];
  }

  const selectedItems = computed(() => items.value.filter((i) => i.selected));

  /** 实时：单项是否不合格（本地预览，权威判定以服务端为准）。 */
  function itemIsFail(item: DraftItem): boolean {
    const cells = values.value[item.uid] ?? [];
    if (item.category === 'Dimension') return cells.some((c) => numericFail(item, c));
    return cells.some((c) => visualFail(c));
  }

  /** 实时：整批是否不合格（本地预览）。 */
  const batchFail = computed(() =>
    selectedItems.value.some((i) => itemIsFail(i)),
  );

  /** 实时：逐件级不合格清单（关联维度 = 检验项 + 第几件）。 */
  const ngEntries = computed(() => {
    const list: { uid: string; itemName: string; pieceNo: number; category: Category }[] = [];
    for (const item of selectedItems.value) {
      const cells = values.value[item.uid] ?? [];
      cells.forEach((c) => {
        const fail =
          item.category === 'Dimension' ? numericFail(item, c) : visualFail(c);
        if (fail) {
          list.push({
            uid: item.uid,
            itemName: item.itemName,
            pieceNo: c.pieceNo,
            category: item.category,
          });
        }
      });
    }
    return list;
  });

  // ---------- 动作 ----------

  /** 载入物料主数据列表（阶段一初始化时调用，替换 Mock）。 */
  async function loadMaterials() {
    if (materialsLoaded.value) return;
    materialsLoading.value = true;
    try {
      materials.value = await getMaterials();
      materialsLoaded.value = true;
    } catch {
      materials.value = [];
    } finally {
      materialsLoading.value = false;
    }
  }

  function clampCount(n: number): number {
    if (Number.isNaN(n)) return 1;
    return Math.max(1, Math.min(MAX_COUNT, Math.floor(n)));
  }

  function setMode(mode: SampleMode) {
    sampleMode.value = mode;
  }

  function setCount(category: Category, n: number) {
    const v = clampCount(n);
    if (sampleMode.value === 'Unified') {
      // 统一模式：单类改值同步到三类
      counts.value.Visual = v;
      counts.value.Dimension = v;
      counts.value.Function = v;
    } else {
      counts.value[category] = v;
    }
    // 件数变化：重算网格尺寸
    if (stage.value >= 2) ensureGrid();
  }

  /** 载入物料默认方案 → 预载默认勾选项（阶段一选物料时调用）。 */
  async function loadPlan(code: string) {
    if (!code) return;
    material.value = code;
    // 自动带出默认供应商编码（来自主数据；为空则留空由用户手填）
    const m = materials.value.find((x) => x.materialCode === code);
    if (m?.defaultSupplierCode) supplierCode.value = m.defaultSupplierCode;
    loading.value = true;
    try {
      const dto = await getInspectPlan(code);
      // null 表示该物料未配置「已发布」检验方案（后端 404），属正常分支：允许用户手动添加检验项。
      if (!dto) {
        plan.value = null;
        planLoaded.value = true;
        items.value = [];
        ElMessage.warning(`物料 ${code} 未配置已发布检验方案，可手动添加检验项`);
        return;
      }
      plan.value = dto;
      planLoaded.value = true;
      items.value = dto.items.map((p) => ({
        uid: nextUid(),
        itemCode: p.itemCode,
        itemName: p.itemName,
        category: p.category,
        source: 'FromPlan',
        equipment: p.equipment,
        stdValue: p.stdValue,
        upperLimit: p.upperLimit,
        lowerLimit: p.lowerLimit,
        unit: p.unit,
        decimalPlaces: p.decimalPlaces,
        includeUpper: p.includeUpper,
        includeLower: p.includeLower,
        ac: p.ac,
        isKeyItem: p.isKeyItem,
        forbidConcession: p.forbidConcession,
        defaultSampleCount: p.defaultSampleCount,
        referenceValue: p.referenceValue,
        selected: true, // 默认勾选（与原型一致）
      }));
      // 无方案时提示，但允许手动自定义
      if (dto.items.length === 0) {
        ElMessage.warning(`物料 ${code} 未找到已发布默认方案，可手动添加检验项`);
      }
    } catch (e: any) {
      plan.value = null;
      planLoaded.value = false;
      items.value = [];
      // 「未配置方案」的 404 已在 getInspectPlan 内部转成 null 并给了黄色提示；
      // 走到这里的是 401/403/500 等真异常，提示由 http.ts 统一拦截器负责，此处仅本地降级。
    } finally {
      loading.value = false;
    }
  }

  function toggleItem(uid: string) {
    const it = items.value.find((i) => i.uid === uid);
    if (it) it.selected = !it.selected;
  }

  function addCustomItem(category: Category, name: string, equipment: string | null) {
    items.value.push({
      uid: nextUid(),
      itemCode: null,
      itemName: name,
      category,
      source: 'Custom',
      equipment,
      stdValue: null,
      upperLimit: null,
      lowerLimit: null,
      unit: null,
      decimalPlaces: 0,
      includeUpper: true,
      includeLower: true,
      ac: 0,
      isKeyItem: false,
      forbidConcession: false,
      defaultSampleCount: pieceCount(category),
      referenceValue: null,
      selected: true,
    });
  }

  /** 尺寸测量项：名称 + 标准值 + 上/下偏差 + 单位 + 检具。 */
  function addDimensionItem(p: {
    name: string;
    stdValue: number;
    upperDev: number;
    lowerDev: number;
    unit: string;
    equipment: string | null;
  }) {
    items.value.push({
      uid: nextUid(),
      itemCode: null,
      itemName: p.name,
      category: 'Dimension',
      source: 'Custom',
      equipment: p.equipment,
      stdValue: p.stdValue,
      upperLimit: p.stdValue + p.upperDev,
      lowerLimit: p.stdValue - p.lowerDev,
      unit: p.unit,
      decimalPlaces: 2,
      includeUpper: true,
      includeLower: true,
      ac: 0,
      isKeyItem: false,
      forbidConcession: false,
      defaultSampleCount: pieceCount('Dimension'),
      referenceValue: null,
      selected: true,
    });
  }

  function removeItem(uid: string) {
    items.value = items.value.filter((i) => i.uid !== uid);
    delete values.value[uid];
  }

  /** 按当前选择重建逐件网格（件数变化或进入录入时调用）。 */
  function ensureGrid() {
    for (const item of items.value) {
      if (!item.selected) {
        delete values.value[item.uid];
        continue;
      }
      const n = pieceCount(item.category);
      const old = values.value[item.uid] ?? [];
      const next: PieceCell[] = [];
      for (let i = 0; i < n; i++) {
        next.push(
          old[i] ?? {
            pieceNo: i + 1,
            passFail: 'Pass',
            measureValue: null,
            referenceValue: '',
            isNa: false,
          },
        );
      }
      values.value[item.uid] = next;
    }
  }

  /** 阶段一 → 阶段二。 */
  function generateOrder() {
    if (!material.value) {
      ElMessage.warning('请先选择物料');
      return;
    }
    if (!planLoaded.value) {
      // 兜底：未加载到方案也允许进入（手动配置）
      planLoaded.value = true;
    }
    stage.value = 2;
  }

  /** 阶段二 → 阶段三：构建逐件网格。 */
  function beginEntry() {
    ensureGrid();
    stage.value = 3;
  }

  // ---- 逐件网格编辑 ----
  function togglePiece(uid: string, pieceNo: number) {
    const cells = values.value[uid];
    if (!cells) return;
    const cell = cells.find((c) => c.pieceNo === pieceNo);
    if (!cell) return;
    if (cell.isNa) return;
    cell.passFail = cell.passFail === 'Pass' ? 'Fail' : 'Pass';
  }

  function setPieceValue(uid: string, pieceNo: number, raw: string) {
    const cells = values.value[uid];
    if (!cells) return;
    const cell = cells.find((c) => c.pieceNo === pieceNo);
    if (!cell) return;
    cell.measureValue = raw === '' || raw == null ? null : Number(raw);
  }

  function setPieceNa(uid: string, pieceNo: number, na: boolean) {
    const cells = values.value[uid];
    if (!cells) return;
    const cell = cells.find((c) => c.pieceNo === pieceNo);
    if (!cell) return;
    cell.isNa = na;
    if (na) cell.passFail = 'NA';
    else cell.passFail = 'Pass';
  }

  function setPieceReference(uid: string, pieceNo: number, ref: string) {
    const cells = values.value[uid];
    if (!cells) return;
    const cell = cells.find((c) => c.pieceNo === pieceNo);
    if (cell) cell.referenceValue = ref;
  }

  /** 组装 POST /api/inspection-order 请求体（D-01 翻转在前端不做判定，仅传值）。 */
  function buildSubmitDto(): InspectionOrderSubmitDto {
    const orderItems: OrderItemSubmitDto[] = selectedItems.value.map((item) => {
      const cells = values.value[item.uid] ?? [];
      const isNumeric = item.category === 'Dimension';
      // 契约英文化（Doc/09 P0-2）：ValueType 用英文 Visual/Numeric/Function，
      // 后端 InspectionOrderController.NormalizeValueType 双语兼容（中/英皆接受）并归一化为内部常量。
      const valueType = isNumeric ? 'Numeric' : item.category; // Visual | Function
      const pieces = cells.map((c) => ({
        pieceNo: c.pieceNo,
        valueType,
        measureValue: isNumeric ? c.measureValue : null,
        // 数值型：有值=Pass(已录入标记)，无值=None(未录)；视觉/性能型：传切换判定
        passFail: isNumeric ? (c.measureValue != null ? 'Pass' : 'None') : c.passFail,
        isNa: c.isNa,
      }));
      return {
        itemCode: item.itemCode,
        itemName: item.itemName,
        category: item.category,
        source: item.source,
        equipment: item.equipment,
        stdValue: item.stdValue,
        upperLimit: item.upperLimit,
        lowerLimit: item.lowerLimit,
        unit: item.unit,
        decimalPlaces: item.decimalPlaces,
        includeUpper: item.includeUpper,
        includeLower: item.includeLower,
        ac: item.ac,
        isKeyItem: item.isKeyItem,
        forbidConcession: item.forbidConcession,
        defaultSampleCount: item.defaultSampleCount,
        referenceValue: item.referenceValue,
        sampleCount: cells.length,
        pieces,
      };
    });

    return {
      materialCode: material.value,
      supplierCode: supplierCode.value || null,
      rcNumber: rcNumber.value || null,
      rcLineNo: rcLineNo.value,
      sampleMode: sampleMode.value,
      sampleCountVisual: counts.value.Visual,
      sampleCountDimension: counts.value.Dimension,
      sampleCountFunction: counts.value.Function,
      creator: creator.value || null,
      items: orderItems,
    };
  }

  async function submit() {
    if (submitted.value) return;
    if (selectedItems.value.length === 0) {
      ElMessage.warning('至少包含一个检验项');
      return;
    }
    submitting.value = true;
    try {
      // 续录草稿：先删除旧草稿再提交（避免重复单）
      if (continuingDraftId.value != null) {
        try { await deleteDraft(continuingDraftId.value); } catch { /* 已删/不可删忽略 */ }
        continuingDraftId.value = null;
      }
      const dto = buildSubmitDto();
      const res = await submitInspectionOrder(dto);
      result.value = res;
      submitted.value = true;
      // 系统判定结论回灌默认处置：Accept→确认接收，Reject→默认拒收（用户可改让步接收）
      disposition.value = res.disposition === 'Reject' ? 'reject' : 'accept';
      remark.value = '';
      reviewResult.value = null;
      ElMessage.success(`提交成功：${res.orderNo}（整批结论 ${res.disposition}，待审核）`);
    } catch (e: any) {
      // 409 重复 RC 行：拦截器未弹，单独提示
      const status = e?.response?.status;
      if (status === 409) {
        const msg = (e.response?.data as any)?.message ?? '重复提交';
        ElMessage.warning(msg);
      }
      // 其他错误已由拦截器提示
    } finally {
      submitting.value = false;
    }
  }

  async function review() {
    if (!result.value || reviewed.value) return;
    // 兜底：后端 JSON 键是 orderID（非 orderId），拿不到时给出明确提示，
    // 避免拼出 /inspection-order/undefined/disposition 这类难排查的 400。
    const orderId = result.value.orderID;
    if (!orderId) {
      ElMessage.error('提交结果缺少检验单 ID，请刷新后重新提交');
      return;
    }
    if (disposition.value === 'deviation' && !approver.value.trim()) {
      ElMessage.warning('让步接收必须填写批准人');
      return;
    }
    reviewing.value = true;
    try {
      const kind = disposition.value === 'accept' ? 'Accept' : disposition.value === 'reject' ? 'Reject' : 'Concession';
      const res = await reviewDisposition(orderId, {
        disposition: kind,
        approver: approver.value || null,
        remark: remark.value || null,
      });
      reviewResult.value = res;
      ElMessage.success(`处置已锁定：${res.disposition}`);
    } catch (e: any) {
      const status = e?.response?.status;
      if (status === 409) {
        const msg = (e.response?.data as any)?.message ?? '处置被拒绝（已锁定或须复检）';
        ElMessage.warning(msg);
      }
    } finally {
      reviewing.value = false;
    }
  }

  /** 中途存草稿：复用提交装配逻辑，但走 draft 端点（服务端不判定）。 */
  async function saveDraftOrder() {
    if (drafted.value) return;
    if (selectedItems.value.length === 0) {
      ElMessage.warning('至少包含一个检验项');
      return;
    }
    drafting.value = true;
    try {
      const dto = buildSubmitDto();
      const previousDraftId = continuingDraftId.value;
      const res = await saveDraft(dto);
      // 续录中再存草稿：draft 端点每次新建单，必须删掉旧的那张，否则反复保存会堆出多份草稿
      if (previousDraftId != null && previousDraftId !== res.orderID) {
        try { await deleteDraft(previousDraftId); } catch { /* 已被删或不可删，忽略 */ }
      }
      continuingDraftId.value = res.orderID;
      draftResult.value = res;
      drafted.value = true;
      ElMessage.success(`草稿已保存：${res.orderNo}（状态 ${res.status}，可在「检验历史」中继续录入）`);
    } catch {
      // 拦截器已提示
    } finally {
      drafting.value = false;
    }
  }

  /** 载入草稿详情回填：将后端返回的提交 DTO 还原进 store 状态（续录入口）。 */
  async function loadDraftById(id: number) {
    const dto = await getInspectionOrder(id);
    loadDraft(dto);
    continuingDraftId.value = id;
  }

  /** 将提交 DTO 反向映射回录入状态（阶段三网格），供续录/回填。 */
  function loadDraft(dto: InspectionOrderSubmitDto) {
    material.value = dto.materialCode ?? '';
    supplierCode.value = dto.supplierCode ?? '';
    rcNumber.value = dto.rcNumber ?? '';
    rcLineNo.value = dto.rcLineNo;
    creator.value = dto.creator ?? '';
    sampleMode.value = (dto.sampleMode as SampleMode) || 'Category';
    counts.value = {
      Visual: dto.sampleCountVisual || DEFAULT_COUNTS.Visual,
      Dimension: dto.sampleCountDimension || DEFAULT_COUNTS.Dimension,
      Function: dto.sampleCountFunction || DEFAULT_COUNTS.Function,
    };
    plan.value = null;
    planLoaded.value = true;
    items.value = dto.items.map((it) => ({
      uid: nextUid(),
      itemCode: it.itemCode,
      itemName: it.itemName,
      category: it.category as Category,
      source: (it.source as ItemSource) || 'FromPlan',
      equipment: it.equipment,
      stdValue: it.stdValue,
      upperLimit: it.upperLimit,
      lowerLimit: it.lowerLimit,
      unit: it.unit,
      decimalPlaces: it.decimalPlaces,
      includeUpper: it.includeUpper,
      includeLower: it.includeLower,
      ac: it.ac,
      isKeyItem: it.isKeyItem,
      forbidConcession: it.forbidConcession,
      defaultSampleCount: it.defaultSampleCount,
      referenceValue: it.referenceValue,
      selected: true,
    }));
    values.value = {};
    dto.items.forEach((it, idx) => {
      const uid = items.value[idx].uid;
      const cells: PieceCell[] = it.pieces.map((p) => ({
        pieceNo: p.pieceNo,
        passFail: p.isNa ? 'NA' : (p.passFail === 'Fail' ? 'Fail' : 'Pass'),
        measureValue: it.category === 'Dimension' ? p.measureValue : null,
        referenceValue: '',
        isNa: p.isNa,
      }));
      values.value[uid] = cells;
    });
    ensureGrid(); // 与抽检件数对齐，补全网格
    stage.value = 3;
    submitted.value = false;
    drafted.value = false;
    draftResult.value = null;
    result.value = null;
    reviewResult.value = null;
  }

  /** 查询检验单列表（P2-1），合并本次查询条件并回写分页状态。 */
  async function loadOrders(q: Partial<InspectionOrderQueryDto> = {}) {
    ordersLoading.value = true;
    try {
      const merged: InspectionOrderQueryDto = { ...ordersQuery.value, ...q };
      const paged: PagedResult<InspectionOrderListItemDto> = await getInspectionOrders(merged);
      orders.value = paged.items;
      ordersTotal.value = paged.total;
      ordersTotalPages.value = paged.totalPages;
      ordersPageIndex.value = paged.pageIndex;
      ordersPageSize.value = paged.pageSize;
      ordersQuery.value = merged;
    } catch {
      orders.value = [];
    } finally {
      ordersLoading.value = false;
    }
  }

  function reset() {
    stage.value = 1;
    items.value = [];
    values.value = {};
    plan.value = null;
    planLoaded.value = false;
    result.value = null;
    submitted.value = false;
    draftResult.value = null;
    drafted.value = false;
    continuingDraftId.value = null;
    sampleMode.value = 'Category';
    counts.value = { ...DEFAULT_COUNTS };
  }

  return {
    stage,
    material,
    supplierCode,
    poLine,
    rcNumber,
    rcLineNo,
    creator,
    sampleMode,
    counts,
    plan,
    items,
    values,
    loading,
    planLoaded,
    materials,
    materialsLoading,
    materialsLoaded,
    submitting,
    result,
    submitted,
    disposition,
    approver,
    reviewing,
    reviewResult,
    reviewed,
    remark,
    drafting,
    draftResult,
    drafted,
    ordersQuery,
    ordersLoading,
    orders,
    ordersTotal,
    ordersTotalPages,
    ordersPageIndex,
    ordersPageSize,
    pieceCount,
    selectedItems,
    batchFail,
    ngEntries,
    itemIsFail,
    setMode,
    setCount,
    loadMaterials,
    loadPlan,
    toggleItem,
    addCustomItem,
    addDimensionItem,
    removeItem,
    ensureGrid,
    generateOrder,
    beginEntry,
    togglePiece,
    setPieceValue,
    setPieceNa,
    setPieceReference,
    buildSubmitDto,
    submit,
    review,
    saveDraftOrder,
    loadDraftById,
    continuingDraftId,
    loadOrders,
    reset,
  };
});
