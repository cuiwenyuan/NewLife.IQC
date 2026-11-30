using System;
using System.ComponentModel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 料号尺寸规格维护页（Cube 后台）：从料号复制、单料号导出、长表 Excel 导入（Doc/20）。
/// </summary>
/// <remarks>
/// 页面是 <see cref="ContentResult"/> 直出自包含 HTML；交互走 <c>/api/dimension-spec</c>，
/// 登录态 Cookie + <see cref="Security.IqcPermission.ConfigurePlan"/> 在服务端兜底。
/// 三种批量路径：复制（源料号→多目标）、导出（改料号/数值后再导入）、Excel 长表整表导入。
/// </remarks>
[BasicsArea]
[Menu(69, true, Icon = "fa-table")]
[DisplayName("尺寸规格导入")]
public class DimensionSpecImportController : Controller
{
    /// <summary>渲染维护页面。</summary>
    [EntityAuthorize]
    public IActionResult Index() => Content(PageHtml, "text/html", Encoding.UTF8);

    private const String PageHtml = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>尺寸规格维护 · IQC</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; background: #f4f6f9; color: #1f2937;
         font: 14px/1.6 -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif; }
  .wrap { max-width: 1080px; margin: 0 auto; padding: 26px 20px 60px; }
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
  input[type=text], select, textarea { border: 1px solid #d1d5db; border-radius: 6px; padding: 6px 9px;
                               font-size: 13px; background: #fff; color: #1f2937; }
  textarea { width: 100%; min-height: 74px; resize: vertical; }
  .row { display: flex; gap: 12px; align-items: center; flex-wrap: wrap; }
  .field { display: flex; flex-direction: column; gap: 4px; }
  .field > label { font-size: 12px; color: #6b7280; }
  .tip { color: #6b7280; font-size: 12px; }
  .msg { padding: 10px 14px; border-radius: 6px; margin-bottom: 14px; font-size: 13px; }
  .msg.ok { background: #ecfdf5; color: #047857; }
  .msg.err { background: #fef2f2; color: #b91c1c; }
  table { width: 100%; border-collapse: collapse; font-size: 13px; }
  th, td { text-align: left; padding: 7px 10px; border-bottom: 1px solid #f1f5f9; }
  th { background: #fafbfc; color: #6b7280; font-weight: 500; font-size: 12px; }
  .empty { color: #9ca3af; padding: 14px 0; font-size: 13px; }
  ol { padding-left: 20px; color: #4b5563; font-size: 13px; }
  .pick { max-height: 300px; overflow: auto; border: 1px solid #e5e7eb; border-radius: 6px; margin-top: 10px; }
  .pick table { font-size: 12px; }
  .pick th { position: sticky; top: 0; z-index: 1; }
  .num { text-align: right; font-family: Consolas, monospace; }
</style>
</head>
<body>
<div class="wrap">
  <h1>料号尺寸规格维护</h1>
  <p class="hint">
    三条批量路径：<b>从料号复制</b>（源→多目标，可勾项目/选冲突策略/连带测量模板）、
    <b>导出再导入</b>（改料号或数值后上传）、<b>长表整表导入</b>。
    一行 = 一料号一测量项；任一行校验失败则整批不落库。
  </p>

  <div class="card">
    <h2>① 从料号复制（推荐：同类料号批量派生）</h2>
    <div class="row">
      <div class="field">
        <label>源料号（提供规格）</label>
        <select id="src"><option value="">加载中…</option></select>
      </div>
      <div class="field">
        <label>冲突策略（目标已有该测量项时）</label>
        <select id="strategy">
          <option value="Skip">跳过（保留目标原值）</option>
          <option value="Overwrite">覆盖（用源值改写）</option>
          <option value="Error">报错（整批取消）</option>
        </select>
      </div>
      <label class="tip"><input type="checkbox" id="withPlan" checked /> 连带复制测量模板</label>
    </div>

    <div id="pickWrap" class="pick" style="display:none">
      <table>
        <thead><tr><th>复制</th><th>项目编码</th><th>项目名称</th><th>标准值</th><th>上限</th><th>下限</th><th>单位</th><th>启用</th></tr></thead>
        <tbody id="pickRows"></tbody>
      </table>
      <div class="row" style="padding:8px 10px">
        <button class="ghost" id="pickAll">全选</button>
        <button class="ghost" id="pickNone">全不选</button>
        <span class="tip" id="pickTip"></span>
      </div>
    </div>

    <div class="field" style="margin-top:12px">
      <label>目标料号（可粘贴多个，逗号 / 分号 / 空格 / 换行分隔）</label>
      <textarea id="targets" placeholder="例如：M001, M002，M003&#10;M004"></textarea>
    </div>
    <div class="row" style="margin-top:10px">
      <button id="doCopy" disabled>复制到目标料号</button>
      <span class="tip" id="copyTip">先选源料号并填写目标料号</span>
    </div>
  </div>

  <div class="card">
    <h2>② 导出单料号规格（改料号 / 数值后再走③导入）</h2>
    <div class="row">
      <div class="field">
        <label>料号</label>
        <input type="text" id="expItem" placeholder="输入已有规格的料号" />
      </div>
      <button class="ghost" id="doExport" disabled>导出 Excel</button>
      <span class="tip">导出表可直接把「料号」列改成新料号、调整标准值后上传导入。</span>
    </div>
  </div>

  <div class="card">
    <h2>③ 长表 Excel 整表导入</h2>
    <div class="row">
      <button class="ghost" id="tpl">下载空白模板</button>
      <span class="tip">模板含两行示例与「填写说明」页；示例行请按实际料号与项目编码替换。</span>
    </div>
    <input type="file" id="file" accept=".xlsx" style="margin-top:12px" />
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
      <li>连带复制测量模板时，写入的是<b>源料号实际生效的模板</b>（含从规格族继承的情况），确保目标与源用同一份测量模板。</li>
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
  var sources = [];

  function showMsg(html, ok) {
    $('result').innerHTML = '<div class="msg ' + (ok ? 'ok' : 'err') + '">' + html + '</div>';
  }

  function loadSources() {
    fetch('/api/dimension-spec/sources', { credentials: 'same-origin' })
      .then(function (r) { return r.ok ? r.json() : []; })
      .then(function (d) {
        sources = d || [];
        $('src').innerHTML = sources.length
          ? '<option value="">（请选择源料号）</option>' + sources.map(function (s) {
              return '<option value="' + esc(s.itemCode) + '">' + esc(s.itemCode) +
                     (s.itemName ? ' · ' + esc(s.itemName) : '') + '（' + s.specCount + ' 项' +
                     (s.dimensionPlanTitle ? '，模板 ' + esc(s.dimensionPlanTitle) : '') + '）</option>';
            }).join('')
          : '<option value="">（还没有料号配置了规格）</option>';
        syncCopyBtn();
      })
      .catch(function () { $('src').innerHTML = '<option value="">加载失败</option>'; });
  }

  function loadRows(code) {
    if (!code) { $('pickWrap').style.display = 'none'; return; }
    fetch('/api/dimension-spec/rows?itemCode=' + encodeURIComponent(code), { credentials: 'same-origin' })
      .then(function (r) { return r.ok ? r.json() : []; })
      .then(function (d) {
        var rows = d || [];
        $('pickRows').innerHTML = rows.map(function (x) {
          return '<tr><td><input type="checkbox" class="pickItem" value="' + esc(x.inspectItemCode) + '" checked /></td>' +
                 '<td>' + esc(x.inspectItemCode) + '</td><td>' + esc(x.itemName || '') + '</td>' +
                 '<td class="num">' + esc(x.stdValue) + '</td><td class="num">' + esc(x.upperLimit) + '</td>' +
                 '<td class="num">' + esc(x.lowerLimit) + '</td><td>' + esc(x.unit || '') + '</td>' +
                 '<td>' + (x.enable ? '是' : '<span style="color:#b91c1c">否</span>') + '</td></tr>';
        }).join('') || '<tr><td colspan="8" class="empty">该料号没有规格行</td></tr>';
        $('pickWrap').style.display = '';
        $('pickTip').textContent = '共 ' + rows.length + ' 项，默认全选；停用的行不被复制。';
        syncCopyBtn();
      })
      .catch(function () { showMsg('读取源规格失败', false); });
  }

  function checkedItems() {
    var arr = [];
    Array.prototype.forEach.call(document.querySelectorAll('.pickItem:checked'), function (c) { arr.push(c.value); });
    return arr;
  }

  function syncCopyBtn() {
    $('doCopy').disabled = !$('src').value || !$('targets').value.trim();
    $('copyTip').textContent = $('doCopy').disabled ? '先选源料号并填写目标料号' :
      '将复制 ' + checkedItems().length + ' 项到 ' + ($('targets').value.split(/[,，;；\s]+/).filter(Boolean).length) + ' 个目标';
  }

  $('src').addEventListener('change', function () { loadRows($('src').value); syncCopyBtn(); });
  $('targets').addEventListener('input', syncCopyBtn);
  $('pickAll').addEventListener('click', function () {
    Array.prototype.forEach.call(document.querySelectorAll('.pickItem'), function (c) { c.checked = true; }); syncCopyBtn();
  });
  $('pickNone').addEventListener('click', function () {
    Array.prototype.forEach.call(document.querySelectorAll('.pickItem'), function (c) { c.checked = false; }); syncCopyBtn();
  });

  $('doCopy').addEventListener('click', function () {
    var btn = $('doCopy'); var text = btn.textContent;
    btn.disabled = true; btn.textContent = '复制中…';
    fetch('/api/dimension-spec/copy', {
      method: 'POST', credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        sourceItemCode: $('src').value,
        targetItemCodes: $('targets').value,
        inspectItemCodes: checkedItems(),
        strategy: $('strategy').value,
        copyDimensionPlan: $('withPlan').checked
      })
    }).then(function (r) {
      return r.json().catch(function () { return {}; }).then(function (b) { return { ok: r.ok, body: b }; });
    }).then(function (res) {
      if (res.ok) {
        var d = res.body;
        showMsg('<b>' + esc(d.message) + '</b>' + (d.errors && d.errors.length ? '<br />' + esc(d.errors.join('；')) : ''), true);
      } else {
        var e = res.body;
        if (e.errors && e.errors.length) showMsg('<b>' + esc(e.message || '复制失败') + '</b><br />' + esc(e.errors.join('；')), false);
        else showMsg(esc(e.message || '复制失败'), false);
      }
    }).catch(function (e) { showMsg('请求异常：' + esc(e), false); })
      .then(function () { btn.disabled = false; btn.textContent = text; syncCopyBtn(); });
  });

  $('expItem').addEventListener('input', function () { $('doExport').disabled = !$('expItem').value.trim(); });
  $('doExport').addEventListener('click', function () {
    window.location.href = '/api/dimension-spec/export?itemCode=' + encodeURIComponent($('expItem').value.trim());
  });

  $('tpl').addEventListener('click', function () { window.location.href = '/api/dimension-spec/template'; });
  $('file').addEventListener('change', function () {
    var f = $('file').files[0];
    $('upload').disabled = !f;
    $('fileTip').textContent = f ? (f.name + ' · ' + (f.size / 1024).toFixed(1) + ' KB') : '仅支持 .xlsx，最大 10MB';
  });
  $('upload').addEventListener('click', function () {
    var f = $('file').files[0];
    if (!f) return;
    var btn = $('upload'); var text = btn.textContent;
    btn.disabled = true; btn.textContent = '导入中…';
    var form = new FormData();
    form.append('file', f);
    fetch('/api/dimension-spec/import', { method: 'POST', credentials: 'same-origin', body: form })
      .then(function (r) {
        return r.json().catch(function () { return {}; }).then(function (b) { return { ok: r.ok, body: b }; });
      })
      .then(function (res) {
        var d = res.body;
        var html = '<b>' + esc(d.message || (res.ok ? '导入完成' : '导入失败')) + '</b>';
        if (d.errors && d.errors.length) {
          html += '<div style="margin-top:10px"><table><thead><tr><th>行号</th><th>料号</th><th>项目编码</th><th>原因</th></tr></thead><tbody>' +
                  d.errors.map(function (e) {
                    return '<tr><td>' + esc(e.rowNo) + '</td><td>' + esc(e.itemCode) + '</td><td>' +
                           esc(e.inspectItemCode) + '</td><td>' + esc(e.message) + '</td></tr>';
                  }).join('') + '</tbody></table></div>';
        }
        showMsg(html, res.ok);
      })
      .catch(function (e) { showMsg('请求异常：' + esc(e), false); })
      .then(function () { btn.disabled = false; btn.textContent = text; });
  });

  loadSources();
})();
</script>
</body>
</html>
""";
}
