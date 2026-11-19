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

/** 检验结果回推结果（POST /api/sync/results）。 */
export interface ResultPushResult {
  success: boolean;
  sink?: string | null;
  since?: string | null;
  lastPushTime?: string | null;
  matched: number;
  pushed: number;
  orderNos: string[];
  elapsedMs: number;
  message: string;
}

/** 双向同步状态（GET /api/sync/status）。 */
export interface SyncStatus {
  receiptSyncEnabled: boolean;
  receiptSyncConfigured: boolean;
  receiptLastSyncTime?: string | null;
  receiptLastSummary?: string | null;
  resultPushEnabled: boolean;
  resultPushConfigured: boolean;
  resultLastPushTime?: string | null;
  resultLastSummary?: string | null;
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
 * 手动回推检验结果给 ERP/OA。
 * @param orderNo 可选：只推指定检验单号（补推）。
 * @param since 可选：增量起点。
 */
export async function pushResults(orderNo?: string, since?: string): Promise<ResultPushResult> {
  const params: Record<string, string> = {};
  if (orderNo) params.orderNo = orderNo;
  if (since) params.since = since;

  const resp = await http.post<ResultPushResult>('/sync/results', null, { params });
  return resp.data;
}

/** 查询双向同步状态（配置是否就绪 + 上次水位与摘要）。 */
export async function getSyncStatus(): Promise<SyncStatus> {
  const resp = await http.get<SyncStatus>('/sync/status');
  return resp.data;
}
