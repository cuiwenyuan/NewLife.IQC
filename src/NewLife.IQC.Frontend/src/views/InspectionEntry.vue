<script setup lang="ts">
import { computed, ref, watch, onMounted } from 'vue';
import { storeToRefs } from 'pinia';
import { ElMessage } from 'element-plus';
import { useInspectionStore } from '../stores/inspection';
import { useAuthStore } from '../stores/auth';
import { useRoute, useRouter } from 'vue-router';
import { uploadDefectPhoto } from '../api/defectPhoto';
import { getSyncStatus, pullReceipts } from '../api/sync';
import { lookupByRC } from '../api/receipt';
import { getPendingRectifications } from '../api/rectification';
import { pendingRectificationHint } from '../utils/rectification';
import { DIMENSION_TOLERANCES, DIMENSION_EQUIPMENTS, toleranceToDeviations } from '../utils/dimension';
import { quickAddSpecs, getSpecFamilies, getFamilyReference } from '../api/dimensionSpec';
import type { Category, DefectItemDto, DefectPhotoDto, DimensionSpecFamilyRowDto, GaugeOptionDto, ReceiptLookupDto, ReceiptLookupLineDto, SpecFamilyOptionDto } from '../types/api';
import type { SyncStatus } from '../api/sync';

const store = useInspectionStore();
const auth = useAuthStore();
const route = useRoute();
const router = useRouter();

/** 检验员姓名：只用于界面展示——创建人由服务端按登录会话留痕，前端不再提交（见 Doc/14）。 */
const operatorName = computed(() => auth.user?.displayName || auth.user?.name || '—');

/**
 * 是否有权审核（锁定处置）。无权限时按钮置灰并给出说明——后端 [IqcPermission] 仍会 403，
 * 这里只是不把人引到一个必然失败的点击上。
 */
const canReview = computed(() => auth.hasPermission('ReviewDisposition'));

/** 跳到「检验查询」并预筛未完成草稿，供存完草稿后继续录入。 */
function goDraftList() {
  router.push({ path: '/history', query: { status: 'Draft' } });
}
const {
  stage,
  itemCode,
  supplierCode,
  poLine,
  rcNumber,
  rcLineNo,
  productionBatchNo,
  sampleMode,
  counts,
  items,
  missingSpecs,
  specFamilyId,
  loading,
  planLoaded,
  plan,
  itemMasters,
  submitting,
  result,
  submitted,
  drafting,
  draftResult,
  drafted,
  continuingDraftId,
  continuingOrderId,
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
  batchFail,
  ngEntries,
  defects,
  fromReceipt,
  receiptLookup,
} = storeToRefs(store);

// 物料可搜索下拉：本地模糊过滤 itemMasters（GET /api/item-masters 全量缓存）
const itemMasterOptions = itemMasters;

// 缺陷类型下拉：按归属类别分组展示（类别仍是英文常量，页面显示中文标签；未知类别原样显示）
const DEFECT_CATEGORY_LABEL: Record<string, string> = {
  Visual: '外观',
  Dimension: '尺寸',
  Function: '性能',
  Material: '资料/材质',
};
const defectGroups = computed(() => {
  const map = new Map<string, DefectItemDto[]>();
  for (const d of defects.value) {
    const key = d.category || '其他';
    if (!map.has(key)) map.set(key, []);
    map.get(key)!.push(d);
  }
  return Array.from(map, ([label, list]) => ({ label: DEFECT_CATEGORY_LABEL[label] ?? label, items: list }));
});

// 阶段一表单校验规则：RC 号为必填（空值会撞数据库唯一索引 RCNumber+RCLineNo+InspectCount）
const formRules = {
  rcNumber: [{ required: true, whitespace: true, message: '请填写收货单号 RC', trigger: 'blur' }],
};

// ======== RC 快速带入：按 RC 查已落库收货单 → 列表选行带入抬头 ========
// 这是录入页的主入口；下方手工表单作为未同步单据的兜底路径。
const rcSearchInput = ref('');
const rcInputRef = ref<any>(null);
const receiptResult = ref<ReceiptLookupDto | null>(null);
const rcSearching = ref(false);
const rcSearched = ref(false);

/** 整单作废的收货单不允许带入建单（行级禁用 + store 双重拦截）。 */
const receiptVoided = computed(() => receiptResult.value?.status === 'Voided');

/** PO 展示文本：PO 号 / 行号 / 到货序次，空值跳过。 */
function receiptLinePoText(line: ReceiptLookupLineDto): string {
  return [line.poNumber, line.poLineNo, line.sequenceNo]
    .filter((v) => v !== null && v !== undefined && v !== '')
    .join(' / ') || '—';
}

/** 只清本地查询态（载入草稿/已有单时调用，避免残留上一次搜索结果）。 */
function resetReceiptSearch() {
  receiptResult.value = null;
  rcSearchInput.value = '';
  rcSearched.value = false;
}

async function searchReceipt() {
  const rc = rcSearchInput.value.trim();
  if (!rc) {
    ElMessage.warning('请输入收货单号 RC');
    return;
  }
  rcSearching.value = true;
  rcSearched.value = true;
  try {
    receiptResult.value = await lookupByRC(rc);
    if (receiptVoided.value) {
      ElMessage.warning('该收货单已作废（Voided），不能带入建单');
      return;
    }

    // 扫码枪快捷路径：一单只有一行且可带入时直接带入，省掉「选行」这一步点击。
    // 只是填表，仍要人工点「生成检验单」，所以自动带入不会误建单。
    const bringable = receiptResult.value.lines.filter((l) => !l.hasInspectionOrder);
    if (!fromReceipt.value && bringable.length === 1) {
      await selectReceiptLine(bringable[0]);
    }
  } catch (e: any) {
    receiptResult.value = null;
    // 404 = 业务上没查到，lookupByRC 已关掉全局红条，这里给黄色提示
    if (e?.response?.status === 404) {
      ElMessage.warning(`未找到 RC ${rc} 的收货单，请确认已同步或改用手填`);
    }
    // 其他错误由 http 拦截器统一提示
  } finally {
    rcSearching.value = false;
  }
}

/** 选行带入：抬头五个字段由 store 锁定，防止与收货行脱节。 */
async function selectReceiptLine(line: ReceiptLookupLineDto) {
  if (!receiptResult.value) return;
  if (receiptVoided.value) {
    ElMessage.warning('收货单已作废，不能带入建单');
    return;
  }
  if (line.hasInspectionOrder) {
    ElMessage.warning(`该行已有检验单 ${line.existingOrderNo || '—'}，不能重复建单`);
    return;
  }
  const ok = await store.applyReceiptLine(line, receiptResult.value);
  if (ok) {
    ElMessage.success(`已带入 RC 行 ${line.rcLineNo}（${line.itemCode}），请设置抽检件数`);
  } else {
    ElMessage.warning('该行不可带入建单');
  }
}

/** 解除带入锁定：保留已带入值，用户可手工修正。 */
function clearReceiptSelection() {
  store.clearReceiptSelection();
  resetReceiptSearch();
}

/** 一键带入包装与标识检查模板（5 项），已存在同名项跳过。 */
function onAddPackagingTemplate() {
  const added = store.addPackagingTemplate();
  if (added === 0) {
    ElMessage.info('包装与标识检查项已在列表中，无需重复添加');
    return;
  }
  ElMessage.success(`已带入 ${added} 项包装与标识检查（可逐项取消或改名）`);
}

/** 阶段二「重新选择」：回到阶段一并清空搜索/带入态。 */
function onResetAll() {
  store.reset();
  resetReceiptSearch();
  // 丢弃未落库的缩略图，释放 objectURL，避免重选后还挂着上一张单的照片
  Object.values(photos.value).flat().forEach((p) => {
    if (p.url.startsWith('blob:')) URL.revokeObjectURL(p.url);
  });
  photos.value = {};
  pendingPhotos.value = {};
  photoTypes.value = {};
}

// 缺陷照片：按 `${itemName}#${pieceNo}` 维度缓存。录入阶段选文件即显示缩略图；
// 此时尚无检验单号，先本地暂存（objectURL 预览），存草稿/提交拿到单号后自动上传并换成服务端 URL。
type PendingPhoto = { file: File; dto: DefectPhotoDto; itemName: string; pieceNo: number; photoType: string };
const photos = ref<Record<string, DefectPhotoDto[]>>({});
const pendingPhotos = ref<Record<string, PendingPhoto[]>>({});
const uploadingKey = ref<string | null>(null);
const photoKey = (itemName: string, pieceNo: number) => `${itemName}#${pieceNo}`;

// 照片类型：现场一张单里既有坏件特写，也有「外箱破了」「标签贴错」的证据，
// 混在一起后续没法按问题分层（C-3）。按件记住「下一张传什么类型」，默认缺陷本体。
const PHOTO_TYPE_OPTIONS = [
  { value: 'Defect', label: '缺陷' },
  { value: 'Package', label: '包装' },
  { value: 'Label', label: '标签' },
  { value: 'Batch', label: '整批' },
];
const photoTypeLabels: Record<string, string> = Object.fromEntries(PHOTO_TYPE_OPTIONS.map((o) => [o.value, o.label]));
const photoTypes = ref<Record<string, string>>({});
const photoTypeOf = (key: string) => photoTypes.value[key] || 'Defect';

/** 把本地暂存的照片传到已落库检验单；成功后用服务端 DTO 替换临时缩略图，失败留待重试。 */
async function flushPendingPhotos(orderNo: string) {
  const keys = Object.keys(pendingPhotos.value);
  if (!keys.length) return;
  let uploaded = 0;
  let failed = 0;
  for (const key of keys) {
    const pending = pendingPhotos.value[key] || [];
    if (!pending.length) continue;
    const remain: PendingPhoto[] = [];
    for (const item of pending) {
      try {
        const fd = new FormData();
        fd.append('OrderNo', orderNo);
        fd.append('ItemName', item.itemName);
        fd.append('PieceNo', String(item.pieceNo));
        fd.append('PhotoType', item.photoType);
        fd.append('File', item.file);
        const dto = await uploadDefectPhoto(fd);
        const list = photos.value[key] || [];
        const idx = list.findIndex((p) => p.id === item.dto.id);
        if (idx >= 0) list[idx] = dto;
        if (item.dto.url.startsWith('blob:')) URL.revokeObjectURL(item.dto.url);
        uploaded++;
      } catch {
        remain.push(item); // 不静默丢图，下次保存再试
        failed++;
      }
    }
    if (remain.length) pendingPhotos.value[key] = remain;
    else delete pendingPhotos.value[key];
  }
  if (uploaded) ElMessage.success(`${uploaded} 张缺陷照片已保存`);
  if (failed) ElMessage.warning(`${failed} 张照片上传失败，可重新选择上传`);
}

async function onPhotoSelected(itemName: string, pieceNo: number, ev: Event) {
  const input = ev.target as HTMLInputElement;
  const file = input.files?.[0];
  input.value = '';
  if (!file) return;
  const key = photoKey(itemName, pieceNo);
  const orderNo = result.value?.orderNo || draftResult.value?.orderNo;

  // 已有单号就直接上传（提交后的上传区走这里）；有失败暂存时先攒着一起 flush
  if (orderNo && !pendingPhotos.value[key]?.length) {
    uploadingKey.value = key;
    try {
      const fd = new FormData();
      fd.append('OrderNo', orderNo);
      fd.append('ItemName', itemName);
      fd.append('PieceNo', String(pieceNo));
      fd.append('PhotoType', photoTypeOf(key));
      fd.append('File', file);
      (photos.value[key] ??= []).push(await uploadDefectPhoto(fd));
      ElMessage.success('照片已上传');
    } catch {
      // 拦截器已提示
    } finally {
      uploadingKey.value = null;
    }
    return;
  }

  // 录入阶段还没单号：本地暂存 + 缩略图预览
  const tempId = -(Date.now() + Math.floor(Math.random() * 1000));
  const photoType = photoTypeOf(key);
  const dto: DefectPhotoDto = {
    id: tempId,
    orderNo: orderNo || '',
    itemName,
    pieceNo,
    seqInPiece: (photos.value[key]?.length || 0) + 1,
    photoType,
    fileName: file.name,
    filePath: '',
    url: URL.createObjectURL(file),
    createUserName: '',
    createTime: new Date().toISOString(),
  };
  (photos.value[key] ??= []).push(dto);
  (pendingPhotos.value[key] ??= []).push({ file, dto, itemName, pieceNo, photoType });
  ElMessage.info(orderNo ? '照片已暂存，将随本次保存上传' : '照片已暂存，提交或存草稿时自动上传');
}

const visualItems = computed(() => items.value.filter((i) => i.category === 'Visual'));
const dimensionItems = computed(() => items.value.filter((i) => i.category === 'Dimension'));
const functionItems = computed(() => items.value.filter((i) => i.category === 'Function'));

// 进入页面即加载物料主数据（GET /api/item-masters，替换骨架期 Mock）
// ?draftId= → 草稿续录；?orderId= → 已预建的待检验/检验中单继续检验（回填阶段三网格）
async function applyEntryQuery() {
  // 草稿/已有单是独立来源：先清掉上一次 RC 搜索结果，避免字段只读却看不到来源行
  resetReceiptSearch();
  const draftId = route.query.draftId;
  const orderId = route.query.orderId;
  if (draftId != null && draftId !== '') {
    try {
      await store.loadDraftById(Number(draftId));
      ElMessage.success('已载入草稿，可继续录入或提交');
    } catch {
      ElMessage.warning('草稿载入失败，可能已被删除');
    }
    return;
  }
  if (orderId != null && orderId !== '') {
    try {
      await store.loadOrderById(Number(orderId));
      ElMessage.success('已载入待检验单，录入完成后直接提交');
    } catch {
      ElMessage.warning('检验单载入失败，可能已被删除或状态已变更');
    }
  }
}

onMounted(async () => {
  await store.loadItemMasters();
  // 扫码枪场景：进页面就把焦点放在 RC 输入框，扫完直接回车查询（省掉一次点击）
  rcInputRef.value?.focus?.();
  // 缺陷类型下拉是辅助能力：失败只影响下拉，不阻断录入（store 内已吞异常）
  store.loadDefects();
  // 量具台账下拉（Doc/27）：失败静默，空台账时检具下拉退化成手输
  store.loadGaugeOptions();
  await applyEntryQuery();
  // 续录 / 继续检验进来时 rcNumber 可能已与初值相同，watch 不会触发，这里补一次
  refreshPendingRectifications();
  loadSyncStatus();
});

/* ---------------- 上一批未闭环整改提示（C-10） ---------------- */

/**
 * 同一条 RC 行上前几次检验留下的整改要求，进页面就提示一句，
 * 让检验员知道「这批货要顺便验证上次的问题改好没有」。
 *
 * 失败静默：这只是提示，拉不到不该挡住录入。
 */
const pendingRectHint = ref<string | null>(null);
// 请求序号：换了 RC 行后旧请求的结果必须丢掉，否则会显示上一行的提示
let pendingRectToken = 0;

async function refreshPendingRectifications() {
  const rc = rcNumber.value?.trim();
  const line = rcLineNo.value;
  const token = ++pendingRectToken;
  if (!rc || !line || line < 1) {
    pendingRectHint.value = null;
    return;
  }
  try {
    const res = await getPendingRectifications(rc, line);
    if (token === pendingRectToken) pendingRectHint.value = pendingRectificationHint(res.items);
  } catch {
    if (token === pendingRectToken) pendingRectHint.value = null;
  }
}

watch(() => [rcNumber.value, rcLineNo.value] as const, () => { refreshPendingRectifications(); });

// 已在录入页时再次带 query 跳转（组件不重新挂载），需监听变化重载
watch(
  () => [route.query.draftId, route.query.orderId],
  () => { applyEntryQuery(); },
);

// 自定义项输入
const addVisual = ref('');
const addVisualEquip = ref('');
const addFunction = ref('');
const addFunctionEquip = ref('');
// 尺寸测量项表单
const dimForm = ref({ name: '', std: 0, up: 0.01, lo: 0.01, unit: 'mm', equip: '' });
/** 常用公差下拉当前值（支持手工输入任意 `±x` 格式，allow-create）。 */
const dimTolerance = ref('');

/**
 * 选中常用公差后按当前标准值换算上下偏差并回填表单。
 * 手工输入无法解析的文本（如缺少 `±` 前缀）不覆盖原有偏差，避免误清。
 */
function onToleranceChange(label: string) {
  const dev = toleranceToDeviations(label, Number(dimForm.value.std) || 0);
  if (!dev) return;
  dimForm.value.up = dev.upper;
  dimForm.value.lo = dev.lower;
}

/** 标准值变化时，已选公差若可换算则同步刷新上下偏差（百分比公差依赖标准值）。 */
watch(
  () => dimForm.value.std,
  () => { if (dimTolerance.value) onToleranceChange(dimTolerance.value); },
);

const MAX = 10;

function onModeChange(mode: 'Category' | 'Unified') {
  store.setMode(mode);
}

function onCount(cat: Category, n: number) {
  store.setCount(cat, n);
}

function onToggle(uid: string) {
  store.toggleItem(uid);
}

function onAddCustom(cat: 'Visual' | 'Function') {
  const name = (cat === 'Visual' ? addVisual.value : addFunction.value).trim();
  const equip = (cat === 'Visual' ? addVisualEquip.value : addFunctionEquip.value).trim();
  if (!name) return;
  if (items.value.some((i) => i.itemName === name && i.category === cat)) {
    ElMessage.warning('同名项已存在');
    return;
  }
  store.addCustomItem(cat, name, equip || null);
  if (cat === 'Visual') {
    addVisual.value = '';
    addVisualEquip.value = '';
  } else {
    addFunction.value = '';
    addFunctionEquip.value = '';
  }
}

function onAddDimension() {
  const f = dimForm.value;
  if (!f.name.trim()) return;
  store.addDimensionItem({
    name: f.name.trim(),
    stdValue: Number(f.std) || 0,
    upperDev: Number(f.up) || 0,
    lowerDev: Number(f.lo) || 0,
    unit: f.unit.trim() || 'mm',
    equipment: f.equip.trim() || null,
  });
  dimForm.value = { name: '', std: 0, up: 0.01, lo: 0.01, unit: 'mm', equip: '' };
  dimTolerance.value = '';
}

/* ---------------- 缺规格就地补录（Doc/26 P2：现场查图纸、当场录入、当天检验完） ---------------- */

/** 补录面板的一行输入。 */
interface QuickSpecRow {
  inspectItemCode: string;
  itemName: string;
  std: number | null;
  tolerance: string;
  up: number | null;
  lo: number | null;
  unit: string;
  equip: string;
}

const quickVisible = ref(false);
const quickRows = ref<QuickSpecRow[]>([]);
const quickSaving = ref(false);
/** 归入规格族 Id（规格族决定测量模板来源；料号未归属时必选一次，选一次永久记住）。 */
const quickFamilyId = ref(0);
const specFamilies = ref<SpecFamilyOptionDto[]>([]);
/** 同规格族其他料号的已录规格（Doc/26 P3，作参照不作默认）。 */
const familyRefs = ref<DimensionSpecFamilyRowDto[]>([]);

/** 补录行选公差后按标准值换算上下偏差（与手动添加测量项同款交互）。 */
function onQuickToleranceChange(row: QuickSpecRow) {
  const dev = toleranceToDeviations(row.tolerance, Number(row.std) || 0);
  if (!dev) return;
  row.up = dev.upper;
  row.lo = dev.lower;
}

/** 标准值变化时，已选公差若可换算则同步刷新上下偏差（百分比公差依赖标准值）。 */
function onQuickStdChange(row: QuickSpecRow) {
  if (row.tolerance) onQuickToleranceChange(row);
}

/** 打开就地补录面板：按待补清单建行，预选规格族并拉同族参考（辅助能力失败不阻断补录）。 */
async function openQuickPanel() {
  if (!missingSpecs.value.length) return;
  quickRows.value = missingSpecs.value.map((m) => ({
    inspectItemCode: m.inspectItemCode,
    itemName: m.itemName,
    std: null,
    tolerance: '',
    up: null,
    lo: null,
    unit: 'mm',
    equip: m.equipment || '',
  }));
  quickFamilyId.value = specFamilyId.value || 0;
  familyRefs.value = [];
  quickVisible.value = true;

  try {
    specFamilies.value = await getSpecFamilies();
  } catch {
    specFamilies.value = []; // 下拉为空仍可补录，只是不归族
  }
  if (specFamilyId.value > 0) {
    try {
      familyRefs.value = await getFamilyReference(specFamilyId.value, itemCode.value || undefined);
    } catch {
      familyRefs.value = [];
    }
  }
}

/** 保存补录：全部行校验通过后整批提交；成功即并入本次检验项（不整体刷新，保住已做的手工配置）。 */
async function onSaveQuickSpecs() {
  for (const r of quickRows.value) {
    if (r.std == null || r.up == null || r.lo == null) {
      ElMessage.warning(`「${r.itemName}」请填写标准值与上/下偏差（查图纸录入）`);
      return;
    }
  }
  quickSaving.value = true;
  try {
    const res = await quickAddSpecs({
      itemCode: itemCode.value,
      specFamilyId: quickFamilyId.value || 0,
      rows: quickRows.value.map((r) => ({
        inspectItemCode: r.inspectItemCode,
        stdValue: r.std!,
        upperDeviation: r.up!,
        lowerDeviation: r.lo!,
        unit: r.unit || 'mm',
        equipment: r.equip || null,
      })),
    });
    ElMessage.success(res.message || '补录成功，规格已永久复用');
    // 并入当前检验项集合：阶段二新单与阶段三继续检验共用（预建单快照里没有这些项，必须就地补加）
    store.applyQuickAddedItems(
      quickRows.value.map((r) => ({
        inspectItemCode: r.inspectItemCode,
        itemName: r.itemName,
        equipment: r.equip || null,
        stdValue: r.std!,
        upperLimit: r.std! + r.up!,
        lowerLimit: r.std! - r.lo!,
        unit: r.unit || 'mm',
      })),
    );
    quickVisible.value = false;
  } catch (e: any) {
    // 校验失败（400 + errors 清单）后端整批拒绝；拦截器可能已弹全局提示，这里补首条明细便于定位
    const errors = (e?.response?.data as any)?.errors as string[] | undefined;
    if (errors?.length) ElMessage.error(errors[0]);
  } finally {
    quickSaving.value = false;
  }
}

/** 收货数据同步状态（配置是否就绪、上次同步时间）；查询失败不影响录入。 */
const syncStatus = ref<SyncStatus | null>(null);

/* ---------------- 检具下拉与量具台账联动（Doc/27，C-6） ---------------- */

/**
 * 检具下拉选项：台账有量具 → 显示「名称（编号·校准状态）」，值仍取名称（快照文本不变）；
 * 台账为空 → 回落常用检具常量，全部可手输（allow-create），与改造前等价。
 * 提交时 store.buildSubmitDto 按检具文本反查 gaugeCode 做校准有效期硬拦截。
 */
interface EquipChoice {
  label: string;
  value: string;
  /** 过期红 / 临期黄的徽标样式类。 */
  cls: string;
}

/** 下拉显示文案：名称（编号·校准至 yyyy-MM-dd）或 名称（编号·未登记校准）。 */
function gaugeLabel(g: GaugeOptionDto): string {
  const cal =
    g.nextCalibrationDate ? `·校准至 ${g.nextCalibrationDate.slice(0, 10)}` : '·未登记校准';
  return `${g.name}（${g.gaugeCode}${cal}）`;
}

const equipChoices = computed<EquipChoice[]>(() => {
  if (store.gaugeOptions.length) {
    return store.gaugeOptions.map((g) => ({
      label: gaugeLabel(g),
      value: g.name,
      cls:
        g.calState === 'expired'
          ? 'gauge-expired'
          : g.calState === 'expiring'
            ? 'gauge-expiring'
            : '',
    }));
  }
  return DIMENSION_EQUIPMENTS.map((eq) => ({ label: eq, value: eq, cls: '' }));
});const syncing = ref(false);

async function loadSyncStatus() {
  try {
    syncStatus.value = await getSyncStatus();
  } catch (e) {
    // 只是顶部横幅的辅助信息，取不到不阻断录入（接口已静默，不弹全局红条）
    syncStatus.value = null;
    console.warn('[entry] 同步状态获取失败，已跳过同步提示', e);
  }
}

/** 同步面板提示语：区分「未配置上游」「已配置但还没同步过」「上次同步时间」。 */
const syncHint = computed(() => {
  const s = syncStatus.value;
  if (!s) return '同步状态未知';
  if (!s.receiptSyncConfigured) return '上游地址未配置（Iqc:ReceiptSync:BaseUrl）';
  if (s.receiptLastSyncTime) return `上次同步 ${String(s.receiptLastSyncTime).replace('T', ' ').slice(0, 16)}`;
  return '尚未同步过';
});

/** 手动触发同步 ERP/OA 收货单到业务表（落库后自动生成待检验单）。 */
async function onSyncReceipt() {
  if (syncing.value) return;

  syncing.value = true;
  try {
    const r = await pullReceipts();
    if (!r.success) {
      ElMessage.error(r.message || '同步失败');
    } else if (r.created > 0) {
      ElMessage.success(`${r.message}。请到「检验查询」打开待检验单继续检验`);
    } else {
      ElMessage.info(r.message || '没有新的收货单');
    }

    // 失败明细只提示首条，完整清单在同步摘要（Cube 系统参数）里可查
    const first = r.failures?.[0];
    if (r.failed > 0 && first) {
      ElMessage.warning(`首个失败：${first.key || '—'} ${first.message || ''}`);
    }

    loadSyncStatus();
  } catch (e: any) {
    ElMessage.error(e?.response?.data?.message || e?.message || '同步失败');
  } finally {
    syncing.value = false;
  }
}

function onItemCodeChange(code: string) {
  store.loadPlan(code);
}

function onGenerate() {
  if (!itemCode.value) {
    ElMessage.warning('请选择或输入物料编码');
    return;
  }
  if (!rcNumber.value?.trim()) {
    ElMessage.warning('请填写收货单号 RC');
    return;
  }
  store.generateOrder();
}

function onBeginEntry() {
  store.beginEntry();
}

function pieceFail(item: (typeof items.value)[number], pieceNo: number): boolean {
  const cells = store.values[item.uid] ?? [];
  const cell = cells.find((c) => c.pieceNo === pieceNo);
  if (!cell) return false;
  if (item.category === 'Dimension') {
    const v = cell.measureValue;
    if (v == null || cell.isNa) return false;
    const up = item.upperLimit;
    const lo = item.lowerLimit;
    if (up != null && (item.includeUpper ? v > up : v >= up)) return true;
    if (lo != null && (item.includeLower ? v < lo : v <= lo)) return true;
    return false;
  }
  return !cell.isNa && cell.passFail === 'Fail';
}

function onDispositionChange(val: string) {
  // 仅本地显示；权威判定以后端返回 result.disposition 为准（契约待确认，见 Doc/09）
  if (val === 'accept') approver.value = '';
}

async function onSubmit() {
  await store.submit();
  // 录入阶段暂存的照片，拿到正式单号后自动上传（草稿阶段传过的会随单号保留，不重复）
  if (result.value?.orderNo) await flushPendingPhotos(result.value.orderNo);
}

async function onSaveDraft() {
  await store.saveDraftOrder();
  if (draftResult.value?.orderNo) await flushPendingPhotos(draftResult.value.orderNo);
}

watch(stage, () => {
  // 进入阶段三时滚动到网格区
  if (stage.value === 3) {
    setTimeout(() => {
      document.getElementById('entryGrid')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }, 50);
  }
});
</script>

<template>
  <div class="entry-page">
    <el-steps :active="stage" align-center finish-status="success" class="steps">
      <el-step title="建立检验单" description="选收货单行 + 抽检件数" />
      <el-step title="检验项配置" description="动态勾选 / 自由添加" />
      <el-step title="逐件录入" description="一件一列，实时判定" />
    </el-steps>

    <!-- 同一收货行上一批未闭环的整改：只是提示，不影响本单录入 -->
    <el-alert
      v-if="pendingRectHint"
      class="rect-banner"
      type="warning"
      show-icon
      title="该收货行还有未闭环的整改"
      :description="pendingRectHint"
    />

    <!-- ========== 阶段一 ========== -->
    <el-card v-if="stage === 1" class="card">
      <template #header><span class="card-title">① 建立检验单（选物料 + 设置抽检件数）</span></template>

      <!-- 收货数据同步入口：手动触发从 ERP/OA 拉取收货单，落库后自动生成待检验单 -->
      <div class="sync-panel">
        <span>收货数据由 ERP / OA 同步写入（{{ syncHint }}）；未对接前可在 Cube 后台维护收货单与行。</span>
        <el-button :loading="syncing" @click="onSyncReceipt">同步收货单</el-button>
      </div>

      <!-- RC 快速带入（主入口）：按 RC 查收货单 → 选行带入抬头，未同步单据才用下方表单手填 -->
      <div class="rc-panel">
        <div class="rc-search-bar">
          <el-input
            ref="rcInputRef"
            v-model="rcSearchInput"
            placeholder="扫一扫 / 输入收货单号 RC，如 RC-20260808-001"
            style="width: 100%; max-width: 340px"
            clearable
            @keyup.enter="searchReceipt"
          />
          <el-button type="primary" :loading="rcSearching" @click="searchReceipt">查询收货单</el-button>
          <span class="hint">支持扫码枪：扫完自动回车即查；查到后点「带入建单」，抬头字段自动锁定。</span>
        </div>

        <div v-if="receiptResult" class="rc-result">
          <div class="rc-head">
            <span><b>{{ receiptResult.rcNumber }}</b></span>
            <span>供应商：{{ receiptResult.supplierCode }}<template v-if="receiptResult.supplierName">（{{ receiptResult.supplierName }}）</template></span>
            <span>收货日期：{{ String(receiptResult.receiptDate).replace('T', ' ').slice(0, 16) }}</span>
            <span>实收总数：{{ receiptResult.receivedQty }}</span>
            <span class="rc-status" :class="{ voided: receiptVoided }">{{ receiptVoided ? '已作废' : '待检验' }}</span>
          </div>
          <el-alert
            v-if="receiptVoided"
            title="该收货单已作废（Voided），不能带入建单"
            type="warning"
            :closable="false"
            show-icon
            class="rc-alert"
          />
          <el-table :data="receiptResult.lines" size="small" border class="rc-lines" row-key="rcLineNo">
            <el-table-column prop="rcLineNo" label="行" width="56" align="center" />
            <el-table-column label="料号 / 名称" min-width="180">
              <template #default="{ row }">
                <b>{{ row.itemCode }}</b>
                <div class="std-txt">{{ row.itemName || '—' }}</div>
              </template>
            </el-table-column>
            <el-table-column label="PO / 行 / 序次" min-width="160">
              <template #default="{ row }">{{ receiptLinePoText(row) }}</template>
            </el-table-column>
            <el-table-column prop="orderQty" label="订单数" width="80" align="right" />
            <el-table-column prop="receivedQty" label="实收数" width="80" align="right" />
            <el-table-column prop="inspectCount" label="检验次" width="72" align="center" />
            <el-table-column label="方案" width="86" align="center">
              <template #default="{ row }">
                <span v-if="row.hasFrozenPlan" class="tag-frozen">已冻结</span>
                <span v-else class="std-txt">未冻结</span>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="150" align="center">
              <template #default="{ row }">
                <el-button
                  v-if="!row.hasInspectionOrder && !receiptVoided"
                  type="primary"
                  link
                  @click="selectReceiptLine(row)"
                >带入建单</el-button>
                <span v-else class="std-txt" :class="{ 'cell-fail': row.hasInspectionOrder }">
                  {{ row.hasInspectionOrder ? `已有 ${row.existingOrderNo || '检验单'}` : '已作废' }}
                </span>
              </template>
            </el-table-column>
          </el-table>
        </div>
        <div v-else-if="rcSearched && !rcSearching" class="rc-empty">
          未找到该 RC 的收货单，请确认已同步，或在 Cube 后台维护收货单与行后重试。
        </div>
      </div>

      <el-form :model="store" :rules="formRules" label-width="120px" label-position="right">
        <div v-if="fromReceipt" class="rc-locked">
          <span>
            ✓ 已按收货行带入抬头：RC {{ receiptLookup?.rcNumber }} / 行 {{ receiptLookup?.lines.find((l) => l.rcLineNo === rcLineNo)?.itemCode || '—' }}
            （供应商 {{ receiptLookup?.supplierCode }}），字段已锁定，防止与收货数据脱节。
          </span>
          <el-button text type="primary" size="small" @click="clearReceiptSelection">清除选择</el-button>
        </div>
        <div v-else class="rc-placeholder">
          ↑ 请先按 RC 号查询收货单并点「带入建单」；选中后此处才显示带入的抬头字段（只读）。
        </div>

        <template v-if="fromReceipt">
        <el-row :gutter="16">
          <el-col :xs="24" :sm="8">
            <el-form-item label="物料">
              <el-select
                v-model="itemCode"
                :disabled="fromReceipt"
                filterable
                allow-create
                default-first-option
                placeholder="输入料号 / 名称模糊搜索，或直接输入新料号"
                style="width: 100%"
                @change="onItemCodeChange"
              >
                <el-option
                  v-for="m in itemMasterOptions"
                  :key="m.itemCode"
                  :label="`${m.itemCode} ${m.itemName}`"
                  :value="m.itemCode"
                />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :xs="24" :sm="8">
            <el-form-item label="供应商">
              <el-input v-model="supplierCode" :disabled="fromReceipt" placeholder="选择物料后自动带出，可修改" />
            </el-form-item>
          </el-col>
          <el-col :xs="24" :sm="8">
            <el-form-item label="PO 行 / 序次">
              <el-input v-model="poLine" :disabled="fromReceipt" placeholder="PO / Line / Seq" />
            </el-form-item>
          </el-col>
        </el-row>
        <el-row :gutter="16">
          <el-col :xs="24" :sm="6">
            <el-form-item label="收货单号 RC" prop="rcNumber">
              <el-input v-model="rcNumber" :disabled="fromReceipt" placeholder="必填，如 RC-20260808-001" />
            </el-form-item>
          </el-col>
          <el-col :xs="24" :sm="6">
            <el-form-item label="RC 行号">
              <el-input-number v-model="rcLineNo" :disabled="fromReceipt" :min="1" :max="999" />
            </el-form-item>
          </el-col>
          <el-col :xs="24" :sm="6">
            <el-form-item label="生产批号">
              <!-- 不随带入锁定：ERP 没下发批号时检验员必须能补填，否则同批到货无法跨 RC 追溯 -->
              <el-input v-model="productionBatchNo" maxlength="50" show-word-limit placeholder="选填，如 L20261123A" />
            </el-form-item>
          </el-col>
          <el-col :xs="24" :sm="6">
            <el-form-item label="检验员">
              <span class="operator-name">{{ operatorName }}</span>
              <span class="hint">按登录账号自动留痕</span>
            </el-form-item>
          </el-col>
        </el-row>
        </template>

        <el-divider>抽检件数设置（两种模式，按需切换，≤ {{ MAX }} 件）</el-divider>
        <el-radio-group :model-value="sampleMode" @change="onModeChange">
          <el-radio-button value="Category">分类件数（外观/尺寸/性能 各自设置）</el-radio-button>
          <el-radio-button value="Unified">统一件数（所有类别相同）</el-radio-button>
        </el-radio-group>

        <div v-if="sampleMode === 'Unified'" class="mode-box">
          <span>每类抽检件数</span>
          <el-input-number :model-value="counts.Visual" :min="0" :max="MAX" @change="(v: number) => onCount('Visual', v)" />
          <span class="hint">将同时应用于 外观 / 尺寸 / 性能</span>
        </div>
        <div v-else class="mode-box cat">
          <div class="cat-count"><b>外观</b><el-input-number :model-value="counts.Visual" :min="0" :max="MAX" @change="(v: number) => onCount('Visual', v)" /><span class="hint">默认 5</span></div>
          <div class="cat-count"><b>尺寸</b><el-input-number :model-value="counts.Dimension" :min="0" :max="MAX" @change="(v: number) => onCount('Dimension', v)" /><span class="hint">默认 3</span></div>
          <div class="cat-count"><b>性能</b><el-input-number :model-value="counts.Function" :min="0" :max="MAX" @change="(v: number) => onCount('Function', v)" /><span class="hint">默认 0（不检性能）</span></div>
        </div>
      </el-form>
      <div class="actions">
        <el-button type="primary" :loading="loading" :disabled="!fromReceipt" @click="onGenerate">生成检验单 →</el-button>
        <span v-if="!fromReceipt" class="hint">需先选中一行收货单才能生成检验单</span>
        <span v-else-if="planLoaded && items.length" class="hint">
          已载入默认方案 {{ plan?.planCode }} v{{ plan?.version }}（{{ items.length }} 项，版本按料号锁定，默认勾选，可在下一步增删）
        </span>
      </div>
    </el-card>

    <!-- ========== 阶段二（进入逐件录入后隐藏，点阶段三「重新选择检验项」才回来修改） ========== -->
    <el-card v-if="stage === 2" class="card">
      <template #header>
        <span class="card-title">② 检验项目动态配置</span>
        <el-button text type="primary" @click="onResetAll">重新选择</el-button>
      </template>

      <!-- 外观：件数 0 = 该类不检，配置区折叠成提示（件数在第①步调整） -->
      <template v-if="store.pieceCount('Visual') > 0">
      <div class="sec-label">外观检查 Visual <span class="tag">已选 {{ visualItems.filter((i) => i.selected).length }} 项</span></div>
      <div class="cfg">
        <div class="cfg-tip">从预设库勾选适用项（本物料默认勾选已预载，可增减）；或自由新增。</div>
        <div class="chip-list">
          <div v-for="it in visualItems" :key="it.uid" class="chip-row" :class="{ off: !it.selected }">
            <span class="chip" :class="{ on: it.selected }" @click="onToggle(it.uid)">{{ it.itemName }}</span>
            <span class="std-txt" v-if="it.referenceValue" style="max-width: 220px">{{ it.referenceValue }}</span>
            <el-select
              v-model="it.equipment"
              placeholder="检具（可选，如：放大镜）"
              size="small"
              style="width: 190px"
              clearable
              filterable
              allow-create
              default-first-option
              :disabled="!it.selected"
            >
              <el-option
                v-for="eq in equipChoices"
                :key="eq.value"
                :label="eq.label"
                :value="eq.value"
                :class="eq.cls"
              />
            </el-select>
            <el-input
              v-if="it.isKeyItem"
              v-model="it.basis"
              placeholder="关键项依据（图纸号 / 规范条款）"
              size="small"
              style="width: 220px"
              :disabled="!it.selected"
            />
          </div>
        </div>
        <div class="add-row">
          <el-input v-model="addVisual" placeholder="＋ 自定义外观项，如：Logo 清晰度" style="width: 220px" />
          <el-input v-model="addVisualEquip" placeholder="检具" style="width: 120px" />
          <el-button @click="onAddCustom('Visual')">添加</el-button>
          <el-tooltip content="外箱 / 封箱 / 标签一致 / 混料 / 防潮，共 5 项目视检查，一键带入后可逐项取消" placement="top">
            <el-button plain @click="onAddPackagingTemplate">＋ 包装与标识检查模板</el-button>
          </el-tooltip>
        </div>
      </div>
      </template>
      <div v-else class="cfg-off">外观件数为 0（该类不检）。如需检验外观，请点右上角「重新选择」回第①步把外观件数调到 1 以上。</div>

      <!-- 尺寸 -->
      <template v-if="store.pieceCount('Dimension') > 0">
      <div class="sec-label">
        尺寸 / 测量 Dimensions <span class="tag">已配置 {{ dimensionItems.length }} 项</span>
        <el-button v-if="missingSpecs.length" size="small" type="warning" plain @click="openQuickPanel">
          规格待补 {{ missingSpecs.length }} 项 · 就地补录
        </el-button>
      </div>
      <div class="cfg">
        <div class="cfg-tip">尺寸项随图纸而定、无固定清单 —— 自由添加测量项（名称 / 标准值 / 公差 / 单位 / 检具）。</div>
        <div v-if="missingSpecs.length" class="quick-hint">
          测量模板还要求 <b>{{ missingSpecs.map((m) => m.itemName).join('、') }}</b> 共 {{ missingSpecs.length }} 项，但该料号还没有尺寸规格。点上方「就地补录」查图纸当场录入，保存后自动加入检验项。
        </div>
        <div class="dim-form">
          <el-input v-model="dimForm.name" placeholder="测量项名称，如：孔径 Ø" style="width: 160px" />
          <el-input-number v-model="dimForm.std" :precision="2" label="标准值" />
          <el-select
            v-model="dimTolerance"
            placeholder="常用公差"
            style="width: 110px"
            clearable
            filterable
            allow-create
            default-first-option
            @change="onToleranceChange"
          >
            <el-option v-for="t in DIMENSION_TOLERANCES" :key="t.label" :label="t.label" :value="t.label" />
          </el-select>
          <el-input-number v-model="dimForm.up" :precision="3" label="上偏差 +" />
          <el-input-number v-model="dimForm.lo" :precision="3" label="下偏差 −" />
          <el-input v-model="dimForm.unit" style="width: 70px" />
          <el-select
            v-model="dimForm.equip"
            placeholder="检具"
            style="width: 130px"
            clearable
            filterable
            allow-create
            default-first-option
          >
            <el-option
              v-for="eq in equipChoices"
              :key="eq.value"
              :label="eq.label"
              :value="eq.value"
              :class="eq.cls"
            />
          </el-select>
          <el-button @click="onAddDimension">＋ 添加测量项</el-button>
        </div>
        <div v-if="dimensionItems.length" class="dim-list">
          <div v-for="it in dimensionItems" :key="it.uid" class="dim-row">
            <span class="nm">{{ it.itemName }}</span>
            <span class="std-txt">标准 {{ it.stdValue }} ({{ it.lowerLimit }} ~ {{ it.upperLimit }}) {{ it.unit }}</span>
            <span class="std-txt">检具：{{ it.equipment || '—' }}</span>
            <span class="std-txt" v-if="it.referenceValue">接受标准：{{ it.referenceValue }}</span>
            <el-input
              v-if="it.isKeyItem"
              v-model="it.basis"
              placeholder="关键项依据（图纸号 / 规范条款）"
              size="small"
              style="width: 200px"
            />
            <el-button text type="danger" @click="store.removeItem(it.uid)">✕ 删除</el-button>
          </div>
        </div>
        <div v-else class="empty">尚未添加测量项。</div>
      </div>
      </template>
      <div v-else class="cfg-off">尺寸件数为 0（该类不检）。如需检验尺寸，请点右上角「重新选择」回第①步把尺寸件数调到 1 以上。</div>

      <!-- 性能 -->
      <template v-if="store.pieceCount('Function') > 0">
      <div class="sec-label">性能测试 Function Test <span class="tag">已选 {{ functionItems.filter((i) => i.selected).length }} 项</span></div>
      <div class="cfg">
        <div class="cfg-tip">性能为多选项，按实际测几项勾几项；可自由新增（如记录扭力实测值）。</div>
        <div class="chip-list">
          <div v-for="it in functionItems" :key="it.uid" class="chip-row" :class="{ off: !it.selected }">
            <span class="chip" :class="{ on: it.selected }" @click="onToggle(it.uid)">{{ it.itemName }}</span>
            <span class="std-txt" v-if="it.referenceValue" style="max-width: 220px">{{ it.referenceValue }}</span>
            <el-select
              v-model="it.equipment"
              placeholder="检具（可选，如：扭力扳手）"
              size="small"
              style="width: 190px"
              clearable
              filterable
              allow-create
              default-first-option
              :disabled="!it.selected"
            >
              <el-option
                v-for="eq in equipChoices"
                :key="eq.value"
                :label="eq.label"
                :value="eq.value"
                :class="eq.cls"
              />
            </el-select>
            <el-input
              v-if="it.isKeyItem"
              v-model="it.basis"
              placeholder="关键项依据（图纸号 / 规范条款）"
              size="small"
              style="width: 220px"
              :disabled="!it.selected"
            />
          </div>
        </div>
        <div class="add-row">
          <el-input v-model="addFunction" placeholder="＋ 自定义性能项，如：扭力测试" style="width: 220px" />
          <el-input v-model="addFunctionEquip" placeholder="检具" style="width: 120px" />
          <el-button @click="onAddCustom('Function')">添加</el-button>
        </div>
      </div>
      </template>
      <div v-else class="cfg-off">性能件数为 0（该类不检）。如需检验性能，请点右上角「重新选择」回第①步把性能件数调到 1 以上。</div>

      <div class="actions">
        <el-button type="primary" @click="onBeginEntry">确认并开始录入 →</el-button>
      </div>
    </el-card>

    <!-- ========== 阶段三 ========== -->
    <el-card v-if="stage >= 3" id="entryGrid" class="card">
      <template #header>
        <span class="card-title">③ 逐件竖排录入（一件一列，同屏一次录完）</span>
        <el-button text type="primary" @click="store.backToConfig()">重新选择检验项</el-button>
      </template>

      <div class="entry-guide">
        <span class="guide-title">操作说明</span>
        <span><b>外观 / 性能</b>：点绿色「✓ 合格」切换为红色「✕ 不合格」，再点一次回到合格</span>
        <span><b>尺寸</b>：在「输入实测」框填数值，超差自动标红；不能测量勾选 N/A</span>
        <span>「项目判定」由系统自动计算，无需操作</span>
      </div>

      <!-- 缺规格待补提示（收货预建单按宽松模式跳过缺规格项，Doc/26 P2）：就地补录后自动加入本单 -->
      <div v-if="missingSpecs.length" class="quick-banner">
        <span>
          ⚠ 该料号还有 <b>{{ missingSpecs.length }}</b> 项测量缺规格（收货预建时跳过，暂不参与本单）：
          {{ missingSpecs.map((m) => m.itemName).join('、') }}
        </span>
        <el-button size="small" type="warning" @click="openQuickPanel">就地补录</el-button>
        <span class="hint">查图纸当场录入，保存后自动加入检验项并永久复用</span>
      </div>

      <template v-for="cat in (['Visual', 'Dimension', 'Function'] as Category[])" :key="cat">
        <!-- 件数 0 = 该类不检：整块隐藏（beginEntry 已自动取消该类勾选，双保险） -->
        <div v-if="(cat === 'Visual' ? visualItems : cat === 'Dimension' ? dimensionItems : functionItems).filter((i) => i.selected).length && store.pieceCount(cat) > 0">
          <div class="sec-label">
            {{ cat === 'Visual' ? '外观检查' : cat === 'Dimension' ? '尺寸 / 测量' : '性能测试' }}
            <span class="tag">逐件 {{ store.pieceCount(cat) }} 件</span>
            <span class="op-badge">{{ cat === 'Dimension' ? '输入实测值 / 勾 N/A' : '点按钮切换合格 / 不合格' }}</span>
          </div>
          <div class="grid-scroll">
            <table class="grid">
              <thead>
                <tr class="cat-head">
                  <th class="item-name">检验项目 / 标准</th>
                  <th v-for="p in store.pieceCount(cat)" :key="p" class="piece-col">第 {{ p }} 件</th>
                  <th class="verdict-col">项目判定</th>
                </tr>
              </thead>
              <tbody>
                <tr
                  v-for="it in (cat === 'Visual' ? visualItems : cat === 'Dimension' ? dimensionItems : functionItems).filter((i) => i.selected)"
                  :key="it.uid"
                  :class="{ 'row-fail': store.itemIsFail(it) }"
                >
                  <td class="item-name">
                    {{ it.itemName }}
                    <span v-if="it.isKeyItem" class="key-flag">关键</span>
                    <div class="std-txt" v-if="cat === 'Dimension' && it.upperLimit != null">
                      标准 {{ it.stdValue }} ({{ it.lowerLimit }} ~ {{ it.upperLimit }}) {{ it.unit }}
                    </div>
                    <div class="std-txt" v-if="it.referenceValue">接受标准：{{ it.referenceValue }}</div>
                    <div class="std-txt" v-if="it.basis">依据：{{ it.basis }}</div>
                    <div class="std-txt" v-if="it.equipment">检具：{{ it.equipment }}</div>
                  </td>
                  <td
                    v-for="p in store.pieceCount(cat)"
                    :key="p"
                    :class="{ 'cell-fail': pieceFail(it, p) }"
                  >
                    <template v-if="cat === 'Dimension'">
                      <input
                        class="piece-input"
                        type="number"
                        :value="(store.values[it.uid] || []).find((c) => c.pieceNo === p)?.measureValue ?? ''"
                        placeholder="输入实测"
                        @input="(e: any) => store.setPieceValue(it.uid, p, e.target.value)"
                      />
                      <div class="na-line">
                        <el-checkbox
                          :model-value="(store.values[it.uid] || []).find((c) => c.pieceNo === p)?.isNa"
                          @change="(v: any) => store.setPieceNa(it.uid, p, v)"
                        >N/A</el-checkbox>
                      </div>
                    </template>
                    <template v-else>
                      <button
                        class="piece-toggle"
                        :class="{ ng: (store.values[it.uid] || []).find((c) => c.pieceNo === p)?.passFail === 'Fail' }"
                        @click="store.togglePiece(it.uid, p)"
                      >{{ (store.values[it.uid] || []).find((c) => c.pieceNo === p)?.passFail === 'Fail' ? '✕ 不合格' : '✓ 合格' }}</button>
                      <input
                        v-if="cat === 'Function'"
                        class="piece-ref"
                        type="text"
                        :value="(store.values[it.uid] || []).find((c) => c.pieceNo === p)?.referenceValue"
                        placeholder="选填参考值"
                        @input="(e: any) => store.setPieceReference(it.uid, p, e.target.value)"
                      />
                    </template>
                  </td>
                  <td class="verdict-col" :class="{ 'cell-fail': store.itemIsFail(it) }">
                    {{ store.itemIsFail(it) ? '不合格' : '合格' }}
                  </td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>
      </template>

      <!-- 不合格处理 -->
      <div class="sec-label">不合格处理（逐件级 + 可多图）</div>
      <div v-if="ngEntries.length" class="ng-list">
        <div v-for="(ng, idx) in ngEntries" :key="idx" class="ng-item">
          <div class="ng-title">{{ ng.itemName }} —— 第 {{ ng.pieceNo }} 件 不合格</div>
          <el-select
            v-model="store.defectCodes[ng.uid + '#' + ng.pieceNo]"
            placeholder="缺陷类型（可选，用于不合格归类与统计）"
            clearable
            filterable
            style="max-width: 320px; margin-bottom: 6px"
          >
            <el-option-group v-for="g in defectGroups" :key="g.label" :label="g.label">
              <el-option v-for="d in g.items" :key="d.defectCode" :label="d.defectName" :value="d.defectCode" />
            </el-option-group>
          </el-select>
          <el-input
            v-model="store.defectDescriptions[ng.uid + '#' + ng.pieceNo]"
            type="textarea"
            :rows="2"
            maxlength="500"
            show-word-limit
            placeholder="描述缺陷现象…（提交时随检验单保存）"
            style="max-width: 480px"
          />
          <div class="photos">
            <div v-for="p in (photos[photoKey(ng.itemName, ng.pieceNo)] || [])" :key="p.id" class="thumb">
              <img :src="p.url" :alt="p.fileName" />
              <span class="thumb-tag">{{ photoTypeLabels[p.photoType || 'Defect'] || p.photoType }}</span>
            </div>
            <el-select
              :model-value="photoTypeOf(photoKey(ng.itemName, ng.pieceNo))"
              @update:model-value="(v: string) => (photoTypes[photoKey(ng.itemName, ng.pieceNo)] = v)"
              size="small"
              style="width: 96px"
            >
              <el-option v-for="t in PHOTO_TYPE_OPTIONS" :key="t.value" :label="t.label" :value="t.value" />
            </el-select>
            <label class="photo add" :class="{ disabled: uploadingKey === photoKey(ng.itemName, ng.pieceNo) }">
              {{ uploadingKey === photoKey(ng.itemName, ng.pieceNo) ? '上传中…' : '＋ 上传照片' }}
              <input type="file" accept="image/*" hidden @change="onPhotoSelected(ng.itemName, ng.pieceNo, $event)" />
            </label>
          </div>
        </div>
      </div>
      <div v-else class="empty">当前无不合格项。</div>

      <!-- 整批结论与处置 -->
      <div class="sec-label">整批结论与处置</div>
      <div class="summary">
        <span>整批结论：</span>
        <span class="batch-verdict" :class="batchFail ? 'batch-fail' : 'batch-pass'">
          {{ batchFail ? '不合格' : '合格' }}
        </span>
        <span class="hint">（本地预览；提交后以后端判定为准）</span>
      </div>
      <!-- 处置：提交后进入待审核态，由独立审核端点锁定 -->
      <div v-if="submitted && !reviewed" class="disposition">
        <span>系统判定：</span>
        <span class="batch-verdict" :class="result?.disposition === 'Reject' ? 'batch-fail' : 'batch-pass'">
          {{ result?.disposition === 'Reject' ? '拒收' : '接收' }}
        </span>
        <template v-if="result?.hasKeyItemFail">（含关键项不合格，一票否决）</template>
      </div>
      <div v-if="submitted && !reviewed" class="disposition">
        <span>最终处置：</span>
        <el-select v-model="disposition" style="width: 220px" @change="onDispositionChange">
          <el-option v-if="result?.disposition === 'Reject'" label="拒收 Reject" value="reject" />
          <el-option v-if="result?.disposition === 'Reject'" label="让步接收 Concession" value="deviation" />
          <el-option v-if="result?.disposition === 'Accept'" label="确认接收 Accept" value="accept" />
        </el-select>
        <el-input v-if="disposition !== 'accept'" v-model="approver"
          :placeholder="disposition === 'deviation' ? '批准人（让步接收必填）' : '批准人（拒收建议填写）'"
          style="width: 220px" />
        <el-input v-model="remark" placeholder="审核备注（可选）" style="width: 240px" />
      </div>

      <!-- 让步边界：让步接收时「怎么管」的书面约定（C-5），范围必填 -->
      <div v-if="submitted && !reviewed && disposition === 'deviation'" class="concession-box">
        <div class="concession-title">让步边界（让步接收必填，写清「怎么管」）</div>
        <div class="concession-row">
          <span class="concession-label required">让步范围</span>
          <el-input v-model="concessionScope" placeholder="订单号 / 数量，如 PO-8801 共 120 件" maxlength="200" style="width: 320px" />
        </div>
        <div class="concession-row">
          <span class="concession-label">额外验证</span>
          <el-input v-model="extraVerification" placeholder="如：全检外观 / 加做 500V 耐压（可选）" maxlength="200" style="width: 320px" />
        </div>
        <div class="concession-row">
          <el-checkbox v-model="isolationRequired">让步件需隔离标识（防止与合格品混放误发）</el-checkbox>
          <el-checkbox v-model="supplierActionRequired">要求供应商整改</el-checkbox>
        </div>
      </div>

      <div class="actions">
        <el-button v-if="!submitted && !drafted" type="primary" :loading="submitting" @click="onSubmit">
          提交检验单（生成判定，待审核）
        </el-button>
        <el-button v-if="!submitted && !drafted && continuingOrderId == null" :loading="drafting" @click="onSaveDraft">存草稿（不判定）</el-button>
        <el-button v-else-if="submitted && !reviewed" type="success" :loading="reviewing" :disabled="!canReview" @click="store.review()">
          提交审核（锁定处置）
        </el-button>
        <span v-if="submitted && !reviewed && !canReview" class="hint">当前账号无审核权限，请交由主管 / QE 审核</span>
        <span v-else-if="submitted && !reviewed" class="hint">审核后将按所选处置锁定，不可再改（反向调整须走复检）</span>
        <span v-if="drafted && !submitted" class="locked-banner">
          ✓ 草稿已保存：{{ draftResult?.orderNo }}（未完成单据可在「检验查询」页继续录入）
          <el-button text type="primary" size="small" @click="goDraftList">去检验查询</el-button>
        </span>
        <span v-if="reviewed" class="locked-banner">
          ✓ 已处置并锁定：{{ reviewResult?.disposition }}
          <template v-if="reviewResult?.approver">（批准人：{{ reviewResult?.approver }}）</template>
          <template v-if="reviewResult?.concessionScope">（让步范围：{{ reviewResult?.concessionScope }}）</template>
          <template v-if="reviewResult?.isolationRequired">（需隔离标识）</template>
          <template v-if="reviewResult?.supplierActionRequired">（要求供应商整改）</template>
        </span>
      </div>

      <!-- 缺陷照片上传（提交后逐件级，可多张；关联 检验项 + 第几件） -->
      <div v-if="submitted" class="sec-label">缺陷照片上传（逐件级，可多张）</div>
      <div v-if="submitted" class="photo-upload-zone">
        <div v-for="(ng, idx) in ngEntries" :key="idx" class="ng-photo">
          <div class="ng-title">{{ ng.itemName }} —— 第 {{ ng.pieceNo }} 件</div>
          <div class="photos">
            <div v-for="p in (photos[photoKey(ng.itemName, ng.pieceNo)] || [])" :key="p.id" class="thumb">
              <img :src="p.url" :alt="p.fileName" />
              <span class="thumb-tag">{{ photoTypeLabels[p.photoType || 'Defect'] || p.photoType }}</span>
            </div>
            <el-select
              :model-value="photoTypeOf(photoKey(ng.itemName, ng.pieceNo))"
              @update:model-value="(v: string) => (photoTypes[photoKey(ng.itemName, ng.pieceNo)] = v)"
              size="small"
              style="width: 96px"
            >
              <el-option v-for="t in PHOTO_TYPE_OPTIONS" :key="t.value" :label="t.label" :value="t.value" />
            </el-select>
            <label class="photo add" :class="{ disabled: uploadingKey === photoKey(ng.itemName, ng.pieceNo) }">
              {{ uploadingKey === photoKey(ng.itemName, ng.pieceNo) ? '上传中…' : '＋ 上传' }}
              <input type="file" accept="image/*" hidden @change="onPhotoSelected(ng.itemName, ng.pieceNo, $event)" />
            </label>
          </div>
        </div>
        <div v-if="!ngEntries.length" class="empty">当前无不合格项，无需上传缺陷照片。</div>
      </div>
    </el-card>

    <!-- 缺规格就地补录面板（Doc/26 P2）：现场查图纸、当场录入、当天检验完；保存后永久复用 -->
    <el-dialog
      v-model="quickVisible"
      title="补录尺寸规格（查图纸录入，保存后永久复用）"
      width="880px"
      :close-on-click-modal="false"
    >
      <div class="quick-tip">
        以下测量项按测量模板要求检验，但该料号还没有尺寸规格。按图纸填标准值与公差，保存后落规格库：本次检验立即生效，下次检同料号零录入。
      </div>
      <div class="quick-family">
        <span>归入规格族：</span>
        <el-select
          v-model="quickFamilyId"
          placeholder="（选择后决定测量模板来源，选一次永久记住）"
          style="width: 360px"
          clearable
          filterable
        >
          <el-option
            v-for="f in specFamilies"
            :key="f.id"
            :value="f.id"
            :label="f.familyCode + (f.familyName ? ' · ' + f.familyName : '') + (f.dimensionPlanTitle ? '（' + f.dimensionPlanTitle + '）' : '')"
          />
        </el-select>
        <span class="hint">料号当前规格族：{{ specFamilyId ? '#' + specFamilyId : '未归属' }}</span>
      </div>
      <table class="quick-table">
        <thead>
          <tr><th>测量项</th><th>标准值</th><th>常用公差</th><th>上偏差 +</th><th>下偏差 −</th><th>单位</th><th>检具</th></tr>
        </thead>
        <tbody>
          <tr v-for="r in quickRows" :key="r.inspectItemCode">
            <td class="nm">{{ r.itemName }}</td>
            <td><el-input-number v-model="r.std" :precision="3" :controls="false" style="width: 110px" @change="() => onQuickStdChange(r)" /></td>
            <td>
              <el-select
                v-model="r.tolerance"
                placeholder="公差"
                style="width: 130px"
                clearable
                filterable
                allow-create
                default-first-option
                @change="() => onQuickToleranceChange(r)"
              >
                <el-option v-for="t in DIMENSION_TOLERANCES" :key="t.label" :label="t.label" :value="t.label" />
              </el-select>
            </td>
            <td><el-input-number v-model="r.up" :precision="3" :controls="false" style="width: 90px" /></td>
            <td><el-input-number v-model="r.lo" :precision="3" :controls="false" style="width: 90px" /></td>
            <td><el-input v-model="r.unit" style="width: 60px" /></td>
            <td>
              <el-select v-model="r.equip" placeholder="检具" style="width: 130px" clearable filterable allow-create default-first-option>
                <el-option
                  v-for="eq in equipChoices"
                  :key="eq.value"
                  :label="eq.label"
                  :value="eq.value"
                  :class="eq.cls"
                />
              </el-select>
            </td>
          </tr>
        </tbody>
      </table>

      <el-collapse v-if="familyRefs.length" class="quick-ref">
        <el-collapse-item :title="'同规格族其他料号的规格（' + familyRefs.length + ' 行，同系列图纸相近，作参照不作默认）'">
          <table class="ref-table">
            <thead>
              <tr><th>测量项</th><th>料号</th><th>标准值</th><th>范围</th><th>单位</th><th>检具</th></tr>
            </thead>
            <tbody>
              <tr v-for="(row, i) in familyRefs" :key="i">
                <td>{{ row.inspectItemName }}</td>
                <td>{{ row.itemCode }} {{ row.itemName }}</td>
                <td>{{ row.stdValue }}</td>
                <td>{{ row.lowerLimit }} ~ {{ row.upperLimit }}</td>
                <td>{{ row.unit || '—' }}</td>
                <td>{{ row.equipment || '—' }}</td>
              </tr>
            </tbody>
          </table>
        </el-collapse-item>
      </el-collapse>

      <template #footer>
        <el-button @click="quickVisible = false">取消</el-button>
        <el-button type="primary" :loading="quickSaving" @click="onSaveQuickSpecs">保存并用于本次检验</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
/* 缺规格就地补录（Doc/26 P2） */
.quick-hint {
  margin: 8px 0;
  padding: 8px 12px;
  background: #fffbeb;
  border: 1px solid #fde68a;
  border-radius: 6px;
  font-size: 13px;
  color: #92400e;
}
/* 量具台账下拉徽标（Doc/27）：过期红、临期黄；正常/未登记不加色 */
.gauge-expired {
  color: var(--el-color-danger);
}
.gauge-expiring {
  color: var(--el-color-warning);
}
.quick-banner {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  margin: 0 0 12px;
  padding: 8px 12px;
  background: #fffbeb;
  border: 1px solid #fde68a;
  border-radius: 6px;
  font-size: 13px;
  color: #92400e;
}
.quick-tip {
  font-size: 13px;
  color: #6b7280;
  margin-bottom: 10px;
}
.quick-family {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
  font-size: 13px;
}
.quick-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 13px;
}
.quick-table th,
.quick-table td {
  padding: 6px 8px;
  border-bottom: 1px solid #f1f5f9;
  text-align: left;
}
.quick-table th {
  color: #6b7280;
  font-weight: 500;
  background: #fafbfc;
}
.quick-table td.nm {
  font-weight: 600;
  color: #1f2937;
  white-space: nowrap;
}
.quick-ref {
  margin-top: 12px;
}
.ref-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 12px;
}
.ref-table th,
.ref-table td {
  padding: 4px 8px;
  border-bottom: 1px solid #f1f5f9;
  text-align: left;
}
.ref-table th {
  color: #6b7280;
  font-weight: 500;
  background: #fafbfc;
}
.entry-page {
  max-width: 1200px;
  margin: 0 auto;
}
.steps {
  margin-bottom: 16px;
  background: #fff;
  padding: 16px;
  border-radius: 10px;
}
.card {
  margin-bottom: 16px;
}
.rect-banner {
  margin-bottom: 14px;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.card :deep(.el-card__header) {
  display: flex;
  justify-content: space-between;
  align-items: center;
}
.hint {
  color: #ba7517;
  font-size: 12px;
  margin-left: 8px;
}
/* 收货数据同步入口：ERP/OA 拉取接口待对接 */
.sync-panel {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  border: 1px solid #dbe7f6;
  background: #f7faff;
  border-radius: 8px;
  padding: 10px 12px;
  margin-bottom: 16px;
  font-size: 12px;
  color: #374151;
}
/* RC 快速带入：按 RC 查收货单 → 选行带入抬头（录入页主入口） */
.rc-panel {
  border: 1px solid #dbe7f6;
  background: #fbfdff;
  border-radius: 8px;
  padding: 12px;
  margin-bottom: 16px;
}
.rc-search-bar {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
}
.rc-result {
  margin-top: 12px;
}
.rc-head {
  display: flex;
  gap: 16px;
  flex-wrap: wrap;
  align-items: center;
  font-size: 12px;
  color: #374151;
  background: #eef4fb;
  border-radius: 6px;
  padding: 8px 10px;
  margin-bottom: 8px;
}
.rc-status {
  color: #1d9e75;
  font-weight: 600;
}
.rc-status.voided {
  color: #e24b4a;
}
.rc-alert {
  margin-bottom: 8px;
}
.rc-lines {
  font-size: 12px;
}
.tag-frozen {
  font-size: 11px;
  color: #185fa5;
  background: #e7f0fb;
  padding: 2px 6px;
  border-radius: 8px;
}
.rc-empty {
  margin-top: 10px;
  font-size: 12px;
  color: #ba7517;
}
.rc-placeholder {
  border: 1px dashed #c9dcf3;
  background: #fbfdff;
  color: #6b7280;
  border-radius: 6px;
  padding: 12px 14px;
  margin-bottom: 12px;
  font-size: 12px;
}
.rc-locked {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  font-size: 12px;
  color: #185fa5;
  background: #eef4fb;
  border: 1px solid #c9dcf3;
  border-radius: 6px;
  padding: 8px 10px;
  margin-bottom: 12px;
}
/* 检验员只读展示：不再是输入框，视觉上弱化为文本，避免被误认为是可填项 */
.operator-name {
  font-weight: 600;
}
.mode-box {
  margin-top: 12px;
  display: flex;
  align-items: center;
  gap: 12px;
}
.mode-box.cat {
  gap: 24px;
}
.cat-count {
  display: flex;
  align-items: center;
  gap: 6px;
  background: #eef2f7;
  padding: 6px 12px;
  border-radius: 8px;
}
.actions {
  margin-top: 16px;
  display: flex;
  align-items: center;
  gap: 10px;
}
/* 阶段三操作说明：把「点按钮」与「输数值」两类动作显式区分，避免用户对着淡色控件猜 */
.entry-guide {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px 18px;
  background: #eef4fb;
  border: 1px solid #c9dcf3;
  border-radius: 8px;
  padding: 10px 12px;
  margin-bottom: 14px;
  font-size: 12px;
  color: #374151;
}
.entry-guide .guide-title {
  background: #185fa5;
  color: #fff;
  font-weight: 600;
  padding: 3px 10px;
  border-radius: 10px;
}
.entry-guide b {
  color: #185fa5;
}
.sec-label {
  font-weight: 600;
  font-size: 14px;
  margin: 18px 0 6px;
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}
.sec-label .tag {
  font-size: 11px;
  font-weight: 400;
  color: #6b7280;
  background: #eef2f7;
  padding: 2px 8px;
  border-radius: 10px;
}
.sec-label .op-badge {
  font-size: 11px;
  font-weight: 400;
  color: #185fa5;
  background: #e7f0fb;
  border: 1px solid #c9dcf3;
  padding: 2px 8px;
  border-radius: 10px;
}
.cfg {
  border: 1px dashed #e3e6eb;
  border-radius: 8px;
  padding: 10px;
  background: #fcfcfd;
}
/* 件数 0（该类不检）时的折叠提示条：占位说明去哪开启，避免「已选 N 项却不检」的困惑 */
.cfg-off {
  margin-bottom: 12px;
  padding: 10px 12px;
  border: 1px dashed #d3d7de;
  border-radius: 8px;
  background: #fafbfc;
  color: #6b7280;
  font-size: 12px;
}
.cfg-tip {
  font-size: 12px;
  color: #6b7280;
  margin-bottom: 8px;
}
.chips {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}
.chip {
  border: 1px solid #e3e6eb;
  background: #fff;
  border-radius: 16px;
  padding: 4px 12px;
  font-size: 12px;
  cursor: pointer;
  user-select: none;
  color: #1f2329;
}
.chip.on {
  background: #185fa5;
  border-color: #185fa5;
  color: #fff;
}
.chip-eq {
  font-style: normal;
  opacity: 0.7;
  margin-left: 4px;
}
/* 预设项：点选标签 + 检具输入框（每项一行，未选中时淡显） */
.chip-list {
  display: flex;
  flex-direction: column;
  gap: 6px;
}
.chip-row {
  display: flex;
  align-items: center;
  gap: 10px;
}
.chip-row .chip {
  min-width: 96px;
  text-align: center;
}
.chip-row.off {
  opacity: 0.55;
}
.add-row {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  align-items: center;
  margin-top: 10px;
  padding-top: 10px;
  border-top: 1px dashed #e3e6eb;
}
.dim-form {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  align-items: center;
}
.dim-list {
  margin-top: 8px;
  display: flex;
  flex-direction: column;
  gap: 6px;
}
.dim-row {
  display: flex;
  gap: 10px;
  align-items: center;
  background: #fff;
  border: 1px solid #e3e6eb;
  border-radius: 8px;
  padding: 6px 10px;
  flex-wrap: wrap;
}
.dim-row .nm {
  flex: 1;
  min-width: 120px;
  font-weight: 600;
}
.std-txt {
  font-size: 11px;
  color: #6b7280;
}
/* 关键项标记：尺寸网格里项目名后的红色小徽标，配合下方「依据：」一起读 */
.key-flag {
  display: inline-block;
  margin-left: 4px;
  padding: 0 4px;
  font-size: 10px;
  line-height: 14px;
  color: #e24b4a;
  border: 1px solid #e24b4a;
  border-radius: 3px;
  vertical-align: middle;
}
.empty {
  color: #6b7280;
  font-size: 12px;
  padding: 8px 0;
}
.grid-scroll {
  overflow: auto;
  border: 1px solid #e3e6eb;
  border-radius: 10px;
  background: #fff;
  margin-top: 8px;
}
.grid {
  border-collapse: collapse;
  min-width: 100%;
}
.grid th,
.grid td {
  border: 1px solid #e3e6eb;
  padding: 6px 8px;
  text-align: center;
  white-space: nowrap;
}
.grid thead th {
  background: #eef2f7;
  font-weight: 600;
}
.cat-head {
  background: #e7eefb !important;
}
.item-name {
  text-align: left;
  white-space: normal;
  min-width: 150px;
  max-width: 220px;
  background: #fbfcfe;
}
.piece-col {
  min-width: 92px;
}
.verdict-col {
  background: #eef2f7;
  min-width: 80px;
  font-weight: 600;
}
.cell-fail {
  color: #e24b4a;
  font-weight: 600;
  background: #fdeaea;
}
.cell-na {
  color: #6b7280;
}
.row-fail {
  background: #fff6f6;
}
.row-fail td {
  border-color: #f3c9c9;
}
/* 合格态用绿底 + 白字做成明显可点的状态按钮；不合格态红底。hover 加圈提示可交互 */
.piece-toggle {
  border: 1px solid #1d9e75;
  border-radius: 6px;
  padding: 6px 8px;
  font-size: 12px;
  font-weight: 600;
  background: #1d9e75;
  color: #fff;
  cursor: pointer;
  min-width: 78px;
  transition: box-shadow .15s, filter .15s;
}
.piece-toggle:hover {
  filter: brightness(1.05);
  box-shadow: 0 0 0 3px rgba(29, 158, 117, .2);
}
.piece-toggle.ng {
  background: #e24b4a;
  border-color: #e24b4a;
  color: #fff;
  font-weight: 600;
}
.piece-toggle.ng:hover {
  filter: brightness(1.05);
  box-shadow: 0 0 0 3px rgba(226, 75, 74, .2);
}
/* 实测框：加深边框与 placeholder、加 focus 高亮，和只读的「项目判定」列明显区分 */
.piece-input {
  border: 1px solid #9fb4cc;
  border-radius: 6px;
  padding: 6px 8px;
  width: 88px;
  font-size: 12px;
  text-align: center;
  background: #fff;
  color: #1f2329;
}
.piece-input::placeholder {
  color: #6b7b90;
  font-weight: 600;
}
.piece-input:focus {
  outline: none;
  border-color: #185fa5;
  box-shadow: 0 0 0 3px rgba(24, 95, 165, .15);
}
.piece-ref {
  width: 88px;
  font-size: 11px;
  margin-top: 4px;
  border: 1px solid #b6c4d6;
  border-radius: 4px;
  padding: 4px 6px;
  background: #fff;
}
.piece-ref::placeholder {
  color: #6b7b90;
}
.piece-ref:focus {
  outline: none;
  border-color: #185fa5;
  box-shadow: 0 0 0 3px rgba(24, 95, 165, .15);
}
.na-line {
  margin-top: 4px;
  font-size: 11px;
}
.ng-list {
  margin-top: 10px;
}
.ng-item {
  border: 1px solid #e3e6eb;
  border-radius: 8px;
  padding: 10px;
  margin-bottom: 8px;
  background: #fff;
}
.ng-title {
  font-weight: 600;
  color: #e24b4a;
}
.photos {
  display: flex;
  gap: 6px;
  margin-top: 6px;
  flex-wrap: wrap;
}
.photo {
  border: 1px solid #e3e6eb;
  border-radius: 6px;
  width: 56px;
  height: 56px;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #6b7280;
  font-size: 11px;
  cursor: pointer;
  background: #eef2f7;
}
/* 上传占位：宽度随文字自适应、单行不折（复用 .photo 会继承 56px 固定宽，文字被挤成竖排难看） */
.photo.add {
  width: auto;
  padding: 0 14px;
  white-space: nowrap;
  border-style: dashed;
  color: #409eff;
  background: #f0f7ff;
}
.photo.add.disabled {
  opacity: 0.6;
  cursor: not-allowed;
}
.concession-box {
  margin-top: 10px;
  padding: 10px 12px;
  border: 1px dashed #e6a23c;
  border-radius: 8px;
  background: #fdf6ec;
}
.concession-title {
  font-weight: 600;
  color: #b88230;
  margin-bottom: 6px;
}
.concession-row {
  display: flex;
  align-items: center;
  gap: 12px;
  flex-wrap: wrap;
  margin-bottom: 6px;
}
.concession-label {
  width: 68px;
  font-size: 12px;
  color: #6b7280;
}
.concession-label.required::after {
  content: ' *';
  color: #e24b4a;
}
.photo-upload-zone { margin-top: 12px; }
.ng-photo {
  border: 1px solid #e3e6eb;
  border-radius: 8px;
  padding: 10px;
  margin-bottom: 8px;
  background: #fff;
}
.ng-photo .ng-title {
  font-weight: 600;
  color: #e24b4a;
  margin-bottom: 6px;
}
.thumb {
  position: relative;
  width: 56px;
  height: 56px;
  border-radius: 6px;
  overflow: hidden;
  border: 1px solid #e3e6eb;
}
/* 类型角标：贴在图左下角，缩略图尺寸小故用极简底色，只为区分「这张是包装还是坏件」 */
.thumb-tag {
  position: absolute;
  left: 0;
  bottom: 0;
  padding: 0 4px;
  font-size: 10px;
  line-height: 14px;
  color: #fff;
  background: rgba(24, 95, 165, .82);
  border-top-right-radius: 4px;
}
.thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}
.photo.add.disabled {
  opacity: 0.6;
  pointer-events: none;
}
.summary {
  display: flex;
  gap: 14px;
  flex-wrap: wrap;
  align-items: center;
}
.batch-verdict {
  font-size: 16px;
  font-weight: 600;
  padding: 6px 14px;
  border-radius: 8px;
}
.batch-pass {
  color: #1d9e75;
  background: #e6f6ef;
}
.batch-fail {
  color: #e24b4a;
  background: #fdeaea;
}
.disposition {
  display: flex;
  gap: 10px;
  align-items: center;
  flex-wrap: wrap;
  margin-top: 10px;
}
.locked-banner {
  background: #fff4e5;
  border: 1px solid #f3c98a;
  color: #ba7517;
  padding: 8px 12px;
  border-radius: 8px;
  font-size: 12px;
}

/* ---------- 窄屏（平板 / 手机 + 扫码枪现场）适配 ----------
   现场常见「拿手持终端扫码后对着屏幕点录入」，宽度只有 360~768px：
   表单行靠 el-col 的 xs=24 自动堆叠，这里补表格与操作区的可读性与点击尺寸。 */
@media (max-width: 900px) {
  .entry-page {
    padding: 0 8px;
  }
  .steps {
    padding: 8px;
  }
  .steps :deep(.el-step__description) {
    display: none;
  }
  .card :deep(.el-card__header) {
    flex-wrap: wrap;
    gap: 6px;
  }
  .rc-search-bar,
  .add-row,
  .dim-form,
  .mode-box,
  .disposition {
    flex-wrap: wrap;
    gap: 8px;
  }
  /* 扫码枪场景点击精度差：上传/操作按钮加大到 44px 以上的可点高度 */
  .photo.add {
    width: 64px;
    height: 64px;
  }
  .thumb {
    width: 64px;
    height: 64px;
  }
  /* 表格横向滚动交给 .grid-scroll，这里只保证首列项目名不被压扁 */
  .grid .item-name {
    min-width: 140px;
  }
}
</style>
