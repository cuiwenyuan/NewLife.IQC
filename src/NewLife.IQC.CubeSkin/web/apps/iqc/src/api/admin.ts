/**
 * IQC 运维页请求层，建在官方 client 之上。
 *
 * 复用框架的三件事（不自建 axios 实例）：
 *   - 地址：`resolveRequestUrl(config.request.baseUrl, path)` 统一补 `/api`，
 *     并跟随 `request.baseUrl` 配置——站点部署到子路径时不会全 404；
 *   - 令牌：`getAccessToken()` 读 `config.auth.tokenKey`，与 SPA 同一个源；
 *   - 401：api-core 的 `onUnauthorized` 已清令牌并跳 `/login` 并带 `redirect` 回跳，
 *     页面这边只负责归类错误，不再自己写「请回到首页重新登录」然后干等。
 *
 * 保留 IQC 自己的两件事：
 *   - 写操作按需带 `X-Confirm` 二次确认头（确认与权限正交）；
 *   - 下载端点按 blob 读，文件名取 `content-disposition`（令牌在头里，不能 window.open）。
 *
 * 响应统一 `{ code, message, data }`，`code === 0` 为成功。
 */
import { client } from '@newlifex/cube-vue/core/utils/request';
import { getAccessToken } from '@newlifex/cube-vue/core/utils/token';
import { getConfig } from '@newlifex/cube-vue/core/configure';
import { resolveRequestUrl } from '@newlifex/cube';
import type { ApiResult } from './types';

export type { ApiResult } from './types';

/** 取当前登录令牌（与 SPA 同一配置源） */
export function getToken(): string {
  return getAccessToken() || '';
}

/** 请求失败的原因分类，供页面决定提示措辞 */
export type ApiErrorKind = 'no-token' | 'unauthorized' | 'forbidden' | 'network' | 'non-json';

/** 请求失败时抛出的错误 */
export class ApiError extends Error {
  kind: ApiErrorKind;
  status?: number;

  constructor(kind: ApiErrorKind, message: string, status?: number) {
    super(message);
    this.kind = kind;
    this.status = status;
    this.name = 'ApiError';
  }
}

/**
 * 拼出最终地址。
 * 页面里写 `/api/Basics/{Controller}/{Action}` 完整路径，交给框架按 baseUrl 归一。
 */
function apiUrl(path: string): string {
  return resolveRequestUrl(getConfig().request.baseUrl || '', path);
}

/** 把 axios 错误归类成本项目页面认识的结构 */
function toApiError(e: unknown): ApiError {
  const err = e as { response?: { status?: number; data?: { message?: string } }; message?: string };
  const status = err?.response?.status;
  if (status === 401) return new ApiError('unauthorized', '登录已失效，已跳转登录页。', 401);
  if (status === 403) {
    const message = err?.response?.data?.message || '当前账号没有该操作的权限。';
    return new ApiError('forbidden', message, 403);
  }
  if (!status) return new ApiError('network', `网络请求失败：${err?.message || e}`);
  return new ApiError('non-json', err?.response?.data?.message || `请求失败（HTTP ${status}）`, status);
}

/** 需要二次确认时拼请求头；确认头值必须与后端 Confirmed(action) 完全一致 */
function confirmHeaders(confirm?: string): Record<string, string> {
  const headers: Record<string, string> = { 'X-Requested-With': 'XMLHttpRequest' };
  if (confirm) headers['X-Confirm'] = confirm;
  return headers;
}

/** GET 请求（查询类动作） */
export async function apiGet<T = unknown>(path: string): Promise<ApiResult<T>> {
  if (!getToken()) throw new ApiError('no-token', '未登录');
  try {
    const res = await client.request<ApiResult<T>>({ url: apiUrl(path), method: 'get' });
    return res.data;
  } catch (e) {
    throw toApiError(e);
  }
}

/**
 * POST JSON 请求。方案绑定、规格复制等 DTO 带嵌套集合，必须走 JSON；
 * 简单动作（拉取、重算）没有请求体，用 apiPostForm 即可。
 */
export async function apiPostJson<T = unknown>(
  path: string,
  body: unknown = {},
  confirm?: string,
): Promise<ApiResult<T>> {
  if (!getToken()) throw new ApiError('no-token', '未登录');

  try {
    const res = await client.request<ApiResult<T>>({
      url: apiUrl(path),
      method: 'post',
      data: body,
      headers: { ...confirmHeaders(confirm), 'Content-Type': 'application/json' },
    });
    return res.data;
  } catch (e) {
    throw toApiError(e);
  }
}

/** POST 表单请求（无嵌套参数的运维动作） */
export async function apiPostForm<T = unknown>(
  path: string,
  body: Record<string, unknown> = {},
  confirm?: string,
): Promise<ApiResult<T>> {
  if (!getToken()) throw new ApiError('no-token', '未登录');

  const params = new URLSearchParams();
  for (const [k, v] of Object.entries(body)) {
    if (v === undefined || v === null) continue;
    params.append(k, String(v));
  }

  try {
    const res = await client.request<ApiResult<T>>({
      url: apiUrl(path),
      method: 'post',
      data: params,
      headers: { ...confirmHeaders(confirm), 'Content-Type': 'application/x-www-form-urlencoded' },
    });
    return res.data;
  } catch (e) {
    throw toApiError(e);
  }
}

/** 上传文件（Excel 导入）：表单字段名固定为 file */
export async function apiUpload<T = unknown>(path: string, file: File): Promise<ApiResult<T>> {
  if (!getToken()) throw new ApiError('no-token', '未登录');

  const form = new FormData();
  form.append('file', file);
  try {
    const res = await client.request<ApiResult<T>>({
      url: apiUrl(path),
      method: 'post',
      data: form,
      headers: confirmHeaders(),
    });
    return res.data;
  } catch (e) {
    throw toApiError(e);
  }
}

/** 下载端点（xlsx / csv）：令牌在请求头里，不能直接 window.open */
export async function apiDownload(path: string): Promise<{ blob: Blob; fileName: string }> {
  if (!getToken()) throw new ApiError('no-token', '未登录');

  let res;
  try {
    res = await client.get<Blob>(apiUrl(path), { responseType: 'blob' });
  } catch (e) {
    throw toApiError(e);
  }

  // 后端业务失败（如「没有可导出的规格」）仍按统一结构返回 200 + JSON，
  // 若不拦，这里会把一段 JSON 当 xlsx 存盘，用户打开才发现打不开。
  const contentType = String(res.headers?.['content-type'] || '');
  if (contentType.includes('application/json')) {
    let message = '下载失败';
    try {
      const body = JSON.parse(await (res.data as Blob).text());
      if (body?.message) message = String(body.message);
    } catch {
      // 解析不出就沿用默认文案，不掩盖原始失败
    }
    throw new ApiError('non-json', message);
  }

  const dispo = String(res.headers?.['content-disposition'] || '');
  const m = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(dispo);
  const fileName = m ? decodeURIComponent(m[1]) : `download-${Date.now()}`;

  return { blob: res.data, fileName };
}

/** 触发浏览器下载一个 Blob */
export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

/** 把统一响应渲染成一行可读文本（成功/失败都给 message + data） */
export function describeResult(json: ApiResult): { ok: boolean; text: string } {
  const ok = json?.code === 0;
  const head = json?.message || (ok ? '操作成功' : '操作失败');
  const detail = json?.data ? `\n${JSON.stringify(json.data, null, 2)}` : '';
  return { ok, text: head + detail };
}

/** 把错误转成给人看的文案 */
export function describeError(e: unknown): { kind: ApiErrorKind; text: string } {
  if (e instanceof ApiError) return { kind: e.kind, text: e.message };
  return { kind: 'network', text: (e as any)?.message || String(e) };
}
