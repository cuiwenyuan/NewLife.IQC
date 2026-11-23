using System;
using Microsoft.AspNetCore.Http;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 缺陷照片上传请求（multipart/form-data），对应 Doc/04「逐件级 + 可多张」与 Doc/09 P1-2。
/// 关联维度 = 检验单 + 检验项 + 第几件（与数据模型 <see cref="NewLife.IQC.Entities.DefectPhoto"/> 一致）。
/// </summary>
public class DefectPhotoUploadDto
{
    /// <summary>检验单号（业务号，如 IQC-20260808-001）。</summary>
    public String OrderNo { get; set; }

    /// <summary>检验项名称（用于解析 ItemID；与提交时一致）。</summary>
    public String ItemName { get; set; }

    /// <summary>第几件（1..N）。</summary>
    public Int32 PieceNo { get; set; }

    /// <summary>缺陷描述（可选）。</summary>
    public String Description { get; set; }

    /// <summary>
    /// 照片类型：Defect 缺陷 / Package 包装 / Label 标签 / Batch 整批（可空，空按 Defect 处理）。
    /// 现场一张单里既有「坏在哪」，也有「外箱破了」「标签贴错」的证据，混在一起后续没法按问题分层统计。
    /// </summary>
    public String PhotoType { get; set; }

    /// <summary>图片文件（jpg/png/gif/webp/bmp，≤ 10MB）。</summary>
    public IFormFile File { get; set; }
}

/// <summary>
/// 缺陷照片元数据（不含图片字节）。
/// </summary>
public class DefectPhotoDto
{
    /// <summary>照片编号。</summary>
    public Int32 Id { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>检验项名称。</summary>
    public String ItemName { get; set; }

    /// <summary>第几件。</summary>
    public Int32 PieceNo { get; set; }

    /// <summary>同一件内第几张（从 1 递增）。</summary>
    public Int32 SeqInPiece { get; set; }

    /// <summary>照片类型：Defect/Package/Label/Batch。</summary>
    public String PhotoType { get; set; }

    /// <summary>原始文件名。</summary>
    public String FileName { get; set; }

    /// <summary>相对路径（相对应用基目录）。</summary>
    public String FilePath { get; set; }

    /// <summary>取图 URL（GET /api/defect-photo/{id}/file）。</summary>
    public String Url { get; set; }

    /// <summary>上传人（服务端按登录用户留痕）。</summary>
    public String CreateUserName { get; set; }

    /// <summary>上传时间。</summary>
    public DateTime CreateTime { get; set; }
}
