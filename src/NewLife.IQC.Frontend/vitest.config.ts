import { defineConfig, mergeConfig } from 'vitest/config';
import viteConfig from './vite.config';

/**
 * 前端单元测试配置（Vitest）。
 *
 * 单独一个文件而不是塞进 vite.config.ts：生产构建不应该依赖 vitest 这个 devDependency，
 * 而 vitest 会优先读本文件、复用 vite 的 alias 与插件（@vitejs/plugin-vue），
 * 两边配置天然一致，不会出现「测试里能 import、构建时找不到」的漂移。
 *
 * 环境用 jsdom：除了纯函数，store 与 api 层也会碰 document/Blob，
 * 用 node 环境反而要为每个用例单独打桩。
 */
export default mergeConfig(
  viteConfig,
  defineConfig({
    test: {
      environment: 'jsdom',
      include: ['src/**/*.spec.ts'],
      // 并行 worker 会同时往系统临时目录写模块缓存，本机（受管 Windows）曾报 EPERM；
      // 用例总量很小，串行跑反而稳定，也省得排查假阴性。
      fileParallelism: false,
      // 组件与 store 测试里 Element Plus 会挂 Message 到 document 上，用例各自 vi.mock 即可；
      // 这里只兜住「未捕获异常不该静默」这条底线。
      reporters: ['default'],
    },
  }),
);
