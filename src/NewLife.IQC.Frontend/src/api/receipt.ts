import http from './http';
import type { ReceiptSubmitDto, ReceiptGenResultDto, ReceiptLookupDto } from '../types/api';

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
