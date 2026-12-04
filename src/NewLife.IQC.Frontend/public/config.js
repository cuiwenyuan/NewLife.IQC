// ============================================================================
// IQC 前端运行时配置（部署后可直接修改本文件，无需重新构建前端）
// 本文件随 dist 发布；IIS 部署后放在站点根目录，改完刷新页面即生效。
// ============================================================================
// apiBase：后端 API 地址（以 /api 结尾）。
//   留空 ""      = 同域部署（前端与 API 同站，或 IIS URL Rewrite/ARR 反代）——请求走相对路径 /api
//   独立部署示例 = window.__IQC_CONFIG__ = { apiBase: "http://api.iqc.example.com/api" };
//                  前端静态站点免 URL Rewrite，浏览器直接跨域调用后端。
// ⚠️ 跨域部署时，后端 appsettings.json 的 Cors:AllowedOrigins 必须包含前端站点地址
//    （如 "http://iqc.example.com"），否则浏览器拦截所有请求；后端需 HTTPS 时 Cookie 桥另有约束（见部署清单）。
window.__IQC_CONFIG__ = {
  apiBase: ""
};
