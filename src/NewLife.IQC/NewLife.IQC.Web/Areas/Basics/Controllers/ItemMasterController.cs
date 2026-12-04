using System;
using System.ComponentModel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;
using NewLife.IQC.Services;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 物料主数据 Cube 后台维护（替代手工播种，Doc/06 下一步 §2）。
/// 注册 EntityController&lt;ItemMaster&gt; 后由 Cube 自动生成增删改查页面，菜单标签见 [DisplayName]。
/// </summary>
/// <remarks>
/// 三个分类模板指针（<see cref="ItemMaster.DefaultVisualPlanId"/> 等）刻意不在本页编辑：
/// <list type="bullet">
/// <item>它们是指向**具体方案版本行**的指针（Doc/13），裸数字既看不出指向哪一版，也容易填错；</item>
/// <item>直接改会绕过「只有已发布版本才能被绑定」与类别匹配校验，绑到草稿/冻结版本后建单会静默挂起。</item>
/// </list>
/// 列表改用只读关联字段显示三个「方案编码 v版本」；改绑定统一走「方案绑定」页（<c>/Basics/InspectPlanBinding</c>）。
/// 产品族/规格族归属（<see cref="ItemMaster.ProductFamilyId"/> / <see cref="ItemMaster.SpecFamilyId"/>）仍在本页维护。
/// LN 物料组（<see cref="ItemMaster.ItemGroup"/>，Doc/18 P1）随 ERP 同步写入，不在表单编辑；
/// 归族入口见 <see cref="FamilyRecalc"/>（登录后地址栏直达 <c>/Basics/ItemMaster/FamilyRecalc</c>，与自建运维页同模式）。
/// </remarks>
[BasicsArea]
[Menu(60, true, Icon = "fa-cubes")]
[DisplayName("物料主数据")]
public class ItemMasterController : EntityController<ItemMaster>
{
    static ItemMasterController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();

        // 兼容字段表单规则（Doc/09 §11）：SortCode/Deleted/Enabled 兼容列列表页默认隐藏。
        ListFields.RemoveField(nameof(ItemMaster.SortCode));
        ListFields.RemoveField(nameof(ItemMaster.Deleted));
        ListFields.RemoveField(nameof(ItemMaster.Enabled));

        // 列表：三个模板指针用只读字段显示标题（形如 PLAN-VIS v2），不显示裸 Id
        ListFields.RemoveField(nameof(ItemMaster.DefaultVisualPlanId));
        ListFields.RemoveField(nameof(ItemMaster.DefaultFunctionPlanId));
        ListFields.RemoveField(nameof(ItemMaster.DefaultDimensionPlanId));
        ListFields.AddField(nameof(ItemMaster.VisualPlanTitle));
        ListFields.AddField(nameof(ItemMaster.FunctionPlanTitle));
        ListFields.AddField(nameof(ItemMaster.DimensionPlanTitle));

        // 表单：不给直接改指针的入口，避免绕过「只有已发布版本可绑定」的校验（见类注释）
        AddFormFields.RemoveField(nameof(ItemMaster.DefaultVisualPlanId));
        AddFormFields.RemoveField(nameof(ItemMaster.DefaultFunctionPlanId));
        AddFormFields.RemoveField(nameof(ItemMaster.DefaultDimensionPlanId));
        EditFormFields.RemoveField(nameof(ItemMaster.DefaultVisualPlanId));
        EditFormFields.RemoveField(nameof(ItemMaster.DefaultFunctionPlanId));
        EditFormFields.RemoveField(nameof(ItemMaster.DefaultDimensionPlanId));

        // 兼容字段表单规则（Doc/09 §11）：Deleted/Enabled 兼容字段在新增/编辑表单一律移除；
        // Enable 新增移除（默认启用，EntityDefaults/EnableStamp 兜底）、编辑保留供停用流转。
        AddFormFields.RemoveField(nameof(ItemMaster.Deleted));
        AddFormFields.RemoveField(nameof(ItemMaster.Enabled));
        AddFormFields.RemoveField(nameof(ItemMaster.Enable));
        EditFormFields.RemoveField(nameof(ItemMaster.Deleted));
        EditFormFields.RemoveField(nameof(ItemMaster.Enabled));

        // 审计留痕字段规则（Doc/09 §11.5）：Create*/Update* 8 列由 AuditStamp 统一填充——
        // 创建信息不可改、更新信息来自当前用户/IP/时间，新增/编辑表单一律移除。
        foreach (var f in AuditFields.StampFields)
        {
            AddFormFields.RemoveField(f);
            EditFormFields.RemoveField(f);
        }
    }

    /// <summary>渲染重算归族运维页（Doc/18 P1）。</summary>
    /// <returns>自包含 HTML 页面。</returns>
    /// <remarks>
    /// 存量料号的归族入口：ERP 重推物料主数据（带 ItemGroup）后，管理员在本页点一次「重算归族」；
    /// 语义为只填空缺（ProductFamilyId=0），人工已设的归属不被覆盖。映射关系在「物料组映射」页维护。
    /// </remarks>
    [EntityAuthorize]
    public ActionResult FamilyRecalc() => Content(FamilyRecalcHtml, "text/html", Encoding.UTF8);

    /// <summary>执行重算归族：按物料组映射表给空缺料号补产品族（只填空缺，不覆盖人工）。</summary>
    /// <returns>重算统计 JSON。</returns>
    [HttpPost]
    [EntityAuthorize]
    public ActionResult FamilyRecalcPost()
    {
        try
        {
            var result = new MasterDataSyncService().RecalculateItemFamilies();
            return Json(0,
                $"重算完成：待归 {result.Pending}，成功归族 {result.Mapped}，未命中映射 {result.NoMap}（补映射后可再次重算）",
                result);
        }
        catch (Exception ex)
        {
            return Json(500, $"重算失败：{ex.Message}");
        }
    }

    /// <summary>重算归族页面 HTML（内联样式与脚本，与自建运维页同模式）。</summary>
    private const String FamilyRecalcHtml = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>重算归族 · IQC</title>
<style>
  body { margin: 0; background: #f4f6f9; color: #1f2937;
         font: 14px/1.6 -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif; }
  .wrap { max-width: 640px; margin: 0 auto; padding: 40px 20px 60px; }
  h1 { font-size: 20px; margin: 0 0 8px; }
  .hint { color: #6b7280; font-size: 13px; margin: 0 0 20px; }
  .panel { background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; padding: 20px; }
  button { border: 0; border-radius: 6px; padding: 8px 16px; cursor: pointer; font-size: 14px;
           background: #2563eb; color: #fff; }
  button:hover { background: #1d4ed8; }
  button:disabled { background: #cbd5e1; cursor: not-allowed; }
  .msg { margin-top: 14px; font-size: 13px; word-break: break-all; }
  .msg.ok { color: #047857; }
  .msg.err { color: #b91c1c; }
</style>
</head>
<body>
<div class="wrap">
  <h1>重算归族</h1>
  <p class="hint">
    按「物料组映射」表给<b>产品族为空缺</b>的料号自动归属产品族（外观/功能模板随产品族默认）。
    只填空缺、不覆盖人工已设归属；未命中映射的料号保持空缺，补好映射后可再次重算。
    物料组的 ItemGroup 编码由 ERP 同步写入。
  </p>
  <div class="panel">
    <button id="go">重算归族</button>
    <div class="msg" id="msg"></div>
  </div>
</div>
<script>
(function () {
  var btn = document.getElementById('go');
  var msg = document.getElementById('msg');
  btn.addEventListener('click', function () {
    if (!confirm('按物料组映射表重算归族？只填空缺，不覆盖人工归属。')) return;
    btn.disabled = true; btn.textContent = '重算中…';
    msg.className = 'msg'; msg.textContent = '';
    fetch('/Basics/ItemMaster/FamilyRecalcPost', {
      method: 'POST', credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' }, body: '{}'
    }).then(function (r) { return r.json(); }).then(function (d) {
      msg.className = 'msg ' + (d.code === 0 ? 'ok' : 'err');
      msg.textContent = d.message || ('HTTP 完成');
    }).catch(function (e) {
      msg.className = 'msg err';
      msg.textContent = '请求异常：' + e;
    }).then(function () { btn.disabled = false; btn.textContent = '重算归族'; });
  });
})();
</script>
</body>
</html>
""";
}
