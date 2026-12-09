using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using NewLife.IQC.Entities;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>供应商联系人的保存意图（新增时 <see cref="Id"/> 传 0）。</summary>
public class SupplierContactInput
{
    /// <summary>联系人行 Id；0 表示新增。</summary>
    public Int32 Id { get; set; }

    /// <summary>所属供应商编码（必填，须存在于供应商主数据）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>联系人姓名（必填）。</summary>
    public String ContactName { get; set; }

    /// <summary>邮箱（发报告用；主联系人必填）。</summary>
    public String Email { get; set; }

    /// <summary>电话。</summary>
    public String Phone { get; set; }

    /// <summary>是否主联系人（每个供应商最多一个）。</summary>
    public Boolean IsPrimary { get; set; }

    /// <summary>是否启用；停用的联系人不会被报告发送选中。</summary>
    public Boolean Enable { get; set; } = true;
}

/// <summary>供应商联系人的保存结果。</summary>
public class SupplierContactSaveResult
{
    /// <summary>落库后的联系人行。</summary>
    public SupplierContact Contact { get; set; }

    /// <summary>附带说明（自动设主联系人、主联系人移交、暂无可用主联系人等）。</summary>
    public String Message { get; set; }
}

/// <summary>单个供应商的联系人统计（供列表展示「有没有可用主联系人」）。</summary>
public class SupplierContactStats
{
    /// <summary>联系人数（含停用）。</summary>
    public Int32 Total { get; set; }

    /// <summary>启用联系人数。</summary>
    public Int32 EnabledCount { get; set; }

    /// <summary>主联系人姓名（无则空串）。</summary>
    public String PrimaryName { get; set; } = String.Empty;

    /// <summary>主联系人邮箱（无则空串）。</summary>
    public String PrimaryEmail { get; set; } = String.Empty;

    /// <summary>是否存在「可用」主联系人（启用且有邮箱）。报告发送依赖它。</summary>
    public Boolean HasUsablePrimary { get; set; }
}

/// <summary>
/// 供应商联系人维护（FR-00 / B3 配套）：本地质量数据，主数据同步不会覆盖。
/// </summary>
/// <remarks>
/// <para>
/// 报告发送的收件人默认取本表的主联系人邮箱（<see cref="ReportSendService"/> 自动解析），
/// 因此这里有三条硬规则，避免「页面上看着配了，发送时告警没有收件人」：
/// </para>
/// <list type="bullet">
/// <item><b>供应商必须存在</b>：拼错编码的联系人等于孤儿数据，报告永远匹配不上；</item>
/// <item><b>主联系人必须启用且有邮箱</b>：发报告要靠它，停用/无邮箱的主联系人等于没有；</item>
/// <item><b>一个供应商最多一个主联系人</b>：设新的会自动把旧的降级，不会出现两个主联系人抢收件人。</item>
/// </list>
/// <para>
/// 另外做两处「顺手兜底」：首次新增（该供应商还没有任何联系人）自动设为主联系人；
/// 主联系人被停用、清空邮箱或删除时，自动把主联系人移交给其它可用的启用联系人（没有候选就留空并给出提示）。
/// </para>
/// <para>
/// 写操作后必须清 <see cref="SupplierContact"/> 实体缓存：<c>FindAllBySupplierCode</c> 走缓存，
/// 不清的话录入页/报告页会继续看到旧联系人。
/// </para>
/// </remarks>
public class SupplierContactService
{
    #region 查询
    /// <summary>按关键字（编码 / 名称，模糊）分页取供应商，供左侧列表选择。</summary>
    /// <remarks>
    /// 2026-12-09 起左侧列表走服务端分页：供应商主数据由 ERP 同步，量级与料号同属「大数据量」，
    /// 整表返回会拖垮浏览器。关键字下沉 SQL，FindCount + FindAll(skip/take) 只回当页。
    /// </remarks>
    /// <param name="keyword">关键字，空表示全部。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">页大小。</param>
    /// <param name="total">命中总数。</param>
    /// <returns>当前页供应商，按编码排序。</returns>
    public IList<Supplier> GetSuppliers(String keyword, Int32 pageIndex, Int32 pageSize, out Int32 total)
        => Supplier.Finder.SearchPaged(keyword, pageIndex, pageSize, out total);

    /// <summary>取某供应商的全部联系人（含停用），主联系人在前。</summary>
    /// <param name="supplierCode">供应商编码。</param>
    /// <returns>联系人列表。</returns>
    public IList<SupplierContact> GetContacts(String supplierCode)
    {
        if (supplierCode.IsNullOrWhiteSpace()) return [];

        // 列表要「刚保存就能看到」，故先清缓存再取（与报告发送同一取舍）
        SupplierContact.Meta.Cache.Clear(null, true);

        return SupplierContact.Finder.FindAllBySupplierCode(supplierCode.Trim())?
            .OrderByDescending(e => e.IsPrimary)
            .ThenBy(e => e.SortCode)
            .ThenBy(e => e.Id)
            .ToList() ?? [];
    }

    /// <summary>汇总指定供应商的联系人情况（用于列表红黄提示）。</summary>
    /// <remarks>只统计当前页供应商，不再整表扫联系人；写操作后的缓存仍需清，保证「刚保存就能看到」。</remarks>
    /// <param name="supplierCodes">当前页供应商编码；空集合返回空字典。</param>
    /// <returns>键为供应商编码。</returns>
    public IDictionary<String, SupplierContactStats> GetStats(IEnumerable<String> supplierCodes)
    {
        SupplierContact.Meta.Cache.Clear(null, true);

        var codes = supplierCodes?.Where(e => !e.IsNullOrEmpty()).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
        if (codes.Count == 0) return new Dictionary<String, SupplierContactStats>(StringComparer.OrdinalIgnoreCase);

        return SupplierContact.Finder.FindAllBySupplierCodes(codes)
            .Where(e => !e.SupplierCode.IsNullOrEmpty())
            .GroupBy(e => e.SupplierCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g =>
            {
                var primary = g.FirstOrDefault(e => e.IsPrimary);
                return new SupplierContactStats
                {
                    Total = g.Count(),
                    EnabledCount = g.Count(e => e.Enable != false),
                    PrimaryName = primary?.ContactName ?? String.Empty,
                    PrimaryEmail = primary?.Email ?? String.Empty,
                    HasUsablePrimary = primary != null && primary.Enable != false && !primary.Email.IsNullOrWhiteSpace()
                };
            }, StringComparer.OrdinalIgnoreCase);
    }
    #endregion

    #region 保存
    /// <summary>新增或更新一个联系人。</summary>
    /// <param name="input">保存意图。</param>
    /// <returns>落库结果与附带说明。</returns>
    /// <exception cref="IqcBusinessException">校验不通过（供应商不存在、姓名缺失、邮箱非法、主联系人条件不满足等）。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public SupplierContactSaveResult Save(SupplierContactInput input)
    {
        if (input == null) throw new IqcBusinessException("联系人信息不能为空");

        var supplierCode = input.SupplierCode?.Trim();
        if (supplierCode.IsNullOrEmpty()) throw new IqcBusinessException("供应商编码不能为空");
        if (input.ContactName.IsNullOrWhiteSpace()) throw new IqcBusinessException("联系人姓名不能为空");

        // 供应商必须是主数据里已有的编码，否则报告永远匹配不到这个联系人
        var supplier = Supplier.Finder.FindByCode(supplierCode);
        if (supplier == null) throw new IqcBusinessException($"供应商编码 {supplierCode} 不在供应商主数据中，请先维护供应商");

        var email = input.Email?.Trim();
        if (!email.IsNullOrEmpty() && !IsEmail(email)) throw new IqcBusinessException($"邮箱格式不正确：{email}");

        var enable = input.Enable;
        var isPrimary = input.IsPrimary;

        if (isPrimary && email.IsNullOrEmpty())
            throw new IqcBusinessException("主联系人必须填邮箱（报告发送要用它作收件人）");
        if (isPrimary && !enable)
            throw new IqcBusinessException("停用的联系人不能设为主联系人");

        var entity = input.Id > 0 ? SupplierContact.FindById(input.Id) : null;
        if (input.Id > 0 && entity == null) throw new IqcBusinessException($"联系人 {input.Id} 不存在");
        if (entity != null && !String.Equals(entity.SupplierCode, supplierCode, StringComparison.OrdinalIgnoreCase))
            throw new IqcBusinessException("不能把联系人改到别的供应商下；请在新供应商下重新添加，然后删除原记录");

        var message = String.Empty;
        var dal = SupplierContact.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var siblings = SupplierContact.Finder.FindAllBySupplierCode(supplierCode)?
                .Where(e => e.Id != (entity?.Id ?? 0))
                .ToList() ?? [];

            // 首个联系人自动当主联系人：否则新维护的供应商一定处于「没有收件人」状态
            if (entity == null && siblings.All(e => !e.IsPrimary) && !isPrimary)
            {
                isPrimary = true;
                message = "该供应商还没有联系人，已自动设为主联系人";
            }

            if (isPrimary)
            {
                var downgraded = 0;
                foreach (var sibling in siblings.Where(e => e.IsPrimary))
                {
                    sibling.IsPrimary = false;
                    sibling.Update();
                    downgraded++;
                }
                if (downgraded > 0)
                    message = message.IsNullOrEmpty()
                        ? $"原主联系人已自动取消（共 {downgraded} 个）"
                        : $"{message}；原主联系人已自动取消（共 {downgraded} 个）";
            }

            var created = entity == null;
            // 改前快照（仅更新场景）：联系人邮箱/主联系人变更直接影响报告发给谁，必须可追溯
            var beforeChange = created ? null : ChangeLogService.Snapshot(entity, ChangeLogService.ObjectSupplierContact);

            entity ??= new SupplierContact { SupplierCode = supplierCode };
            entity.ContactName = input.ContactName.Trim();
            entity.Email = email;
            entity.Phone = input.Phone?.Trim();
            entity.IsPrimary = isPrimary;
            entity.Enable = enable;
            entity.Deleted = 0;
            entity.Enabled = 1;
            if (created) entity.Insert();
            else entity.Update();

            if (beforeChange != null)
                new ChangeLogService().Diff(ChangeLogService.ObjectSupplierContact, entity.Id.ToString(), beforeChange, entity);

            // 这一行原本是主联系人、现在被降级/停用/清空邮箱 → 把主联系人移交出去，别让供应商变成「无收件人」
            if (created == false && !isPrimary)
            {
                var handover = HandoverPrimary(supplierCode, entity.Id, siblings);
                if (!handover.IsNullOrEmpty())
                    message = message.IsNullOrEmpty() ? handover : $"{message}；{handover}";
            }

            dal.Commit();

            SupplierContact.Meta.Cache.Clear(null, true);

            return new SupplierContactSaveResult { Contact = entity, Message = message };
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }
    #endregion

    #region 删除
    /// <summary>删除一个联系人；若删的是主联系人，自动移交给其它可用联系人。</summary>
    /// <param name="id">联系人行 Id。</param>
    /// <returns>说明文案；联系人不存在时返回 <c>null</c>。</returns>
    public String Delete(Int32 id)
    {
        var entity = SupplierContact.FindById(id);
        if (entity == null) return null;

        var supplierCode = entity.SupplierCode;
        var wasPrimary = entity.IsPrimary;
        var message = "已删除";

        var summary = $"{entity.ContactName} / {entity.Email ?? "(无邮箱)"} / {(entity.IsPrimary ? "主联系人" : "普通")}";
        var beforeChange = ChangeLogService.Snapshot(entity, ChangeLogService.ObjectSupplierContact);

        // 必须在 Delete 之前把兄弟行取出来：FindAllBySupplierCode 走缓存，
        // 删完再取很可能仍拿到已删的那一行（缓存要到提交后才清），移交会把主联系人设到不存在的行上。
        var siblings = SupplierContact.Finder.FindAllBySupplierCode(supplierCode)?
            .Where(e => e.Id != entity.Id)
            .ToList() ?? [];

        var dal = SupplierContact.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            entity.Delete();

            // 删行后再 diff 已无对象可比，直接记一条整对象事件（旧值存摘要）
            var changes = new ChangeLogService();
            changes.WriteDelete(ChangeLogService.ObjectSupplierContact, entity.Id.ToString(), summary);
            foreach (var field in beforeChange.Where(e => !e.Value.IsNullOrEmpty()))
                changes.Write(ChangeLogService.ObjectSupplierContact, entity.Id.ToString(), field.Key, field.Value, "(已删除)");

            if (wasPrimary)
            {
                var handover = HandoverPrimary(supplierCode, entity.Id, siblings);
                if (!handover.IsNullOrEmpty()) message = $"已删除；{handover}";
            }

            dal.Commit();

            SupplierContact.Meta.Cache.Clear(null, true);

            return message;
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }
    #endregion

    #region 辅助
    /// <summary>把主联系人移交给该供应商第一个「启用且有邮箱」的联系人。</summary>
    /// <param name="supplierCode">供应商编码。</param>
    /// <param name="excludeId">排除的联系人 Id（被改/被删的那一行）。</param>
    /// <param name="siblings">已知的兄弟行（可空，空则重新查）。</param>
    /// <returns>说明文案；没有候选时返回「暂无可用主联系人」提示。</returns>
    private static String HandoverPrimary(String supplierCode, Int32 excludeId, IList<SupplierContact> siblings)
    {
        var list = siblings ?? SupplierContact.Finder.FindAllBySupplierCode(supplierCode)?.ToList() ?? [];

        var candidate = list
            .Where(e => e.Id != excludeId && e.Enable != false && !e.Email.IsNullOrWhiteSpace())
            .OrderBy(e => e.SortCode)
            .ThenBy(e => e.Id)
            .FirstOrDefault();

        if (candidate == null)
            return "该供应商暂无可用主联系人，报告发送将无法自动解析收件人";

        candidate.IsPrimary = true;
        candidate.Update();

        return $"主联系人已转给 {candidate.ContactName}";
    }

    /// <summary>邮箱格式校验（够用即可：本地部分@域名.后缀，不接受空格与多个 @）。</summary>
    /// <param name="email">待校验邮箱。</param>
    /// <returns>是否合法。</returns>
    public static Boolean IsEmail(String email)
        => !email.IsNullOrWhiteSpace()
           && Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.IgnoreCase);
    #endregion
}
