import http from './http';

/** 供应商可见的单份报告摘要，不含 Sequence 与内部判定细节。 */
export interface SupplierReportSummaryDto {
  orderNo: string;
  disposition: string;
  submitTime: string | null;
}

/** 供应商可见的 PO Line 分组报告。 */
export interface SupplierPoLineReportDto {
  poNumber: string;
  poLineNo: string;
  materialCode: string;
  reportCount: number;
  latestDisposition: string;
  latestReportDate: string | null;
  reports: SupplierReportSummaryDto[];
}

/** 供应商报告响应。 */
export interface SupplierReportDto {
  supplierCode: string;
  poLineCount: number;
  poLines: SupplierPoLineReportDto[];
  generatedAt: string;
}

/** 供应商只读报告端点（GET /api/report/supplier）。 */
export async function getSupplierReport(): Promise<SupplierReportDto> {
  // 必须取 resp.data：axios 返回的是 AxiosResponse 包装对象，直接返回会让调用方拿不到业务字段。
  const resp = await http.get<SupplierReportDto>('/report/supplier');
  return resp.data;
}
