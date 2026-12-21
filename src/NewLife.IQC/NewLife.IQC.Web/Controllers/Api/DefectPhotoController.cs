using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;

using NewLife.Cube;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 缺陷照片接口（对应 Doc/04「逐件级 + 可多张」）。
/// </summary>
/// <remarks>
/// 关联维度 = 检验单 + 检验项 + 第几件（与数据模型 <see cref="DefectPhoto"/> 一致）。
/// 照片落本地磁盘 <c>App_Data/DefectPhotos/{orderId}/{itemId}/</c>，库内仅存相对路径，取图走 <c>GET /api/defect-photo/{id}/file</c>。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/defect-photo")]
public class DefectPhotoController : ControllerBase
{
    private static readonly String[] AllowedExt = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp" };
    private const Int64 MaxFileBytes = 10 * 1024 * 1024; // 10MB

    /// <summary>照片类型词表（Doc/04 §缺陷照片）：缺陷本体 / 包装 / 标签 / 整批。</summary>
    private static readonly String[] PhotoTypes = { "Defect", "Package", "Label", "Batch" };

    /// <summary>未指定类型时的默认值（与 DB 默认值 DF_..._PhotoType 一致）。</summary>
    private const String DefaultPhotoType = "Defect";

    private static String PhotoRoot => Path.Combine(AppContext.BaseDirectory, "App_Data", "DefectPhotos");

    private static readonly Dictionary<String, String> MimeMap = new()
    {
        { ".jpg", "image/jpeg" }, { ".jpeg", "image/jpeg" }, { ".png", "image/png" },
        { ".gif", "image/gif" }, { ".webp", "image/webp" }, { ".bmp", "image/bmp" }
    };

    /// <summary>
    /// 上传一张缺陷照片（multipart/form-data）。
    /// </summary>
    /// <param name="dto">上传表单，含检验单号、检验项名称、件号与图片文件。</param>
    /// <returns>上传成功返回照片摘要（含取图 URL）；参数/文件不合法返回 400，单号不存在返回 404。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<DefectPhotoDto> Post([FromForm] DefectPhotoUploadDto dto)
    {
        if (dto == null || dto.File == null || dto.File.Length == 0)
            return BadRequest(new ApiError { Code = 400, Message = "请选择要上传的照片文件" });
        if (String.IsNullOrWhiteSpace(dto.OrderNo))
            return BadRequest(new ApiError { Code = 400, Message = "OrderNo 不能为空" });
        if (String.IsNullOrWhiteSpace(dto.ItemName))
            return BadRequest(new ApiError { Code = 400, Message = "ItemName 不能为空" });
        if (dto.PieceNo < 1)
            return BadRequest(new ApiError { Code = 400, Message = "PieceNo 必须为正整数" });

        var order = InspectionOrder.FindByOrderNo(dto.OrderNo);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {dto.OrderNo} 不存在" });

        // 已审核锁定（处置完成）的单不再接受照片：判定与报告已定稿，追加证据会与报告/留痕脱节。
        // 现场若要补证据应走复检流程开新单，而不是往锁定单上塞文件。
        if (order.IsLocked)
            return Conflict(new ApiError { Code = 409, Message = $"检验单 {dto.OrderNo} 已审核锁定，不能追加缺陷照片；如需补充请走复检流程" });

        var item = InspectOrderItem.FindByOrderIDAndItemName(order.Id, dto.ItemName);
        if (item == null)
            return BadRequest(new ApiError { Code = 400, Message = $"检验单 {dto.OrderNo} 下未找到检验项「{dto.ItemName}」" });

        // 照片类型归一：空 → Defect；大小写不敏感匹配词表；非法值直接 400，
        // 免得脏值进库后按类型统计时分不出桶（历史数据里该列只有默认值，不受影响）
        var photoType = String.IsNullOrWhiteSpace(dto.PhotoType) ? DefaultPhotoType : dto.PhotoType.Trim();
        var matchedType = PhotoTypes.FirstOrDefault(t => String.Equals(t, photoType, StringComparison.OrdinalIgnoreCase));
        if (matchedType == null)
            return BadRequest(new ApiError { Code = 400, Message = $"不支持的照片类型：{photoType}（允许 {String.Join("/", PhotoTypes)}）" });

        var ext = Path.GetExtension(dto.File.FileName)?.ToLowerInvariant() ?? "";
        if (!AllowedExt.Contains(ext))
            return BadRequest(new ApiError { Code = 400, Message = $"不支持的图片格式：{ext}（允许 {String.Join("/", AllowedExt)}）" });
        if (dto.File.Length > MaxFileBytes)
            return BadRequest(new ApiError { Code = 400, Message = "图片不能超过 10MB" });

        // 同一件内第几张：取当前最大序号 + 1
        var existing = DefectPhoto.FindAllByOrderItemPiece(order.Id, item.Id, dto.PieceNo);
        var seq = existing.Count == 0 ? 1 : existing.Max(p => p.SeqInPiece) + 1;

        var dir = Path.Combine(PhotoRoot, order.Id.ToString(), item.Id.ToString());
        Directory.CreateDirectory(dir);
        var storedName = $"{dto.PieceNo}_{seq}{ext}";
        var fullPath = Path.Combine(dir, storedName);

        using (var fs = System.IO.File.Create(fullPath))
        {
            dto.File.CopyTo(fs);
        }

        var relPath = Path.Combine("App_Data", "DefectPhotos", order.Id.ToString(), item.Id.ToString(), storedName);
        var entity = new DefectPhoto
        {
            OrderId = order.Id,
            ItemId = item.Id,
            PieceNo = dto.PieceNo,
            SeqInPiece = seq,
            PhotoType = matchedType,
            FileName = dto.File.FileName,
            FilePath = relPath
        };
        entity.Insert();

        return Ok(ToDto(entity, dto.OrderNo, item.ItemName));
    }

    /// <summary>
    /// 按检验单（可选 + 检验项 + 第几件）查询照片列表。
    /// </summary>
    /// <param name="orderNo">检验单号，必填。</param>
    /// <param name="itemName">检验项名称，为空表示不过滤。</param>
    /// <param name="pieceNo">件号，为空表示不过滤。</param>
    /// <param name="photoType">照片类型，为空表示不过滤（供录入页按类型分组回显）。</param>
    /// <returns>照片摘要列表；单号为空返回 400，单号不存在返回 404。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<List<DefectPhotoDto>> Get([FromQuery] String orderNo, [FromQuery] String itemName, [FromQuery] Int32? pieceNo, [FromQuery] String photoType = null)
    {
        if (String.IsNullOrWhiteSpace(orderNo))
            return BadRequest(new ApiError { Code = 400, Message = "orderNo 不能为空" });

        var order = InspectionOrder.FindByOrderNo(orderNo);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {orderNo} 不存在" });

        var itemIds = String.IsNullOrWhiteSpace(itemName)
            ? null
            : InspectOrderItem.FindAllByOrderIDAndItemName(order.Id, itemName)
                .Select(i => i.Id).ToList();

        var list = DefectPhoto.Search(order.Id, itemIds, pieceNo, photoType).ToList();
        // 一批照片只查一次检验项名称字典，避免每张缩略图一次 FindById
        var names = InspectOrderItem.Finder.FindNamesByIds(list.Select(p => p.ItemId).Distinct().ToList());
        return Ok(list.Select(p => ToDto(p, orderNo, names.TryGetValue(p.ItemId, out var name) ? name : null)).ToList());
    }

    /// <summary>
    /// 取照片字节（供前端缩略图/原图展示）。
    /// </summary>
    /// <param name="id">照片记录 Id。</param>
    /// <returns>图片文件流；记录不存在、路径越界或文件丢失返回 404。</returns>
    [HttpGet("{id}/file")]
    [IqcPermission(IqcPermission.EnterResult)]
    public IActionResult File(Int32 id)
    {
        var p = DefectPhoto.FindById(id);
        if (p == null) return NotFound(new ApiError { Code = 404, Message = "照片不存在" });

        // FilePath 是相对 AppContext.BaseDirectory 的库内路径，可能被污染为 ../ 越界。
        // 仍按原基准拼接，但规范化后必须落在 PhotoRoot 内，防止读取上传目录之外的文件。
        var root = Path.GetFullPath(PhotoRoot);
        var full = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, p.FilePath ?? String.Empty));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return NotFound(new ApiError { Code = 404, Message = "照片路径无效" });
        if (!System.IO.File.Exists(full))
            return NotFound(new ApiError { Code = 404, Message = "照片文件已丢失" });

        var ext = Path.GetExtension(full).ToLowerInvariant();
        var mime = MimeMap.TryGetValue(ext, out var m) ? m : "application/octet-stream";
        return PhysicalFile(full, mime);
    }

    private static DefectPhotoDto ToDto(DefectPhoto p, String orderNo, String itemName)
    {
        return new DefectPhotoDto
        {
            Id = p.Id,
            OrderNo = orderNo,
            ItemName = itemName,
            PieceNo = p.PieceNo,
            SeqInPiece = p.SeqInPiece,
            PhotoType = p.PhotoType,
            FileName = p.FileName,
            FilePath = p.FilePath,
            Url = $"/api/defect-photo/{p.Id}/file",
            CreateUserName = p.CreateUserName,
            CreateTime = p.CreateTime
        };
    }
}
