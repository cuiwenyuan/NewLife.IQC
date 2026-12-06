/**
 * IQC 运维页接口结构。
 *
 * 后端返回字段名按 ASP.NET Core 默认 camelCase 序列化，页面直接用 data.xxx 访问。
 * 这里按实际响应逐条登记，避免四个页面里散落的 ref<any> —— 后端改名时 TypeScript 能直接指出断点。
 */

/** 统一响应体，code === 0 为成功 */
export interface ApiResult<T = unknown> {
  code: number;
  message?: string;
  data?: T;
}

/** 四个运维页共用的权限探测结果 */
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

// ---------------------------------------------------------------- 重算归族

/** POST /api/Basics/FamilyRecalc/Recalc */
export interface FamilyRecalcResult {
  pending: number;
  mapped: number;
  noMap: number;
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
  productFamilyId: number;
  specFamilyId: number;
  visual: SlotBinding;
  function: SlotBinding;
  dimension: SlotBinding;
  enable: boolean;
}

export interface FamilyBinding {
  id: number;
  familyCode: string;
  familyName?: string;
  familyType: 'Product' | 'Spec' | string;
  visual: SlotBinding;
  function: SlotBinding;
  dimension: SlotBinding;
}

export interface PlanBindingBoard {
  plans: PlanOption[];
  items: ItemBinding[];
  productFamilies: FamilyBinding[];
  specFamilies: FamilyBinding[];
  serverTime?: string;
}

export interface PlanBindingResult {
  message?: string;
  changed: number;
}

export interface RebindRequest {
  fromPlanId: number;
  toPlanId: number;
}

export interface BindFamilyDefaultRequest {
  familyType: string;
  familyId: number;
  category: string;
  planId: number;
}

// ---------------------------------------------------------------- 尺寸规格

export interface DimensionSpecSource {
  itemCode: string;
  itemName?: string;
  specCount: number;
  dimensionPlanTitle?: string;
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
  withSpecFamily: number;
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
