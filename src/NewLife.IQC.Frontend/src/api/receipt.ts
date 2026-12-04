import http from './http';
import type {
  ReceiptSubmitDto,
  ReceiptGenResultDto,
  ReceiptLookupDto,
  ReceiptQueryDto,
  PagedResult,
} from '../types/api';

/** POST /api/receipt —— 推送收货单，幂等生成检验单（幂等键 ExternalReceiptId）。 */
export async function createReceipt(dto: ReceiptSubmitDto): Promise<ReceiptGenResultDto> {
  const resp = await http.post<ReceiptGenResultDto>('/receipt', dto);
  return resp.data;
}

/**
 * GET /api/receipt/lookup?rcNumber= —— 按 RC 查已落库收货单抬头与行。
 * 404 是业务上的「没查到」，不弹全局红条，由录入页自己给黄色提示。
 */
export async function lookupByRC(rcNumber: string): Promise<ReceiptLookupDto> {
  const resp = await http.get<ReceiptLookupDto>('/receipt/lookup', {
    params: { rcNumber },
    suppress404Message: true,
  });
  return resp.data;
}

/**
 * GET /api/receipt/query —— 收货单查询页（全员只读）。
 * 收货单号/供应商编码/料号（经收货单行）三条件模糊过滤；全空 = 查最近收货单。
 * 404 不会出现（空集返回空分页），无需 suppress404Message。
 */
export async function queryReceipts(params: {
  rcNumber?: string;
  supplierCode?: string;
  itemCode?: string;
  pageIndex?: number;
  pageSize?: number;
}): Promise<PagedResult<ReceiptQueryDto>> {
  const resp = await http.get<PagedResult<ReceiptQueryDto>>('/receipt/query', { params });
  return resp.data;
}
