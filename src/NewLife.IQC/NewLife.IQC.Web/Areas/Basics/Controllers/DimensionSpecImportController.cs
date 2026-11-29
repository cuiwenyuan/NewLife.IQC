using System;
using System.ComponentModel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 料号尺寸规格导入页（Cube 后台）：下载长表模板、上传、错误行反馈（Doc/20）。
/// </summary>
/// <remarks>
/// 页面是 <see cref="ContentResult"/> 直出自包含 HTML；交互走 <c>/api/dimension-spec</c>，
/// 登录态 Cookie + <see cref="Security.IqcPermission.ConfigurePlan"/> 在服务端兜底。
/// 3000 款料号的标准值用 Excel 长表一次性导入，逐行校验、整批落库。
/// </remarks>
[BasicsArea]
[Menu(69, true, Icon = "fa-table")]
[DisplayName("尺寸规格导入")]
public class DimensionSpecImportController : Controller
{
    /// <summary>渲染导入页面。</summary>
    [EntityAuthorize]
    public IActionResult Index() => Content(PageHtml, "text/html", Encoding.UTF8);

    private const String PageHtml = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>尺寸规格导入 · IQC</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; background: #f4f6f9; color: #1f2937;
         font: 14px/1.6 -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif; }
  .wrap { max-width: 980px; margin: 0 auto; padding: 26px 20px 60px; }
  h1 { font-size: 20px; margin: 0 0 6px; }
  .hint { color: #6b7280; margin: 0 0 18px; font-size: 13px; }
  .card { background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; padding: 18px 20px; margin-bottom: 18px; }
  .card h2 { font-size: 15px; margin: 0 0 12px; }
  button { border: 0; border-radius: 6px; padding: 8px 14px; cursor: pointer; font-size: 13px;
           background: #2563eb; color: #fff; }
  button:hover { background: #1d4ed8; }
  button:disabled { background: #cbd5e1; cursor: not-allowed; }
  button.ghost { background: #eef2f7; color: #374151; }
  button.ghost:hover { background: #e2e8f0; }
  input[type=file] { border: 1px dashed #cbd5e1; border-radius: 8px; padding: 12px; width: 100%; background: #fafbfc; }
  .row { display: flex; gap: 12px; align-items: center; flex-wrap: wrap; }
  .tip { color: #6b7280; font-size: 12px; }
  .msg { padding: 10px 14px; border-radius: 6px; margin-bottom: 14px; font-size: 13px; }
  .msg.ok { background: #ecfdf5; color: #047857; }
  .msg.err { background: #fef2f2; color: #b91c1c; }
  table { width: 100%; border-collapse: collapse; font-size: 13px; }
  th, td { text-align: left; padding: 7px 10px; border-bottom: 1px solid #f1f5f9; }
  th { background: #fafbfc; color: #6b7280; font-weight: 500; font-size: 12px; }
  .empty { color: #9ca3af; padding: 14px 0; font-size: 13px; }
  ol { padding-left: 20px; color: #4b5563; font-size: 13px; }
</style>
</head>
<body>
<div class="wrap">
  <h1>料号尺寸规格导入</h1>
  <p class="hint">
    一行 = 一个料号的一个测量项。公差与「上限/下限」二选一；任一行校验失败则整批不导入。
    按「料号 + 检验项目编码」覆盖更新，重复导入不会产生重复行。
  </p>

  <div class="card">
    <h2>① 下载模板并填写</h2>
    <div class="row">
      <button class="ghost" id="tpl">下载 Excel 模板</button>
      <span class="tip">模板含两行示例与「填写说明」页；示例行请按实际料号与项目编码替换。</span>
    </div>
  </div>

  <div class="card">
    <h2>② 上传导入</h2>
    <input type="file" id="file" accept=".xlsx" />
    <div class="row" style="margin-top:12px">
      <button id="upload" disabled>上传并导入</button>
      <span class="tip" id="fileTip">仅支持 .xlsx，最大 10MB</span>
    </div>
  </div>

  <div id="result"></div>

  <div class="card">
    <h2>填写要点</h2>
    <ol>
      <li>料号、检验项目编码必填；项目须为「测量（Dimension）」类别，料号须已存在于物料主数据。</li>
      <li>公差写 <code>±0.02</code> 或 <code>±5%</code>（百分比按标准值换算）；非对称公差直接写上限、下限。</li>
      <li>上/下限留空表示不设限（判定层跳过该侧），请确认这是预期。</li>
      <li>小数位数默认 2（0~6）；含上限/含下限/启用 留空按「是」处理。</li>
      <li>检具、接受标准留空表示保留测量模板上的原值。</li>
    </ol>
  </div>
</div>

<script>
(function () {
  function $(id) { return document.getElementById(id); }
  function esc(s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }

  $('tpl').addEventListener('click', function () {
    window.location.href = '/api/dimension-spec/template';
  });

  $('file').addEventListener('change', function () {
    var f = $('file').files[0];
    $('upload').disabled = !f;
    $('fileTip').textContent = f ? (f.name + ' · ' + (f.size / 1024).toFixed(1) + ' KB') : '仅支持 .xlsx，最大 10MB';
  });

  function render(d, ok) {
    var html = '<div class="msg ' + (ok ? 'ok' : 'err') + '">' + esc(d.message || (ok ? '导入完成' : '导入失败')) + '</div>';
    if (d.errors && d.errors.length) {
      html += '<div class="card"><h2>错误行（未导入）</h2><table><thead><tr>' +
              '<th>行号</th><th>料号</th><th>项目编码</th><th>原因</th></tr></thead><tbody>' +
              d.errors.map(function (e) {
                return '<tr><td>' + esc(e.rowNo) + '</td><td>' + esc(e.itemCode) + '</td><td>' +
                       esc(e.inspectItemCode) + '</td><td>' + esc(e.message) + '</td></tr>';
              }).join('') + '</tbody></table></div>';
    }
    $('result').innerHTML = html;
  }

  $('upload').addEventListener('click', function () {
    var f = $('file').files[0];
    if (!f) return;
    var btn = $('upload');
    var text = btn.textContent;
    btn.disabled = true; btn.textContent = '导入中…';
    var form = new FormData();
    form.append('file', f);
    fetch('/api/dimension-spec/import', { method: 'POST', credentials: 'same-origin', body: form })
      .then(function (r) {
        return r.json().catch(function () { return {}; }).then(function (b) { return { ok: r.ok, body: b }; });
      })
      .then(function (res) {
        render(res.body, res.ok);
      })
      .catch(function (e) {
        $('result').innerHTML = '<div class="msg err">请求异常：' + esc(e) + '</div>';
      })
      .then(function () { btn.disabled = false; btn.textContent = text; });
  });
})();
</script>
</body>
</html>
""";
}
