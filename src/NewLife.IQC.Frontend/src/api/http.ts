import axios from 'axios';
import { ElMessage } from 'element-plus';
import type { ApiError } from '../types/api';

// baseURL 指向 /api，由 vite dev proxy 转发到后端宿主（见 vite.config.ts）。
const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE || '/api',
  timeout: 30000,
  headers: { 'Content-Type': 'application/json' },
});

// 请求拦截：从 localStorage 读取 Cube 签发的 accessToken，按 Bearer 方式携带。
// 后端 ManagerProviderHelper.TryLogin 优先读取 Authorization 头，Cookie 仅作为回退。
http.interceptors.request.use((config) => {
  const token = localStorage.getItem('iqc_access_token');
  if (token) config.headers.Authorization = `Bearer ${token}`;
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
      // 令牌失效：清理本地凭证并切到登录页，避免后续请求持续 401。
      localStorage.removeItem('iqc_access_token');
      location.hash = '#/login';
    }
    if (status !== 409 && status !== 401) {
      // 409（重复 RC 行）属业务预期，由调用方自行提示，避免重复打扰。
      ElMessage.error(`[${status ?? 'ERR'}] ${message}`);
    }
    return Promise.reject(error);
  },
);

export default http;
