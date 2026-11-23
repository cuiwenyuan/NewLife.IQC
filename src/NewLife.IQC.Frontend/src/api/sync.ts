import http from './http';

/** 收货单拉取同步结果（POST /api/sync/receipts）。 */
export interface ReceiptSyncResult {
  success: boolean;
  source?: string | null;
  since?: string | null;
  lastSyncTime?: string | null;
  fetched: number;
  created: number;
  duplicated: number;
  failed: number;
  orderNos: string[];
  failures: { key?: string | null; message?: string | null }[];
  elapsedMs: number;
  message: string;
}

/** 拉取同步状态（GET /api/sync/status）。 */
export interface SyncStatus {
  receiptSyncEnabled: boolean;
  receiptSyncConfigured: boolean;
  receiptLastSyncTime?: string | null;
  receiptLastSummary?: string | null;
  /** 主数据（供应商/物料）拉取：当前无对应界面入口，运维排障时可用 status 查看水位。 */
  masterDataPullEnabled?: boolean;
  masterDataPullConfigured?: boolean;
  supplierLastSyncTime?: string | null;
  supplierLastSummary?: string | null;
  itemMasterLastSyncTime?: string | null;
  itemMasterLastSummary?: string | null;
}

/**
 * 手动拉取 ERP/OA 收货单并生成检验单。
 * @param since 可选起点（补拉历史），为空按服务端水位增量。
 */
export async function pullReceipts(since?: string): Promise<ReceiptSyncResult> {
  const resp = await http.post<ReceiptSyncResult>('/sync/receipts', null, {
    params: since ? { since } : {},
  });
  return resp.data;
}

/**
 * 查询拉取同步状态（配置是否就绪 + 上次水位与摘要）。
 * 这是录入页顶部的辅助提示，取不到不影响录入：静默失败，不弹全局红条。
 */
export async function getSyncStatus(): Promise<SyncStatus> {
  const resp = await http.get<SyncStatus>('/sync/status', { suppressErrorMessage: true });
  return resp.data;
}
