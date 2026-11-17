import { defineConfig } from 'vite';
import vue from '@vitejs/plugin-vue';
import { fileURLToPath, URL } from 'node:url';

// 开发期把 /api 反向代理到后端宿主（默认 5131）。
// 可用环境变量 VITE_PROXY_TARGET 覆盖，例如 http://localhost:5000。
const proxyTarget = process.env.VITE_PROXY_TARGET || 'http://localhost:5131';

export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: proxyTarget,
        changeOrigin: true,
      },
      // 魔方 MVC 版的 OAuth2 端点（/Sso/Token、/Sso/Verify、/Sso/UserInfo、/Sso/Logout）同源转发，
      // 浏览器才能正常接收并回传会话 Cookie。VITE_AUTH_MODE=mvc 时使用。
      '/Sso': {
        target: proxyTarget,
        changeOrigin: true,
      },
      // 魔方 WebAPI 版的登录端点（/Auth/Login、/Auth/Info）。VITE_AUTH_MODE=webapi 时使用；
      // 平时留在这里不影响 MVC 版（该路径在 MVC 版下不存在，请求会由后端返回 404）。
      '/Auth': {
        target: proxyTarget,
        changeOrigin: true,
      },
    },
  },
  build: {
    outDir: 'dist',
    sourcemap: false,
    // 本环境 safe-delete 钩子拦截 vite 默认的 dist 清空（rmSync），故关闭自动清空；
    // 构建前以 mv 方式将旧 dist 移入 _obsolete_dist_* 实现可逆清理。
    emptyOutDir: false,
  },
});
