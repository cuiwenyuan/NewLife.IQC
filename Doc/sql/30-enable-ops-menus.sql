-- =====================================================================
-- 30 · 启用三条自建运维页外链菜单（2026-12-02）
-- 前置：NewLife.Cube.Vue ≥ 1.1.2026.1202（官方已支持外链/新窗口菜单）
-- 说明：
--   * 只设置 NewWindow=1 + Visible=1，**不改 Url**——宿主每次启动会按控制器
--     扫描把 Url 重写回相对路径（/Basics/*，日志铁证），这是框架行为；
--     NewWindow=1 时相对 URL 也会 window.open 新标签页整页打开（浏览器补全域名），
--     因此无需（也无法）持久化绝对 URL。
--   * 点击效果：新标签页打开后端自包含页，后台 SPA 原地保留（官方 NewWindow 字段语义）。
--   * 曾验证过 NewWindow=0 + 绝对 URL 的「当前页整页跳转」：因宿主启动重写 Url，
--     重启后退化回前端路由提示页，无法持久化，故放弃。
-- 幂等：已启用即跳过
-- 用法：sqlcmd -S <host> -E -d IQC -f 65001 -i 30-enable-ops-menus.sql
-- =====================================================================

IF EXISTS (SELECT 1 FROM [Menu] WHERE ID IN (60, 61, 85) AND (NewWindow = 0 OR Visible = 0))
BEGIN
    UPDATE [Menu] SET
        NewWindow = 1,
        Visible   = 1,
        UpdateTime = GETDATE(),
        UpdateUser = N'admin'
     WHERE ID IN (60, 61, 85);

    PRINT '30) ops menus enabled (NewWindow=1, Visible=1)';
END
ELSE
    PRINT '30) skip: ops menus already enabled';

GO

-- 回查
SELECT ID, Name, Url, NewWindow, Visible FROM [Menu] WHERE ID IN (60, 61, 85);
GO
