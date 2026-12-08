/**
 * IQC 微应用入口。
 *
 * `configs/microAppConfig.json` 注册本应用后，官方 initAppRoutes() 会加载这里导出的
 * routes，把需要「显式接管」的页面注册进路由表。
 *
 * 自建运维页（主数据拉取 / 检验方案绑定 / 尺寸规格导入 / 料号维护 / 产品分类）都走后端菜单驱动的
 * registerMenuRoutes()，由 menuRoutes.ts 的 glob 命中 views/Basics/<Controller>/index.vue；
 * 标准实体页走框架 AutoPage。故静态路由表留空，不手写 router.addRoute()。
 */
export { default as routes } from './routes';
