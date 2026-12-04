using System;
using NewLife.Configuration;

namespace NewLife.IQC.SyncAgent.Config;

/// <summary>同步代理配置。</summary>
/// <remarks>
/// 落盘于程序目录 <c>Config/SyncAgent.config</c>（XML，随构建输出提供默认文件），一项一个节点，如
/// <c>&lt;Interval&gt;30&lt;/Interval&gt;</c>。文件可在运行中被修改，下一轮定时任务生效（无需重启服务）。
/// <para>★ 配置文件不写注释（XmlConfigProvider 不会导出 XML 注释），各项含义见本类属性说明，
/// 部署说明见项目 README.md。</para>
/// <para>★ Token 以明文保存：请把该文件权限收紧到服务账号可读，并用 IQC 侧给 Agent 单独开的 AppId，
/// 只授最小权限；轮换 Token 时两边同时改。</para>
/// </remarks>
public class SyncAgentSetting : Config<SyncAgentSetting>
{
    #region IQC 侧
    /// <summary>IQC 服务地址（含协议与端口，不带结尾斜杠）</summary>
    public String IqcServer { get; set; } = "http://localhost:5000";

    /// <summary>AppId。IQC 侧 ExternalApp 里登记的应用标识</summary>
    public String AppId { get; set; } = "erp";

    /// <summary>Token。与 AppId 配对，明文保存，注意文件权限</summary>
    public String Token { get; set; } = "";

    /// <summary>调用 IQC 接口的超时秒数</summary>
    public Int32 Timeout { get; set; } = 30;
    #endregion

    #region 调度
    /// <summary>定时周期（分钟）。小于 1 时按 1 分钟执行</summary>
    public Int32 Interval { get; set; } = 30;

    /// <summary>水位回退重叠（分钟）。每次取数起点 = 水位 - 本值，防止边界记录漏取；靠幂等键兜住重复</summary>
    public Int32 Overlap { get; set; } = 10;

    /// <summary>首次运行回溯天数。水位为空（首次部署）时，从「当前时间 - 本值」开始取</summary>
    public Int32 InitialBackfillDays { get; set; } = 7;

    // ---- 以下 6 项为按数据类型的独立覆盖（2026-12-04）：0 = 未设置，沿用上面的全局值 ----
    // 典型用法：收货单回溯 30 天补历史，主数据沿用 7 天；供应商变更频繁可加大重叠分钟。

    /// <summary>供应商首次回溯天数。0 = 沿用 InitialBackfillDays</summary>
    public Int32 SupplierInitialBackfillDays { get; set; } = 0;

    /// <summary>物料首次回溯天数。0 = 沿用 InitialBackfillDays</summary>
    public Int32 ItemMasterInitialBackfillDays { get; set; } = 0;

    /// <summary>收货单首次回溯天数。0 = 沿用 InitialBackfillDays</summary>
    public Int32 ReceiptInitialBackfillDays { get; set; } = 0;

    /// <summary>供应商水位回退重叠分钟。0 = 沿用 Overlap</summary>
    public Int32 SupplierOverlapMinutes { get; set; } = 0;

    /// <summary>物料水位回退重叠分钟。0 = 沿用 Overlap</summary>
    public Int32 ItemMasterOverlapMinutes { get; set; } = 0;

    /// <summary>收货单水位回退重叠分钟。0 = 沿用 Overlap</summary>
    public Int32 ReceiptOverlapMinutes { get; set; } = 0;

    /// <summary>主数据单次推送条数上限，超过则分批推送</summary>
    public Int32 BatchSize { get; set; } = 200;

    /// <summary>是否同步供应商主数据</summary>
    public Boolean EnableSupplier { get; set; } = true;

    /// <summary>是否同步物料主数据</summary>
    public Boolean EnableItemMaster { get; set; } = true;

    /// <summary>是否同步收货单（会生成待检验单，首次上线建议先关掉跑主数据）</summary>
    public Boolean EnableReceipt { get; set; } = true;

    /// <summary>禁止自动同步，仅允许手工触发（菜单 s）。试运行期可打开</summary>
    public Boolean ManualOnly { get; set; } = false;
    #endregion

    #region ERP 侧
    /// <summary>ERP/OA 数据库连接串。建议用只读账号</summary>
    /// <remarks>
    /// 例：<c>Data Source=erp-sql;Initial Catalog=LN;User Id=iqc_reader;Password=***;TrustServerCertificate=True</c>
    /// <para>★ 走 Windows 集成认证时不要写 User Id/Password，改为服务账号授权；
    /// 内网未部署证书务必带 <c>TrustServerCertificate=True</c>，否则 SqlClient 4.0+ 默认强制加密会握手失败。</para>
    /// </remarks>
    public String ErpConnection { get; set; } = "";

    /// <summary>SQL 命令超时秒数</summary>
    public Int32 SqlTimeout { get; set; } = 60;

    /// <summary>供应商取数 SQL。列名即契约字段名（见下方说明），必须含 @since 参数</summary>
    /// <remarks>
    /// 写这条 SQL 时直接<b>用 AS 把列名别名成契约字段</b>，C# 侧按列名反射赋值，不再需要单独的映射代码：
    /// <code>SELECT SupplierCode, Name, EnglishName, ShortName, IsActive
    /// FROM dbo.Supplier
    /// WHERE UpdateTime &gt;= @since</code>
    /// 列名大小写不敏感：<c>SupplierCode</c> / <c>supplierCode</c> / <c>SUPPLIERCODE</c> 等价。
    /// </remarks>
    public String SupplierSql { get; set; } = "";

    /// <summary>物料取数 SQL。列：ItemCode, ItemName, Specification, Unit, IsActive</summary>
    /// <remarks>
    /// <code>SELECT ItemCode, ItemName, Specification, Unit, IsActive
    /// FROM dbo.Item
    /// WHERE UpdateTime &gt;= @since</code>
    /// </remarks>
    public String ItemMasterSql { get; set; } = "";

    /// <summary>收货单取数 SQL（抬头 + 行扁平成一张表，按 RCNumber 聚合）</summary>
    /// <remarks>
    /// 一次查询返回「抬头字段重复 + 行字段」，Agent 按 <c>RCNumber</c> 分组拼成 抬头+行 结构。
    /// 列：RCNumber（必填）、PONumber、SupplierCode、ReceiptDate、ExternalReceiptId、
    /// RCLineNo、POLineNo、ItemCode、OrderQty、ReceivedQty、SequenceNo。
    /// <code>SELECT h.RCNumber, h.PONumber, h.SupplierCode, h.ReceiptDate, h.ExternalReceiptId,
    ///        l.RCLineNo, l.POLineNo, l.ItemCode, l.OrderQty, l.ReceivedQty, l.SequenceNo
    /// FROM dbo.Receipt h JOIN dbo.ReceiptLine l ON l.RCNumber = h.RCNumber
    /// WHERE h.UpdateTime &gt;= @since OR l.UpdateTime &gt;= @since</code>
    /// <para>★ 抬头实收总数量由各行 ReceivedQty 汇总，SQL 里不必另给。</para>
    /// </remarks>
    public String ReceiptSql { get; set; } = "";
    #endregion
}
