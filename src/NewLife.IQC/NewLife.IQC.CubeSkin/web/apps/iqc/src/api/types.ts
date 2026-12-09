/**
 * IQC 运维页接口结构。
 *
 * 后端返回字段名按 ASP.NET Core 默认 camelCase 序列化，页面直接用 data.xxx 访问。
 * 这里按实际响应逐条登记，避免各页面里散落的 ref<any> —— 后端改名时 TypeScript 能直接指出断点。
 */

/** 统一响应体，code === 0 为成功 */
export interface ApiResult<T = unknown> {
  code: number;
  message?: string;
  data?: T;
}

/** 各运维页共用的权限探测结果 */
export interface Capability {
  canWrite: boolean;
  canDelete: boolean;
  operatorName?: string;
}

// ---------------------------------------------------------------- 主数据拉取

/** GET /api/Basics/DataPull/Status */
export interface SyncStatus {
  receiptSyncEnabled: boolean;
  receiptSyncConfigured: boolean;
  receiptLastSyncTime?: string | null;
  receiptLastSummary?: string | null;
  masterDataPullEnabled: boolean;
  masterDataPullConfigured: boolean;
  supplierLastSyncTime?: string | null;
  supplierLastSummary?: string | null;
  itemMasterLastSyncTime?: string | null;
  itemMasterLastSummary?: string | null;
}

/** 拉取类动作的共同统计摘要（不同链路字段略有差异，额外字段由 describeResult 展开） */
export interface PullResult {
  success?: boolean;
  message?: string;
  target?: string;
  fetched?: number;
  created?: number;
  duplicated?: number;
  failed?: number;
  inserted?: number;
  updated?: number;
  skipped?: number;
  [key: string]: unknown;
}

// ---------------------------------------------------------------- 方案绑定

export interface SlotBinding {
  planId: number;
  planLabel?: string;
  planStatus?: string;
  planAvailable: boolean;
}

export interface PlanOption {
  id: number;
  planCode: string;
  category: string;
  version: number;
  status: string;
  statusText: string;
  available: boolean;
  enable: boolean;
  bindingCount: number;
  publisher?: string;
  updateTime: string;
}

export interface ItemBinding {
  itemCode: string;
  itemName?: string;
  categoryId: number;
  categoryName?: string;
  visual: SlotBinding;
  function: SlotBinding;
  dimension: SlotBinding;
  enable: boolean;
}

export interface CategoryBinding {
  id: number;
  name: string;
  visual: SlotBinding;
  dimension: SlotBinding;
  function: SlotBinding;
}

export interface PlanBindingBoard {
  plans: PlanOption[];
  /** 料号绑定现状：只含当前页（服务端分页，2026-12-09 起）。 */
  items: ItemBinding[];
  categories: CategoryBinding[];
  serverTime?: string;
  /** 符合条件的料号总数（分页器用）。 */
  totalCount: number;
  pageIndex: number;
  pageSize: number;
}

export interface PlanBindingResult {
  message?: string;
  changed: number;
}

export interface RebindRequest {
  fromPlanId: number;
  toPlanId: number;
}

// ---------------------------------------------------------------- 尺寸规格

export interface DimensionSpecSource {
  itemCode: string;
  itemName?: string;
  specCount: number;
  dimensionPlanTitle?: string;
}

/** 复制源料号的远程搜索结果（2026-12-09：输入才查，最多 50 条）。 */
export interface DimensionSpecSourcePage {
  items: DimensionSpecSource[];
  /** 命中总数（不是数组长度）。 */
  total: number;
}

export interface DimensionSpecSourceRow {
  inspectItemCode: string;
  itemName?: string;
  stdValue: number;
  upperLimit: number;
  lowerLimit: number;
  unit?: string;
  enable: boolean;
}

export interface DimensionSpecCopyRequest {
  sourceItemCode: string;
  targetItemCodes: string;
  inspectItemCodes: string[];
  strategy: 'Overwrite' | 'Skip' | 'Error' | string;
  copyDimensionPlan: boolean;
}

export interface DimensionSpecStats {
  withCategory: number;
  enabledItems: number;
  incompleteItems: number;
}

export interface DimensionSpecImportError {
  rowNo: number;
  itemCode?: string;
  inspectItemCode?: string;
  message: string;
}

export interface DimensionSpecImportResult {
  success: boolean;
  totalRows: number;
  inserted: number;
  updated: number;
  message: string;
  errors: DimensionSpecImportError[];
}

// ---------------------------------------------------------------- 产品分类与料号维护（Doc/13 v2.0）

/** 产品分类列表行 */
export interface ItemCategoryRow {
  id: number;
  name: string;
  defaultVisualPlanId: number;
  defaultDimensionPlanId: number;
  defaultFunctionPlanId: number;
  visualPlanTitle?: string;
  dimensionPlanTitle?: string;
  functionPlanTitle?: string;
  remark?: string;
  enable: boolean;
  sortCode: number;
  itemCount: number;
}

/** 只列「已发布 + 启用」的模板选项 */
export interface PlanChoice {
  id: number;
  planCode: string;
  category: 'Visual' | 'Dimension' | 'Function' | string;
  version: number;
  title?: string;
}

/**
 * 方案下拉选择器（components/PlanSelect.vue）能接受的最小结构。
 * `PlanChoice`（页面初始化数据）与 `PlanOption`（方案绑定看板）都满足它，
 * 因此一个组件可以同时服务两类页面，不用各自再包一层映射。
 */
export interface PlanOptionLike {
  id: number;
  planCode: string;
  version: number;
  category?: string;
  status?: string;
  statusText?: string;
  /** 是否可被新绑定（已发布 + 启用）；方案绑定看板会给，页面初始化数据不给。 */
  available?: boolean;
}

export interface ItemCategoryBoard {
  categories: ItemCategoryRow[];
  plans: PlanChoice[];
  canWrite: boolean;
  canBindPlans: boolean;
}

export interface ItemCategorySaveRequest {
  id?: number;
  name: string;
  remark?: string;
  enable?: boolean;
  sortCode?: number;
}

export interface ItemCategoryPlanRequest {
  id: number;
  visualPlanId: number;
  dimensionPlanId: number;
  functionPlanId: number;
}

export interface ItemMasterRow {
  id: number;
  itemCode: string;
  itemName?: string;
  specification?: string;
  unit?: string;
  defaultSupplierCode?: string;
  /** LN 物料组编码：ERP/OA 同步下发、页面只读展示（不可手工修改）。 */
  itemGroup?: string;
  categoryId: number;
  categoryName?: string;
  defaultVisualPlanId: number;
  defaultDimensionPlanId: number;
  defaultFunctionPlanId: number;
  /** 已解析的模板标题（料号例外 → 分类默认；冻结版本照样有标题，指向已删方案时为「方案#id」）。 */
  visualPlanTitle?: string;
  dimensionPlanTitle?: string;
  functionPlanTitle?: string;
  enable: boolean;
}

export interface ItemMasterBoard {
  /** 料号：只含当前页（服务端分页，2026-12-09 起）。 */
  items: ItemMasterRow[];
  categories: Array<{ id: number; name: string }>;
  plans: PlanChoice[];
  canBindPlans: boolean;
  /** 符合条件的料号总数（分页器用）。 */
  totalCount: number;
  pageIndex: number;
  pageSize: number;
  /** 未分类料号数（全量口径，不是当页）。 */
  uncategorizedCount: number;
  /** 缺外观模板的料号数（全量口径，不是当页）。 */
  missingVisualCount: number;
}

export interface ItemMasterSaveRequest {
  id?: number;
  itemCode: string;
  itemName?: string;
  specification?: string;
  unit?: string;
  defaultSupplierCode?: string;
  categoryId: number;
  enable?: boolean;
}

export interface ItemPlanBindingRequest {
  itemCode: string;
  category: string;
  planId: number;
}
