using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 外部系统对接接口（FR-09 API-02 / API-03）。使用 appId + Token + IP 白名单认证，不走 Cube 会话。
/// </summary>
/// <remarks>
/// 路由前缀 <c>api/integrations</c> 与内部业务 API 隔离；所有端点挂 <see cref="ExternalApiAuthAttribute"/>，
/// 不挂 EntityAuthorize / IqcPermission，避免被 Cube 登录态拦截。
/// </remarks>
[ApiController]
[ExternalApiAuth]
[Menu(0, false)]
[Route("api/integrations")]
public class IntegrationController : ControllerBase
{
    private readonly MasterDataSyncService _service;

    /// <summary>实例化外部集成控制器。</summary>
    public IntegrationController() => _service = new MasterDataSyncService();

    /// <summary>批量同步供应商主数据（API-02）。</summary>
    /// <param name="items">供应商同步行集合。</param>
    /// <returns>同步统计（新增/更新/跳过）与逐条明细。</returns>
    [HttpPost("suppliers")]
    public ActionResult<MasterDataSyncService.SyncResult<NewLife.IQC.Entities.Supplier>> Suppliers([FromBody] List<SupplierSyncItem> items)
    {
        if (items == null || items.Count == 0)
            return BadRequest(new { code = 400, message = "同步数据不能为空" });

        return Ok(_service.SyncSuppliers(items));
    }

    /// <summary>批量同步物料主数据（API-03）。仅同步 ERP 字段，不覆盖本地质量字段。</summary>
    /// <param name="items">物料同步行集合。</param>
    /// <returns>同步统计（新增/更新/跳过）与逐条明细。</returns>
    [HttpPost("materials")]
    public ActionResult<MasterDataSyncService.SyncResult<NewLife.IQC.Entities.Material>> Materials([FromBody] List<MaterialSyncItem> items)
    {
        if (items == null || items.Count == 0)
            return BadRequest(new { code = 400, message = "同步数据不能为空" });

        return Ok(_service.SyncMaterials(items));
    }
}
