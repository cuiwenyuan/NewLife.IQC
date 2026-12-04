import axios from 'axios';
import { ElMessage } from 'element-plus';
import type { ApiError } from '../types/api';
import { getAuthHeaders } from './auth';

declare module 'axios' {
  export interface AxiosRequestConfig {
    /**
     * 为 true 时，该请求的 404 不自动弹红色错误提示，交由调用方自行处理。
     * 适用场景：接口用 404 表达业务上的「没有这个东西」（如物料未配置检验方案），
     * 属正常分支而非异常，弹红条会让用户误以为系统出错。
     */
    suppress404Message?: boolean;

    /**
     * 为 true 时跳过统一错误提示，由调用方自行解析并提示。
     * 适用场景：responseType='blob' 的下载请求——错误体也是 Blob，
     * 拦截器拿不到后端 ApiError.message，交给调用方读取更准确。
     */
    suppressErrorMessage?: boolean;
  }
}

// baseURL 三级解析（2026-12-04 支持前端独立部署免 URL Rewrite）：
//   1. 运行时配置 public/config.js 的 apiBase（部署后改文件即生效，优先级最高）；
//   2. 构建时环境变量 VITE_API_BASE；
//   3. 兜底同域 /api（IIS 同站或 vite dev proxy 场景）。
// 跨域直连时需后端开 CORS（appsettings Cors:AllowedOrigins）并包含前端站点地址。
const runtimeApiBase =
  typeof window !== 'undefined' ? window.__IQC_CONFIG__?.apiBase?.trim() || '' : '';

const http = axios.create({
  baseURL: runtimeApiBase || import.meta.env.VITE_API_BASE || '/api',
  timeout: 30000,
  // 携带凭据：MVC 版魔方靠 .Cube.Session 会话 Cookie 认证时必须带；
  // WebAPI 版走 Bearer，多带 Cookie 无副作用。开发期 vite 把 /api 代理成同源，生产期建议同域部署。
  withCredentials: true,
  headers: { 'Content-Type': 'application/json' },
});

// 认证载体由 auth.ts 的策略决定，这里只负责挂载：
//   · MVC 版魔方（NewLife.Cube.Core）→ 返回空对象，认证走 .Cube.Session 会话 Cookie；
//   · WebAPI 版魔方（NewLife.Cube）  → 返回 Authorization: Bearer。
// 业务页面与业务接口对两种宿主完全透明，切换只改 VITE_AUTH_MODE。
http.interceptors.request.use((config) => {
  // 文件上传（FormData）必须让浏览器自己生成 multipart 的 boundary。
  // 上面实例默认头写死了 Content-Type: application/json，而 axios 不会覆盖已存在的头，
  // 结果 FormData 被当作 JSON 发送，服务端解析不出 File 字段 → 400「请选择要上传的照片文件」。
  // 这里只对 FormData 移除该头，其余 JSON 请求行为不变。
  if (typeof FormData !== 'undefined' && config.data instanceof FormData) {
    config.headers.delete('Content-Type');
  }
  const extra = getAuthHeaders();
  Object.keys(extra).forEach((name) => config.headers.set(name, extra[name]));
  return config;
});

// 统一拦截：把 ApiExceptionFilter 返回的 { code, message } 以 ElMessage 提示，
// 并把结构化错误继续 reject，便于调用方按状态码分支（如 409 重复）。
http.interceptors.response.use(
  (resp) => resp,
  (error) => {
    const status = error.response?.status;
    const data = error.response?.data as ApiError | undefined;
    const message = data?.message || error.message || '网络请求失败';
    if (status === 401 && !location.hash.startsWith('#/login')) {
      // 会话失效：清掉本地凭证（token + 缓存的用户信息）并切到登录页。
      // 必须走 store 而不是直接删 localStorage，否则 store 里的 token ref 与磁盘不一致，
      // 路由守卫会误判成「仍然已登录」，导致反复跳转。
      // 用动态 import 避免 http.ts 与 stores/auth.ts 的顶层循环依赖。
      void import('../stores/auth').then(({ useAuthStore }) => useAuthStore().clearAuth());
      location.hash = '#/login';
    }
    // 404 若被调用方标记为 suppress404Message（业务性"没找到"，非异常），则不弹红条。
    const silent404 = status === 404 && error.config?.suppress404Message;
    if (status !== 409 && status !== 401 && !silent404 && !error.config?.suppressErrorMessage) {
      // 409（重复 RC 行）属业务预期，由调用方自行提示，避免重复打扰。
      ElMessage.error(`[${status ?? 'ERR'}] ${message}`);
    }
    return Promise.reject(error);
  },
);

export default http;
