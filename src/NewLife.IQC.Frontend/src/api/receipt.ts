import http from './http';
import type { ReceiptSubmitDto, ReceiptGenResultDto } from '../types/api';

/** POST /api/receipt —— 推送收货单，幂等生成检验单（幂等键 ExternalReceiptId）。 */
export async function createReceipt(dto: ReceiptSubmitDto): Promise<ReceiptGenResultDto> {
  const resp = await http.post<ReceiptGenResultDto>('/receipt', dto);
  return resp.data;
}
