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
      // Cube 内置认证端点 /Auth/* 与 API 同源转发，浏览器无需处理跨域 Cookie。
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
