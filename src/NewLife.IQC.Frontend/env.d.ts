/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_BASE?: string;
  readonly VITE_PROXY_TARGET?: string;
  /**
   * 认证模式，决定登录入口与凭证载体（业务页面/接口对两者透明）。
   * - `mvc`（默认）：魔方 MVC 版 NewLife.Cube.Core，走 /Sso/Token → /Sso/Verify → 会话 Cookie
   * - `webapi`：魔方 WebAPI 版 NewLife.Cube，走 /Auth/Login → Authorization: Bearer
   */
  readonly VITE_AUTH_MODE?: string;
  /** 魔方 OAuth2 客户端标识，对应后台「Cube 区域 → 应用」里登记的应用名（名称即 client_id）。仅 mvc 模式使用。 */
  readonly VITE_IQC_CLIENT_Id?: string;
  /** 魔方 OAuth2 客户端密钥；开发期用占位值，正式环境须改为后台应用的 Secret。仅 mvc 模式使用。 */
  readonly VITE_IQC_CLIENT_SECRET?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}

/** 运行时配置（public/config.js，随 dist 发布；部署后改文件即生效，无需重新构建）。 */
interface Window {
  __IQC_CONFIG__?: {
    /** 后端 API 地址（以 /api 结尾）；留空 = 同域 /api。跨域时后端 Cors:AllowedOrigins 须含前端站点地址。 */
    apiBase?: string;
  };
}
