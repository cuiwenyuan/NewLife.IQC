import type { ApiError } from '../types/api';

/**
 * 从 Content-Disposition 解析服务端给的文件名，缺失时退回默认名。
 * 兼容 filename*=UTF-8''xxx 与 filename="xxx" 两种写法。
 */
export function resolveDownloadFileName(disposition: string | undefined, fallback: string): string {
  if (!disposition) return fallback;
  const star = /filename\*=UTF-8''([^;]+)/i.exec(disposition);
  if (star?.[1]) return decodeURIComponent(star[1].replace(/"/g, ''));
  const plain = /filename="?([^";]+)"?/i.exec(disposition);
  return plain?.[1] ? decodeURIComponent(plain[1]) : fallback;
}

/** 触发浏览器下载：一次性 object URL，点击后立刻释放，避免长页面反复导出堆积内存。 */
export function downloadBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

/**
 * 读取 blob 型错误响应里的 ApiError.message。
 * responseType='blob' 时，axios 不会把 404/400 的 JSON 错误体解析成对象，
 * 需要调用方自己解出来提示，不能只显示 "Request failed with status code 400"。
 */
export async function readBlobErrorMessage(data: unknown, fallback: string): Promise<string> {
  if (!(data instanceof Blob)) return fallback;
  try {
    const parsed = JSON.parse(await data.text()) as Partial<ApiError>;
    return parsed?.message || fallback;
  } catch {
    return fallback;
  }
}
