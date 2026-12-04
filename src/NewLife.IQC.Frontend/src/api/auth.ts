import axios from 'axios';

// ============================================================================
// 宿主形态可切换的认证层
// ----------------------------------------------------------------------------
// 魔方（NewLife.Cube）有两种互斥的宿主形态，业务 API（/api/*）在两者下**完全一致**
// （同样是 [EntityAuthorize] + [IqcPermission]，同样靠 ManagerProviderHelper 解析用户态），
// 差异只出现在「登录入口」与「凭证载体」两处，因此在这里收敛成可切换的策略：
//
//   VITE_AUTH_MODE=mvc   （默认）MVC 版 NewLife.Cube.Core
//     POST /Sso/Token   form: client_id/client_secret/username/password/grant_type=password
//     GET  /Sso/Verify  用 JWT 换 .Cube.Session 会话 Cookie（**必须做，这步才建立登录态**）
//     GET  /Sso/UserInfo?access_token=  取用户与角色
//     业务请求靠 Cookie 认证，不发 Authorization 头
//
//   VITE_AUTH_MODE=webapi   WebAPI 版 NewLife.Cube
//     POST /Auth/Login  拿 access_token
//     GET  /Auth/Info   Bearer 取用户与角色
//     业务请求靠 Authorization: Bearer 认证
//
// 切换宿主时只需：① 改后端 csproj 的包名；② 改这个环境变量。业务页面与业务 API 零改动。
//
// ★ 为什么不能"统一用 /Sso 一套"（已实测 6.16.2026.1030 两个包的 DLL）：
//   两个包里都有 SsoController，但**同名端点语义不同**：
//     · MVC 版 /Sso/Token  = 密码模式换令牌（本次用的就是这个）
//     · WebAPI 版 /Sso/Token = 用 refresh_token 换令牌（传账号密码会报 "refresh_token field is required"）
//   因此密码登录入口必须按形态区分：MVC 版 /Sso/Token，WebAPI 版 /Auth/Login（只吃 JSON）。
// ============================================================================

/** 本地保存 JWT 的键。MVC 版下它只用于取用户信息（认证靠 Cookie）；WebAPI 版下它就是认证凭证。 */
export const TOKEN_KEY = 'iqc_access_token';

export type AuthMode = 'mvc' | 'webapi';

// 认证端点的后端站点根（2026-12-04 随免 URL Rewrite 独立部署一起引入）：
//   · config.js 的 apiBase 约定为「后端站点地址（含 /api）」，业务接口直接用；
//   · 但登录端点 /Auth/*、/Sso/* 在后端**根路径**（无 /api 前缀），
//     所以这里剥掉末尾 /api 得到后端站点根，供下方两个认证 axios 实例使用。
//   · apiBase 留空 = 同域部署（方案 A）或 vite dev proxy（开发期），此时根为 ''，行为与旧版一致。
const runtimeApiBase = typeof window !== 'undefined'
  ? window.__IQC_CONFIG__?.apiBase?.trim() || ''
  : '';

const backendOrigin = (runtimeApiBase || import.meta.env.VITE_API_BASE || '')
  .replace(/\/api\/?$/i, '');

/** 认证模式：环境变量优先，默认按 WebAPI 版（当前部署形态，2026-12-01 由 MVC 版切换而来）。 */
export const authMode: AuthMode = (import.meta.env.VITE_AUTH_MODE || 'webapi').toLowerCase() === 'mvc'
  ? 'mvc'
  : 'webapi';

export interface AuthLoginResult {
  accessToken: string;
  refreshToken?: string;
  expiresIn?: number;
  [key: string]: unknown;
}

export interface AuthUserInfo {
  name: string;
  displayName?: string;
  roles: string[];
  [key: string]: unknown;
}

/** 一种宿主形态的认证策略。 */
interface AuthStrategy {
  readonly mode: AuthMode;
  login(username: string, password: string): Promise<AuthLoginResult>;
  fetchInfo(token: string): Promise<AuthUserInfo>;
  logout(): Promise<void>;
  /** 业务请求需要附加的认证头。MVC 版返回空对象（靠 Cookie），WebAPI 版返回 Bearer。 */
  authHeaders(token: string): Record<string, string>;
}

// ===== 公共工具 =====

/** 魔方成功时直接返回 DTO，出错时返回 { errcode, error } 或 { code, message }，做一层兼容。 */
function unwrap(data: any): any {
  return data?.data ?? data;
}

/** 提取错误文案。 */
function pickError(payload: any): string | undefined {
  const code = payload?.errcode ?? payload?.code;
  const msg = payload?.error ?? payload?.message;
  if (msg && code && code !== 0) return String(msg);
  return undefined;
}

/**
 * 把两种宿主的用户字段归一成同一形状。
 * MVC 版：username / nickname / rolename（主角色）/ rolenames（多个，逗号串）
 * WebAPI 版：name / displayName / roleNames（逗号串）/ roleName / roles
 */
function normalizeUser(payload: any): AuthUserInfo {
  const rawRoles =
    payload?.rolenames ??
    payload?.roleNames ??
    payload?.roles ??
    payload?.roleName ??
    payload?.rolename ??
    [];

  const roles = (Array.isArray(rawRoles) ? rawRoles : String(rawRoles).split(','))
    .map((r: unknown) => String(typeof r === 'string' ? r : ((r as any)?.name ?? '')).trim())
    .filter((r: string) => !!r);

  return {
    // 原始字段先铺开，再用归一化结果覆盖，避免服务端同名字段把处理过的值冲掉。
    ...payload,
    name: payload?.username ?? payload?.name ?? '',
    displayName: payload?.nickname ?? payload?.displayName,
    roles,
  };
}

// ===== MVC 版（NewLife.Cube.Core）：OAuth2 换会话 Cookie =====

// 会话 Cookie 是认证载体，必须 withCredentials；开发期由 vite 代理成同源，生产期建议同域部署。
const mvcHttp = axios.create({ baseURL: backendOrigin, timeout: 30000, withCredentials: true });

// 客户端凭据来自魔方后台「Cube 区域 → 应用」（OAuthApp）：需 Enable=1 且 Scopes 含 password。
const CLIENT_Id = import.meta.env.VITE_IQC_CLIENT_Id || 'iqc-spa';
const CLIENT_SECRET = import.meta.env.VITE_IQC_CLIENT_SECRET || 'IQC-SPA-DEV-SECRET';

/** 用 JWT 换服务端会话 Cookie（Cookie 在 302 响应头里下发）。 */
async function establishSession(accessToken: string): Promise<void> {
  await mvcHttp.get('/Sso/Verify', {
    // redirect_uri 只决定服务端 302 的落点（实测返回的是相对路径 /），跟随跳转即可。
    params: { access_token: accessToken, redirect_uri: '/' },
    // maxRedirects 仅 Node 端（follow-redirects）生效；浏览器 XHR 本来就会自动跟随 302，留着无副作用。
    maxRedirects: 5,
    validateStatus: (s) => s >= 200 && s < 400,
  });
}

const mvcStrategy: AuthStrategy = {
  mode: 'mvc',

  async login(username: string, password: string): Promise<AuthLoginResult> {
    const body = new URLSearchParams({
      client_id: CLIENT_Id,
      client_secret: CLIENT_SECRET,
      username,
      password,
      grant_type: 'password',
    });

    const { data } = await mvcHttp.post('/Sso/Token', body, {
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    });

    const payload = unwrap(data);
    const message = pickError(payload);
    if (message) throw new Error(message);

    const token = payload?.access_token ?? payload?.accessToken;
    if (!token) throw new Error('登录响应缺少 access_token');

    // 注意：/Sso/Token 自身也会下发 .Cube.Session，但那是**未登录态**（拿它访问 /api/* 仍 302）。
    // 必须再走 /Sso/Verify 才建立真正的登录态，两步都不能省。
    await establishSession(token);

    return {
      ...payload,
      accessToken: token,
      refreshToken: payload?.refresh_token ?? payload?.refreshToken,
      expiresIn: payload?.expires_in ?? payload?.expiresIn,
    };
  },

  async fetchInfo(token: string): Promise<AuthUserInfo> {
    const { data } = await mvcHttp.get('/Sso/UserInfo', { params: { access_token: token } });
    const payload = unwrap(data);
    const message = pickError(payload);
    if (message) throw new Error(message);
    return normalizeUser(payload);
  },

  async logout(): Promise<void> {
    try {
      await mvcHttp.get('/Sso/Logout', { validateStatus: () => true });
    } catch {
      // 本地清理由调用方负责，网络失败不影响退出体验。
    }
  },

  authHeaders(): Record<string, string> {
    // MVC 版靠会话 Cookie 认证，**不要**加 Authorization：
    // 实测 MVC 版 EntityAuthorize 不认裸 Bearer（四种传法全 401），加了反而误导后来者。
    return {};
  },
};

// ===== WebAPI 版（NewLife.Cube）：Bearer 令牌 =====

const webApiHttp = axios.create({ baseURL: backendOrigin, timeout: 30000, withCredentials: true });

/** WebAPI 版魔方的认证端点（实测于 6.16.2026.1030，见 Doc/06 §12.6）。 */
const webApiStrategy: AuthStrategy = {
  mode: 'webapi',

  async login(username: string, password: string): Promise<AuthLoginResult> {
    // ★ 实测：/Auth/Login 只接受 JSON body，发 form-urlencoded 会 415 Unsupported Media Type。
    //   返回 { code:0, message:"登录成功", data:{ access_token, captchaRequired, ... } }
    const { data } = await webApiHttp.post(
      '/Auth/Login',
      { username, password },
      { headers: { 'Content-Type': 'application/json' } },
    );

    const payload = unwrap(data);
    const message = pickError(payload);
    if (message) throw new Error(message);

    const token = payload?.access_token ?? payload?.accessToken;
    if (!token) throw new Error('登录响应缺少 access_token');

    return {
      ...payload,
      accessToken: token,
      refreshToken: payload?.refresh_token ?? payload?.refreshToken,
      expiresIn: payload?.expires_in ?? payload?.expiresIn,
    };
  },

  async fetchInfo(token: string): Promise<AuthUserInfo> {
    // 实测返回 data: { id, name, displayName, roleId, roleName, roleNames, departmentId, ... }
    // 注意 WebAPI 版只给 departmentId，**不给 departmentName** —— 故前端无法按部门名判供应商；
    // 供应商隔离以后端为准（后端从 User 实体直接取 DepartmentName，不受影响）。
    const { data } = await webApiHttp.get('/Auth/Info', {
      headers: { Authorization: `Bearer ${token}` },
    });
    const payload = unwrap(data);
    const message = pickError(payload);
    if (message) throw new Error(message);
    return normalizeUser(payload);
  },

  async logout(): Promise<void> {
    try {
      const token = localStorage.getItem(TOKEN_KEY) ?? '';
      // 实测只支持 POST（GET 返回 405）。
      await webApiHttp.post('/Auth/Logout', {}, {
        headers: { Authorization: `Bearer ${token}` },
        validateStatus: () => true,
      });
    } catch {
      // 同上：网络失败不影响退出。
    }
  },

  authHeaders(token: string): Record<string, string> {
    return token ? { Authorization: `Bearer ${token}` } : {};
  },
};

// ===== 对外接口 =====

const strategy: AuthStrategy = authMode === 'webapi' ? webApiStrategy : mvcStrategy;

/** 登录。成功后返回令牌；MVC 版下同时已建立会话 Cookie。 */
export function login(username: string, password: string): Promise<AuthLoginResult> {
  return strategy.login(username, password);
}

/** 取当前登录用户与角色。不传 token 时从本地读取。 */
export function fetchAuthInfo(token?: string): Promise<AuthUserInfo> {
  const value = token ?? localStorage.getItem(TOKEN_KEY) ?? '';
  if (!value) return Promise.reject(new Error('会话已失效，请重新登录'));
  return strategy.fetchInfo(value);
}

/** 登出。失败不阻断本地清理。 */
export function logout(): Promise<void> {
  return strategy.logout();
}

/**
 * 业务请求需要附加的认证头。
 * MVC 版返回空对象（认证走 Cookie），WebAPI 版返回 Bearer —— 由 http.ts 的请求拦截器统一挂载。
 */
export function getAuthHeaders(): Record<string, string> {
  return strategy.authHeaders(localStorage.getItem(TOKEN_KEY) ?? '');
}
