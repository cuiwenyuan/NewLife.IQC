import { beforeEach, describe, expect, it, vi } from 'vitest';

// 只替换发请求的 http 实例：queryReceipts 是薄封装，守「端点路径 + 参数透传 + 返回体」三个契约。
const httpGet = vi.hoisted(() => vi.fn());
vi.mock('../api/http', () => ({ default: { get: httpGet } }));

import { queryReceipts } from '../api/receipt';
import type { ReceiptQueryDto } from '../types/api';

/** 造一页最小可用的查询结果。 */
function pagedOf(...receipts: ReceiptQueryDto[]) {
  return {
    total: receipts.length,
    pageIndex: 1,
    pageSize: 20,
    totalPages: 1,
    items: receipts,
  };
}

function receiptOf(rcNumber: string): ReceiptQueryDto {
  return {
    rcNumber,
    poNumber: null,
    supplierCode: 'S001',
    supplierName: null,
    receivedQty: 10,
    receiptDate: '2026-12-04T00:00:00',
    status: 'Pending',
    source: 'Api',
    lines: [],
  };
}

describe('收货单查询 api（GET /api/receipt/query）', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('三条件 + 分页参数原样透传，返回响应体', async () => {
    const data = pagedOf(receiptOf('RC-A'));
    httpGet.mockResolvedValue({ data });

    const result = await queryReceipts({
      rcNumber: 'RC-A',
      supplierCode: 'S001',
      itemCode: 'M001',
      pageIndex: 2,
      pageSize: 20,
    });

    expect(httpGet).toHaveBeenCalledTimes(1);
    expect(httpGet).toHaveBeenCalledWith('/receipt/query', {
      params: {
        rcNumber: 'RC-A',
        supplierCode: 'S001',
        itemCode: 'M001',
        pageIndex: 2,
        pageSize: 20,
      },
    });
    expect(result).toBe(data);
    expect(result.items[0].rcNumber).toBe('RC-A');
  });

  it('无筛选时参数照传 undefined（axios 序列化时会剔除 undefined）', async () => {
    const data = pagedOf(receiptOf('RC-B'), receiptOf('RC-C'));
    httpGet.mockResolvedValue({ data });

    const result = await queryReceipts({ pageIndex: 1 });

    expect(httpGet).toHaveBeenCalledWith('/receipt/query', {
      params: { pageIndex: 1 },
    });
    expect(result.total).toBe(2);
  });
});
