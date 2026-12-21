import { defineStore } from 'pinia';
import { ref, computed } from 'vue';
import { ElMessage } from 'element-plus';
import type {
  Category,
  EntryOptionsDto,
  ItemSource,
  DraftItem,
  DraftResultDto,
  GaugeOptionDto,
  InspectPlanDto,
  InspectionOrderListItemDto,
  InspectionOrderQueryDto,
  InspectionOrderSubmitDto,
  ItemMasterSummaryDto,
  MissingSpecDto,
  OrderItemSubmitDto,
  OrderSubmitResultDto,
  PagedResult,
  PieceCell,
  ReceiptLookupDto,
  ReceiptLookupLineDto,
  SampleMode,
  DispositionResultDto,
  DefectItemDto,
} from '../types/api';
import { getInspectPlan } from '../api/inspectPlan';
import { getMissingSpecs } from '../api/dimensionSpec';
import { getGaugeOptions } from '../api/gauge';
import {
  getEntryOptions,
  getInspectionOrders,
  getInspectionOrder,
  saveDraft,
  submitInspectionOrder,
} from '../api/inspectionOrder';
import { getItemMasters } from '../api/itemMasters';
import { getDefects } from '../api/defect';
import { reviewDisposition } from '../api/disposition';

let uidSeq = 0;
const nextUid = () => `it_${++uidSeq}`;

/** 默认抽检件数：性能默认 0（该类不检，需要时手动调件数并勾选项），后端 Clamp 亦支持 [0, maxLimit]。 */
const DEFAULT_COUNTS: Record<Category, number> = { Visual: 5, Dimension: 3, Function: 0 };
const MAX_COUNT = 10;

/**
 * 包装与标识检查模板（P1 C-1）：来料检验最常被漏掉、出了事又最贵的一组项。
 * 现场往往「只量了尺寸忘了看箱子」，等仓库拆箱才发现外箱压瘪、标签贴错、混料。
 * 固定 5 项、目视可判，一键带入后仍可逐项取消或改名。
 */
const PACKAGING_TEMPLATE: { name: string; referenceValue: string }[] = [
  { name: '外箱完好（无压瘪/破损/水渍）', referenceValue: '箱体完整、无压瘪与受潮痕迹' },
  { name: '封箱完好（胶带/打包带无破损）', referenceValue: '封口完整、无二次开箱痕迹' },
  { name: '标签与实物一致（料号/批次/数量）', referenceValue: '标签信息与实物、送货单三者一致' },
  { name: '无混料（箱内单一料号）', referenceValue: '箱内无其他料号混入' },
  { name: '防潮防静电包装有效', referenceValue: '干燥剂/防静电袋完好有效' },
];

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
  const itemCode = ref('');
  const supplierCode = ref('');
  const poLine = ref('');
  const rcNumber = ref('');
  const rcLineNo = ref(1);
  // 生产批号（C-9）：收货行带入或手填，用于跨 RC 追溯同一生产批
  const productionBatchNo = ref('');

  const sampleMode = ref<SampleMode>('Category');
  const counts = ref<Record<Category, number>>({ ...DEFAULT_COUNTS });

  // ---- 阶段二/三：检验项与逐件网格 ----
  const plan = ref<InspectPlanDto | null>(null);
  const items = ref<DraftItem[]>([]);
  // 缺规格测量项清单（Doc/18 P2）：方案解析宽松模式跳过的测量项，就地补录后并入 items
  const missingSpecs = ref<MissingSpecDto[]>([]);
  // 料号当前产品分类 Id（0=未归属；补录面板「归入产品分类」预选值）
  const categoryId = ref(0);
  // uid -> 逐件单元格数组（长度 = 该类别抽检件数）
  const values = ref<Record<string, PieceCell[]>>({});
  // `${uid}#${pieceNo}` -> 不合格描述（逐件级；提交时随 pieces 落 DefectRecord）。
  const defectDescriptions = ref<Record<string, string>>({});
  // `${uid}#${pieceNo}` -> 缺陷类型编码（同上，落 DefectRecord.DefectCode；可空，只用于归类统计）。
  const defectCodes = ref<Record<string, string>>({});

  const loading = ref(false);
  const planLoaded = ref(false);

  // ---- 缺陷类型字典（GET /api/defect，不合格处理区的类型下拉） ----
  const defects = ref<DefectItemDto[]>([]);
  const defectsLoaded = ref(false);

  // ---- 物料主数据（GET /api/item-masters，替换骨架期 Mock） ----
  const itemMasters = ref<ItemMasterSummaryDto[]>([]);
  const itemMastersLoading = ref(false);
  const itemMastersLoaded = ref(false);

  // ---- 量具台账下拉（GET /api/gauge/options，Doc/19 C-6） ----
  // 检具文本在提交时反查台账量具编号（gaugeCode）做校准有效期校验；
  // 台账为空时下拉退化成手输（与改造前等价）。失败静默：辅助能力不阻断录入。
  const gaugeOptions = ref<GaugeOptionDto[]>([]);
  const gaugeOptionsLoaded = ref(false);

  // ---- 录入页运行选项（GET /api/inspection-order/entry-options） ----
  // 唯一事实源是后端「系统参数」：这里只按返回的布尔值切换行为，不硬编码策略。
  // 取值失败 / 老后端：保持 false（留空手填）——拿不到开关就当没开，绝不"默认放行"。
  const prefillMeasureValue = ref(false);
  const entryOptionsLoaded = ref(false);

  /** 拉取录入页开关（进录入页/续录前一次）；失败静默降级为「不预填」。 */
  async function loadEntryOptions() {
    if (entryOptionsLoaded.value) return;
    try {
      const options: EntryOptionsDto = await getEntryOptions();
      prefillMeasureValue.value = options?.prefillMeasureValue === true;
    } catch {
      prefillMeasureValue.value = false;
    } finally {
      entryOptionsLoaded.value = true;
    }
  }

  /** 拉取量具下拉（进录入页一次）；失败只影响下拉与台账联动，不阻断录入。 */
  async function loadGaugeOptions() {
    if (gaugeOptionsLoaded.value) return;
    try {
      gaugeOptions.value = await getGaugeOptions();
    } catch {
      gaugeOptions.value = [];
    } finally {
      gaugeOptionsLoaded.value = true;
    }
  }

  /** 检具文本 → 台账量具编号（Doc/19）：按编号或名称精确匹配；手输不在台账的返回 null（不做校准校验）。 */
  function resolveGaugeCode(equipment: string | null): string | null {
    if (!equipment) return null;
    const hit = gaugeOptions.value.find(
      (o) => o.gaugeCode === equipment || o.name === equipment,
    );
    return hit?.gaugeCode ?? null;
  }

  // ---- 提交结果 ----
  const submitting = ref(false);
  const result = ref<OrderSubmitResultDto | null>(null);
  const submitted = ref(false);

  // ---- 处置/审核（P1-3，独立审核端点 FR-06/FR-07） ----
  const disposition = ref<'accept' | 'reject' | 'deviation'>('accept');
  const approver = ref('');
  const remark = ref('');
  // 让步接收边界（C-5）：范围必填，其余按需勾选；非让步时提交后由后端清空
  const concessionScope = ref('');
  const isolationRequired = ref(false);
  const extraVerification = ref('');
  const supplierActionRequired = ref(false);

  /** 清空让步边界：换单/重开时必须清，否则上一单的范围会跟着下一单提交。 */
  function resetConcessionFields() {
    concessionScope.value = '';
    isolationRequired.value = false;
    extraVerification.value = '';
    supplierActionRequired.value = false;
  }
  const reviewing = ref(false);
  const reviewResult = ref<DispositionResultDto | null>(null);
  const reviewed = computed(() => reviewResult.value != null);

  // ---- 草稿（P2-2：中途存草稿，不判定） ----
  const drafting = ref(false);
  const draftResult = ref<DraftResultDto | null>(null);
  const drafted = ref(false);
  // 续录中的草稿 Id（提交时先删除旧草稿再落新单，避免重复单）
  const continuingDraftId = ref<number | null>(null);
  // 继续检验中的已有单 Id（Pending/InProgress）：提交时走 updateOrderId 就地提交，
  // 不能删旧单（DELETE 仅允许 Draft），也不能新建（RC 行唯一索引冲突）。
  const continuingOrderId = ref<number | null>(null);

  // ---- RC 快速带入（2026-11-23 恢复）：带入后抬头字段锁定，防止与收货行脱节 ----
  const fromReceipt = ref(false);
  const receiptLookup = ref<ReceiptLookupDto | null>(null);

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
  async function loadItemMasters() {
    if (itemMastersLoaded.value) return;
    itemMastersLoading.value = true;
    try {
      itemMasters.value = await getItemMasters();
      itemMastersLoaded.value = true;
    } catch {
      itemMasters.value = [];
    } finally {
      itemMastersLoading.value = false;
    }
  }

  /** 载入缺陷类型字典（进入阶段三时调用；失败只是下拉为空，不阻断录入）。 */
  async function loadDefects() {
    if (defectsLoaded.value) return;
    try {
      defects.value = await getDefects();
      defectsLoaded.value = true;
    } catch (e) {
      defects.value = [];
      console.warn('[entry] 缺陷类型字典获取失败，不合格处理区将只能填文字描述', e);
    }
  }

  function clampCount(n: number): number {
    // 件数 0 合法（该类不检）：后端 SamplingService.Clamp 也是 [0, maxLimit]
    if (Number.isNaN(n)) return 0;
    return Math.max(0, Math.min(MAX_COUNT, Math.floor(n)));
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
    // 件数变化：重算网格尺寸，并保持「0 件类别无选中项」联动
    if (stage.value >= 2) ensureGrid();
    syncSelectionWithCounts();
  }

  /**
   * 件数 0 = 该类不检：任何时刻保持「0 件类别的选中项自动取消勾选」。
   * 在改件数（setCount）、新增项（三个 add 入口）、载入方案（loadPlan）、进入录入（beginEntry）后调用，
   * 保证阶段二不会出现「已选 N 项却一件都不检」的矛盾状态，也不落 0 件检验项。
   */
  function syncSelectionWithCounts() {
    for (const item of items.value) {
      if (item.selected && pieceCount(item.category) === 0) {
        item.selected = false;
        delete values.value[item.uid];
      }
    }
  }

  /** 载入物料默认方案 → 预载默认勾选项（阶段一选物料时调用）。 */
  async function loadPlan(code: string) {
    if (!code) return;
    itemCode.value = code;
    // 自动带出默认供应商编码（来自主数据；为空则留空由用户手填）
    // 选择物料后带出默认供应商（用户可再修改）
    const m = itemMasters.value.find((x) => x.itemCode === code);
    if (m?.defaultSupplierCode) supplierCode.value = m.defaultSupplierCode;
    loading.value = true;
    try {
      const dto = await getInspectPlan(code);
      // null 表示该物料未配置「已发布」检验方案（后端 404），属正常分支：允许用户手动添加检验项。
      if (!dto) {
        plan.value = null;
        planLoaded.value = true;
        items.value = [];
        ElMessage.warning(`物料 ${code} 未指定可用的默认检验方案，可手动添加检验项（请在后台「物料主数据」指定默认方案并发布）`);
        return;
      }
      plan.value = dto;
      planLoaded.value = true;
      // 缺规格测量项不阻塞（Doc/18 P2）：方案解析宽松模式已跳过它们，
      // 清单交录入页尺寸区展示「规格待补」，就地补录后并入 items。
      missingSpecs.value = dto.missingSpecs ?? [];
      categoryId.value = dto.categoryId ?? 0;
      items.value = dto.items.map((p) => ({
        uid: nextUid(),
        inspectItemCode: p.inspectItemCode,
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
        basis: p.basis ?? null,
        selected: true, // 默认勾选（与原型一致）
      }));
      // 方案存在但没有适用项（明细被全部标记为不适用）时提示，仍允许手动自定义
      if (dto.items.length === 0) {
        ElMessage.warning(`物料 ${code} 的默认方案 ${dto.planCode} v${dto.version} 没有适用的检验项，可手动添加`);
      }
      // 件数 0 的类别（如性能默认 0）不勾选方案预载项——阶段二不出现「已选 3 项却不检」的矛盾状态
      syncSelectionWithCounts();
    } catch (e: any) {
      plan.value = null;
      planLoaded.value = false;
      items.value = [];
      missingSpecs.value = [];
      categoryId.value = 0;
      // 「未配置方案」的 404 已在 getInspectPlan 内部转成 null 并给了黄色提示；
      // 走到这里的是 401/403/500 等真异常，提示由 http.ts 统一拦截器负责，此处仅本地降级。
    } finally {
      loading.value = false;
    }
  }

  /**
   * 拉取缺规格预检（Doc/18 P2）：续录/继续检验场景下预建单快照里没有缺规格项，
   * 进单后按料号拉一次待补清单，供录入页提示并就地补录。失败静默（提示性能力，不阻断录入）。
   */
  async function loadMissingSpecs(code: string) {
    if (!code) return;
    try {
      const res = await getMissingSpecs(code);
      missingSpecs.value = res.missing ?? [];
      if (res.categoryId) categoryId.value = res.categoryId;
    } catch {
      missingSpecs.value = [];
    }
  }

  /**
   * 就地补录成功后，把新规格行并入当前检验项集合（Doc/18 P2）。
   *
   * 两条路径共用：阶段二新单不走整体 reload（避免冲掉质检员已做的手工配置）；
   * 继续检验/续录（阶段三直进）预建单快照里没有这些项，必须就地补加才能检。
   * 已存在同项目码的项跳过（防重复点击堆叠）；并入后重建网格。
   */
  function applyQuickAddedItems(rows: {
    inspectItemCode: string;
    itemName: string;
    equipment: string | null;
    stdValue: number;
    upperLimit: number;
    lowerLimit: number;
    unit: string;
  }[]) {
    for (const r of rows) {
      if (items.value.some((i) => i.inspectItemCode === r.inspectItemCode)) continue;
      items.value.push({
        uid: nextUid(),
        inspectItemCode: r.inspectItemCode,
        itemName: r.itemName,
        category: 'Dimension',
        source: 'FromPlan',
        equipment: r.equipment,
        stdValue: r.stdValue,
        upperLimit: r.upperLimit,
        lowerLimit: r.lowerLimit,
        unit: r.unit,
        decimalPlaces: 2,
        includeUpper: true,
        includeLower: true,
        ac: 0,
        isKeyItem: false,
        forbidConcession: false,
        defaultSampleCount: pieceCount('Dimension'),
        referenceValue: null,
        basis: null,
        selected: true,
      });
    }
    missingSpecs.value = [];
    syncSelectionWithCounts();
    if (stage.value >= 2) ensureGrid();
  }

  /** 解除 RC 带入锁定：保留已带入的值，只把字段恢复为可编辑。 */
  function clearReceiptSelection() {
    fromReceipt.value = false;
    receiptLookup.value = null;
    // 批号是随行带入的，解锁后必须一起清，否则会挂到下一张单上
    productionBatchNo.value = '';
  }

  /**
   * 从收货单行带入抬头字段并预载默认方案。
   * 返回 false 表示被规则拦截（整单作废 / 该行已有检验单），由调用方给出明确提示。
   */
  async function applyReceiptLine(line: ReceiptLookupLineDto, receipt: ReceiptLookupDto): Promise<boolean> {
    if (receipt.status === 'Voided') return false;
    if (line.hasInspectionOrder) return false;

    itemCode.value = line.itemCode;
    // loadPlan 会按物料主数据带出默认供应商，随后用收货单上的供应商覆盖——收货数据优先。
    await loadPlan(line.itemCode);
    supplierCode.value = receipt.supplierCode || '';
    rcNumber.value = receipt.rcNumber;
    rcLineNo.value = line.rcLineNo;
    // 生产批号随行带入；收货行没带时留空，检验员可在抬头手填
    productionBatchNo.value = line.productionBatchNo || '';
    poLine.value = [line.poNumber, line.poLineNo, line.sequenceNo]
      .filter((v) => v !== null && v !== undefined && v !== '')
      .join(' / ');

    fromReceipt.value = true;
    receiptLookup.value = receipt;
    return true;
  }

  function toggleItem(uid: string) {
    const it = items.value.find((i) => i.uid === uid);
    if (it) it.selected = !it.selected;
    // 兜底：0 件类别的项不允许被勾选（正常情况下该类配置区已折叠，点不到芯片）
    syncSelectionWithCounts();
  }

  /**
   * 一键带入包装与标识检查模板（5 项，外观类）。
   * 已存在同名项则跳过，避免重复点击堆出一串同名项；返回实际新增条数。
   */
  function addPackagingTemplate(): number {
    const existed = new Set(items.value.map((i) => i.itemName.trim()));
    let added = 0;
    for (const t of PACKAGING_TEMPLATE) {
      if (existed.has(t.name)) continue;
      items.value.push({
        uid: nextUid(),
        inspectItemCode: null,
        itemName: t.name,
        category: 'Visual',
        source: 'Custom',
        equipment: '目视',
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
        defaultSampleCount: pieceCount('Visual'),
        referenceValue: t.referenceValue,
        basis: null,
        selected: true,
      });
      added++;
    }
    syncSelectionWithCounts();
    return added;
  }

  function addCustomItem(category: Category, name: string, equipment: string | null) {
    items.value.push({
      uid: nextUid(),
      inspectItemCode: null,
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
      basis: null,
      selected: true,
    });
    syncSelectionWithCounts();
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
      inspectItemCode: null,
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
      basis: null,
      selected: true,
    });
    syncSelectionWithCounts();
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
        const cell = old[i] ?? {
          pieceNo: i + 1,
          passFail: 'Pass',
          measureValue: null,
          referenceValue: '',
          isNa: false,
          valueSource: null,
        };
        prefillCell(item, cell);
        next.push(cell);
      }
      values.value[item.uid] = next;
    }
  }

  /**
   * 尺寸项按标准值预填（系统开关，可关）。
   *
   * 只填「未录 + 未勾 N/A + 有标准值」的格，绝不覆盖已录值：
   * 因此续录草稿、继续检验、已手填过的单都不会被洗掉，只补齐空白格。
   * 标记 valueSource=Default，提交时落 InspectRecord.ValueSource 区分「默认放行」与「真测」。
   *
   * @returns 是否发生了填充（调用方可据此给提示）。
   */
  function prefillCell(item: DraftItem, cell: PieceCell): boolean {
    if (!prefillMeasureValue.value) return false;
    if (item.category !== 'Dimension') return false;
    if (item.stdValue == null) return false;
    if (cell.isNa || cell.measureValue != null) return false;
    // 用户显式清空的格不再回填：否则清空后改件数 / 返回上一步再进来，ensureGrid 会把标准值又填回来
    if (cell.prefillSuppressed) return false;

    cell.measureValue = item.stdValue;
    cell.valueSource = 'Default';
    return true;
  }

  /** 一键填标准值：指定 uid 只填该项，不传则填所有已选尺寸项；已勾 N/A 的件跳过。返回填充格数。 */
  function fillStandardValues(uid?: string): number {
    let count = 0;
    for (const item of items.value) {
      if (uid && item.uid !== uid) continue;
      if (!item.selected || item.category !== 'Dimension' || item.stdValue == null) continue;
      for (const cell of values.value[item.uid] ?? []) {
        if (cell.isNa) continue;
        cell.measureValue = item.stdValue;
        cell.valueSource = 'Default';
        cell.prefillSuppressed = false;
        count++;
      }
    }
    return count;
  }

  /** 清空实测值：指定 uid 只清该项，不传则清所有已选尺寸项；回到「未录」。返回清空格数。 */
  function clearMeasureValues(uid?: string): number {
    let count = 0;
    for (const item of items.value) {
      if (uid && item.uid !== uid) continue;
      if (!item.selected || item.category !== 'Dimension') continue;
      for (const cell of values.value[item.uid] ?? []) {
        if (cell.isNa || cell.measureValue == null) continue;
        cell.measureValue = null;
        cell.valueSource = null;
        // 打上「用户显式清空」标记，后续 ensureGrid（改件数、返回重进）不再按标准值回填
        cell.prefillSuppressed = true;
        count++;
      }
    }
    return count;
  }

  /** 阶段一 → 阶段二。进入前先拉一次录入页开关（尺寸预填策略），失败降级为不预填。 */
  async function generateOrder() {
    if (!itemCode.value) {
      ElMessage.warning('请先选择物料');
      return;
    }
    if (!planLoaded.value) {
      // 兜底：未加载到方案也允许进入（手动配置）
      planLoaded.value = true;
    }
    await loadEntryOptions();
    stage.value = 2;
  }

  /** 阶段二 → 阶段三：构建逐件网格。0 件类别的勾选联动由 syncSelectionWithCounts 兜底（进入前再跑一次）。 */
  function beginEntry() {
    syncSelectionWithCounts();
    ensureGrid();
    stage.value = 3;
  }

  /** 阶段三 → 阶段二：回到检验项配置，保留已选项与逐件录入数据（网格在再次进入时由 ensureGrid 对齐）。 */
  function backToConfig() {
    if (stage.value === 3) stage.value = 2;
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
    const empty = raw === '' || raw == null;
    cell.measureValue = empty ? null : Number(raw);
    // 人工经手即转 Manual：哪怕改成的数恰好等于标准值，也是人确认过的，不能算「默认放行」
    cell.valueSource = empty ? null : 'Manual';
    // 人工清空等同显式清空，后续 ensureGrid 不再按标准值回填；重新录入则解除
    cell.prefillSuppressed = empty;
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
        // 测值来源：Default=按标准值预填未改动 / Manual=人工录入；无值不标来源
        valueSource: isNumeric && c.measureValue != null ? (c.valueSource ?? 'Manual') : null,
        // 只带当前仍判不合格的件：改成合格后残留的描述不落库，避免脏数据
        description: ngEntries.value.some((n) => n.uid === item.uid && n.pieceNo === c.pieceNo)
          ? (defectDescriptions.value[`${item.uid}#${c.pieceNo}`]?.trim() || null)
          : null,
        // 缺陷类型编码同理：合格件不带，避免把「已改判」的旧归类写进 DefectRecord
        defectCode: ngEntries.value.some((n) => n.uid === item.uid && n.pieceNo === c.pieceNo)
          ? (defectCodes.value[`${item.uid}#${c.pieceNo}`] || null)
          : null,
      }));
      return {
        inspectItemCode: item.inspectItemCode,
        itemName: item.itemName,
        category: item.category,
        source: item.source,
        equipment: item.equipment,
        // 台账量具编号随检具文本反查（Doc/19）：选中台账量具才带，提交端校准过期硬拦截
        gaugeCode: resolveGaugeCode(item.equipment),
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
        basis: item.basis?.trim() || null,
        sampleCount: cells.length,
        pieces,
      };
    });

    return {
      itemCode: itemCode.value,
      supplierCode: supplierCode.value || null,
      // RC 号必填：去掉原来的 `|| null`，空串必须原样透出让后端给出明确 400，
      // 否则静默转 null 会绕过校验、落库撞唯一索引 (RCNumber,RCLineNo,InspectCount)。
      rcNumber: rcNumber.value.trim(),
      rcLineNo: rcLineNo.value,
      productionBatchNo: productionBatchNo.value.trim() || null,
      sampleMode: sampleMode.value,
      sampleCountVisual: counts.value.Visual,
      sampleCountDimension: counts.value.Dimension,
      sampleCountFunction: counts.value.Function,
      items: orderItems,
    };
  }

  async function submit() {
    if (submitted.value) return;
    if (!rcNumber.value?.trim()) {
      ElMessage.warning('请填写收货单号 RC');
      return;
    }
    if (selectedItems.value.length === 0) {
      ElMessage.warning('至少包含一个检验项');
      return;
    }
    submitting.value = true;
    try {
      // 草稿与继续检验统一走 updateOrderId 就地提交（后端已允许 Draft 状态）：
      // 保留同一张单号，草稿阶段上传的缺陷照片不会因「删草稿 + 新建单」变成孤儿。
      const dto = buildSubmitDto();
      if (continuingOrderId.value != null) dto.updateOrderId = continuingOrderId.value;
      else if (continuingDraftId.value != null) dto.updateOrderId = continuingDraftId.value;
      const res = await submitInspectionOrder(dto);
      result.value = res;
      submitted.value = true;
      continuingOrderId.value = null;
      continuingDraftId.value = null;
      // 系统判定结论回灌默认处置：Accept→确认接收，Reject→默认拒收（用户可改让步接收）
      disposition.value = res.disposition === 'Reject' ? 'reject' : 'accept';
      remark.value = '';
      resetConcessionFields();
      reviewResult.value = null;
      ElMessage.success(`提交成功：${res.orderNo}（整批结论 ${res.disposition}，待审核）`);
      // 量具非阻断提示（Doc/19 决议②）：未登记校准到期日放行但提醒补录台账
      for (const w of res.warnings ?? []) ElMessage.warning(w);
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
    // 兜底：后端 JSON 键是 orderId（非 orderId），拿不到时给出明确提示，
    // 避免拼出 /inspection-order/undefined/disposition 这类难排查的 400。
    const orderId = result.value.orderId;
    if (!orderId) {
      ElMessage.error('提交结果缺少检验单 Id，请刷新后重新提交');
      return;
    }
    if (disposition.value === 'deviation' && !approver.value.trim()) {
      ElMessage.warning('让步接收必须填写批准人');
      return;
    }
    // 范围是让步可追溯的前提：不写清哪批货、多少件，事后没人能核对特采边界
    if (disposition.value === 'deviation' && !concessionScope.value.trim()) {
      ElMessage.warning('让步接收必须填写让步范围（订单号 / 数量）');
      return;
    }
    reviewing.value = true;
    try {
      const kind = disposition.value === 'accept' ? 'Accept' : disposition.value === 'reject' ? 'Reject' : 'Concession';
      const isConcession = kind === 'Concession';
      const res = await reviewDisposition(orderId, {
        disposition: kind,
        approver: approver.value || null,
        remark: remark.value || null,
        // 非让步时四个边界字段一并置空，后端也会按处置结论再清一次（双保险）
        concessionScope: isConcession ? concessionScope.value.trim() || null : null,
        isolationRequired: isConcession ? isolationRequired.value : false,
        extraVerification: isConcession ? extraVerification.value.trim() || null : null,
        supplierActionRequired: isConcession ? supplierActionRequired.value : false,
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
    // 待检验/检验中的单已由后端预建并占用 RC 行，草稿端点只允许 Status=Draft，
    // 强行调用会 409；引导用户直接录入并提交。
    if (continuingOrderId.value != null) {
      ElMessage.warning('该检验单已预建，请直接录入并提交，不能存回草稿');
      return;
    }
    if (!rcNumber.value?.trim()) {
      ElMessage.warning('请填写收货单号 RC');
      return;
    }
    if (selectedItems.value.length === 0) {
      ElMessage.warning('至少包含一个检验项');
      return;
    }
    drafting.value = true;
    try {
      // 续录中的草稿带上 draftId → 服务端就地更新；不带则新建。
      // 不能走「先建新单再删旧草稿」：InspectionOrder 上有唯一索引
      // IU_InspectionOrder_RCNumber_RCLineNo_InspectCount，插入阶段就会撞键。
      const dto = { ...buildSubmitDto(), draftId: continuingDraftId.value };
      const res = await saveDraft(dto);
      continuingDraftId.value = res.orderId;
      draftResult.value = res;
      drafted.value = true;
      ElMessage.success(`草稿已保存：${res.orderNo}（可在「检验单查询」中继续录入）`);
    } catch (e: any) {
      // 409 被 http 拦截器静默（避免重复红条），这里单独给可读提示：
      // RC 行被占用时用户需要知道是去续录草稿还是走复检，不能只给一个 500/静默。
      if (e?.response?.status === 409) {
        const msg = (e.response?.data as any)?.message ?? '保存草稿失败（该 RC 行已被占用）';
        ElMessage.warning(msg);
      }
      // 其他错误已由拦截器提示
    } finally {
      drafting.value = false;
    }
  }

  /** 载入草稿详情回填：将后端返回的提交 DTO 还原进 store 状态（续录入口）。 */
  async function loadDraftById(id: number) {
    // 续录直进阶段三，网格在 loadDraft 里就建：先把预填开关拿到位，否则空白格补不上标准值
    await loadEntryOptions();
    const dto = await getInspectionOrder(id);
    loadDraft(dto);
    // 后端对草稿会回填 draftId；取不到时退化为入参 id
    continuingDraftId.value = dto.draftId ?? id;
    continuingOrderId.value = null;
    // 续录单快照里可能缺「补录前的测量项」，拉一次待补清单供录入页提示（Doc/18 P2）
    await loadMissingSpecs(itemCode.value);
  }

  /** 载入已存在的待检验/检验中单，供查询页「继续检验」入口回填并提交原单。 */
  async function loadOrderById(id: number) {
    await loadEntryOptions();
    const dto = await getInspectionOrder(id);
    loadDraft(dto);
    // 后端对非草稿单回填 updateOrderId；取不到时退化为入参 id
    continuingOrderId.value = dto.updateOrderId ?? id;
    continuingDraftId.value = null;
    // 收货预建单在缺规格时按宽松模式跳过建行（Doc/18 P2），进单后拉待补清单供就地补录
    await loadMissingSpecs(itemCode.value);
  }

  /** 将提交 DTO 反向映射回录入状态（阶段三网格），供续录/回填。 */
  function loadDraft(dto: InspectionOrderSubmitDto) {
    // 草稿/待检验单是独立来源：不清掉旧带入锁，用户会看到字段只读却不知道来自哪一行。
    clearReceiptSelection();
    itemCode.value = dto.itemCode ?? '';
    supplierCode.value = dto.supplierCode ?? '';
    rcNumber.value = dto.rcNumber ?? '';
    rcLineNo.value = dto.rcLineNo;
    // 必须放在 clearReceiptSelection() 之后：那一步会把随行带入的批号清空
    productionBatchNo.value = dto.productionBatchNo ?? '';
    // 历史空 RC 单（必填规则上线前建立）回填时提示补填，否则提交会被后端 400 拒绝
    if (!rcNumber.value.trim()) {
      ElMessage.warning('该检验单未填收货单号 RC，提交前请先补填');
    }
    sampleMode.value = (dto.sampleMode as SampleMode) || 'Category';
    counts.value = {
      // 件数 0 合法（该类不检），必须用 ?? 而不是 ||——0 被 || 会错误恢复成默认值
      Visual: dto.sampleCountVisual ?? DEFAULT_COUNTS.Visual,
      Dimension: dto.sampleCountDimension ?? DEFAULT_COUNTS.Dimension,
      Function: dto.sampleCountFunction ?? DEFAULT_COUNTS.Function,
    };
    plan.value = null;
    planLoaded.value = true;
    items.value = dto.items.map((it) => ({
      uid: nextUid(),
      inspectItemCode: it.inspectItemCode,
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
      basis: it.basis ?? null,
      selected: true,
    }));
    values.value = {};
    dto.items.forEach((it, idx) => {
      const uid = items.value[idx].uid;
      const cells: PieceCell[] = it.pieces.map((p) => ({
        pieceNo: p.pieceNo,
        passFail: p.isNa ? 'NA' : (p.passFail === 'Fail' ? 'Fail' : 'Pass'),
        // 未录（None）在库里是 0，必须还原成空：否则续录会显示 0，还会被判超差标红
        measureValue: it.category === 'Dimension' && p.passFail !== 'None' ? p.measureValue : null,
        referenceValue: '',
        isNa: p.isNa,
        valueSource:
          p.passFail !== 'None' && (p.valueSource === 'Default' || p.valueSource === 'Manual')
            ? p.valueSource
            : null,
      }));
      values.value[uid] = cells;
      // 不合格描述回填：用新生成的 uid 重建 key，续录时输入框能直接带出原文
      it.pieces.forEach((p) => {
        if (p.description) defectDescriptions.value[`${uid}#${p.pieceNo}`] = p.description;
        // 缺陷类型也要回填，否则续录时下拉显示为空、再提交就把归类洗掉了
        if (p.defectCode) defectCodes.value[`${uid}#${p.pieceNo}`] = p.defectCode;
      });
    });
    // 历史单可能带着 0 件类别的项：回填后按当前件数联动取消勾选，
    // 否则提交时会把空网格项一并落库（与新建路径的 syncSelectionWithCounts 口径一致）
    syncSelectionWithCounts();
    ensureGrid(); // 与抽检件数对齐，补全网格
    stage.value = 3;
    submitted.value = false;
    drafted.value = false;
    draftResult.value = null;
    result.value = null;
    reviewResult.value = null;
    resetConcessionFields();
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
    clearReceiptSelection();
    stage.value = 1;
    items.value = [];
    values.value = {};
    defectDescriptions.value = {};
    defectCodes.value = {};
    plan.value = null;
    planLoaded.value = false;
    missingSpecs.value = [];
    categoryId.value = 0;
    // 清空 RC 相关字段，避免「重新选择」后旧 RC 残留导致误提交/撞键
    rcNumber.value = '';
    rcLineNo.value = 1;
    productionBatchNo.value = '';
    result.value = null;
    submitted.value = false;
    draftResult.value = null;
    drafted.value = false;
    continuingDraftId.value = null;
    continuingOrderId.value = null;
    sampleMode.value = 'Category';
    counts.value = { ...DEFAULT_COUNTS };
    remark.value = '';
    resetConcessionFields();
  }

  return {
    stage,
    itemCode,
    supplierCode,
    poLine,
    rcNumber,
    rcLineNo,
    productionBatchNo,
    sampleMode,
    counts,
    plan,
    items,
    missingSpecs,
    categoryId,
    loadMissingSpecs,
    applyQuickAddedItems,
    values,
    defectDescriptions,
    defectCodes,
    defects,
    defectsLoaded,
    loadDefects,
    loading,
    planLoaded,
    itemMasters,
    itemMastersLoading,
    itemMastersLoaded,
    gaugeOptions,
    loadGaugeOptions,
    prefillMeasureValue,
    loadEntryOptions,
    submitting,
    result,
    submitted,
    disposition,
    approver,
    reviewing,
    reviewResult,
    reviewed,
    remark,
    concessionScope,
    isolationRequired,
    extraVerification,
    supplierActionRequired,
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
    loadItemMasters,
    loadPlan,
    toggleItem,
    addCustomItem,
    addPackagingTemplate,
    addDimensionItem,
    removeItem,
    ensureGrid,
    fillStandardValues,
    clearMeasureValues,
    generateOrder,
    beginEntry,
    backToConfig,
    togglePiece,
    setPieceValue,
    setPieceNa,
    setPieceReference,
    buildSubmitDto,
    submit,
    review,
    saveDraftOrder,
    loadDraftById,
    loadOrderById,
    continuingDraftId,
    continuingOrderId,
    fromReceipt,
    receiptLookup,
    clearReceiptSelection,
    applyReceiptLine,
    loadOrders,
    reset,
  };
});
