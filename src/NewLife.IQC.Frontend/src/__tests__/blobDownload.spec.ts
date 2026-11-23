import { describe, expect, it } from 'vitest';
import { readBlobErrorMessage, resolveDownloadFileName } from '../api/blobDownload';

/**
 * jsdom 的 Blob 没实现 `text()`（浏览器里有），而 `readBlobErrorMessage` 正是靠它读错误体。
 * 这里只补这一个方法，被测逻辑仍走真实分支。
 */
function blobWithText(raw: string): Blob {
  const blob = new Blob([raw], { type: 'application/json' });
  (blob as Blob & { text: () => Promise<string> }).text = async () => raw;
  return blob;
}

describe('下载：文件名解析', () => {
  it('优先取 RFC 5987 的 filename*（中文名走这里）', () => {
    const disposition = "attachment; filename=\"fallback.xlsx\"; filename*=UTF-8''%E6%A3%80%E9%AA%8C%E5%8F%B0%E8%B4%A6.xlsx";

    expect(resolveDownloadFileName(disposition, 'default.xlsx')).toBe('检验台账.xlsx');
  });

  it('没有 filename* 时退回普通 filename，并解掉 URL 编码', () => {
    expect(resolveDownloadFileName('attachment; filename="%E6%8A%A5%E5%91%8A.pdf"', 'x.pdf')).toBe('报告.pdf');
    expect(resolveDownloadFileName('attachment; filename=report.pdf', 'x.pdf')).toBe('report.pdf');
  });

  it('响应头缺失或没有 filename 时用调用方给的兜底名', () => {
    expect(resolveDownloadFileName(undefined, 'default.xlsx')).toBe('default.xlsx');
    expect(resolveDownloadFileName('attachment', 'default.xlsx')).toBe('default.xlsx');
  });
});

describe('下载：blob 错误体解析', () => {
  it('从 JSON 错误体里取出后端给的 message（比 axios 的通用文案有用）', async () => {
    const blob = blobWithText(JSON.stringify({ code: 400, message: '统计区间不能超过 366 天' }));

    expect(await readBlobErrorMessage(blob, '导出失败')).toBe('统计区间不能超过 366 天');
  });

  it('不是 blob、不是 JSON、或没有 message 时一律回落，不抛异常', async () => {
    expect(await readBlobErrorMessage('not-a-blob', '导出失败')).toBe('导出失败');
    expect(await readBlobErrorMessage(blobWithText('<html>500</html>'), '导出失败')).toBe('导出失败');
    expect(await readBlobErrorMessage(blobWithText(JSON.stringify({ code: 400 })), '导出失败')).toBe('导出失败');
  });
});
