import axios from 'axios';

// Cube 认证端点不在 /api 前缀下，独立实例走同源 /Auth/*。
const authHttp = axios.create({
  baseURL: '',
  timeout: 30000,
  headers: { 'Content-Type': 'application/json' },
});

export interface AuthLoginResult {
  accessToken: string;
  refreshToken?: string;
  [key: string]: unknown;
}

export interface AuthUserInfo {
  name: string;
  displayName?: string;
  roles: string[];
  [key: string]: unknown;
}

// Cube 认证端点也支持 Bearer Token；Info/Logout 需要携带登录令牌。
authHttp.interceptors.request.use((config) => {
  const token = localStorage.getItem('iqc_access_token');
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

/** Cube 6.16 的响应可能直接返回 DTO，也可能包裹在 { code, data } 中，做一层兼容。 */
function unwrap(data: any): any {
  return data?.data ?? data;
}

/** 调用 Cube 内置登录端点 POST /Auth/Login。 */
export async function login(username: string, password: string): Promise<AuthLoginResult> {
  const { data } = await authHttp.post('/Auth/Login', { username, password });
  const payload = unwrap(data);
  const token = payload?.accessToken ?? payload?.access_token;
  if (!token) throw new Error('登录响应缺少 accessToken');
  return {
    ...payload,
    accessToken: token,
    refreshToken: payload?.refreshToken ?? payload?.refresh_token,
  };
}

/** 获取当前登录用户信息（含角色），GET /Auth/Info。 */
export async function fetchAuthInfo(): Promise<AuthUserInfo> {
  const { data } = await authHttp.get('/Auth/Info');
  const payload = unwrap(data);
  // Cube 6.16 实际返回 roleNames（逗号分隔字符串）与 roleName（主角色），部分版本返回 roles 数组。
  const rawRoles = payload?.roles ?? payload?.roleNames ?? payload?.roleName ?? [];
  const roles = (Array.isArray(rawRoles) ? rawRoles : String(rawRoles).split(','))
    .map((r: unknown) => String(typeof r === 'string' ? r : (r as any)?.name ?? '').trim())
    .filter((r: string) => !!r);
  return {
    name: payload?.name ?? '',
    displayName: payload?.displayName ?? payload?.nickName,
    roles,
  };
}

/** 登出，POST /Auth/Logout。失败不阻断本地清理。 */
export async function logout(): Promise<void> {
  try {
    await authHttp.post('/Auth/Logout');
  } catch {
    // 本地令牌清理由调用方负责，网络失败不影响退出体验。
  }
}
