using System;
using System.ComponentModel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 分类模板绑定运维页（Cube 后台）：维护「族默认 → 料号例外」的三槽位指针，并提供发布与批量换版。
/// </summary>
/// <remarks>
/// <para>
/// 方案按外观 / 功能 / 测量三类独立成模板（Doc/19）：产品族提供外观与功能默认，规格族提供测量默认；
/// 料号可逐类例外覆盖。所有指针锁具体方案版本行，裸数字输入容易填错，故由本页统一维护。
/// </para>
/// <para>
/// 页面是 <see cref="ContentResult"/> 直出自包含 HTML；交互全部走 <c>/api/plan-binding</c>，
/// 登录态 Cookie + <see cref="Security.IqcPermission.ConfigurePlan"/> 在服务端兜底。
/// </para>
/// </remarks>
[BasicsArea]
[Menu(66, true, Icon = "fa-link")]
[DisplayName("方案绑定")]
public class InspectPlanBindingController : Controller
{
    /// <summary>渲染方案绑定页面。</summary>
    /// <returns>自包含 HTML 页面。</returns>
    [EntityAuthorize]
    public IActionResult Index() => Content(PageHtml, "text/html", Encoding.UTF8);

    /// <summary>页面 HTML（内联样式与脚本，避免额外静态资源依赖）。</summary>
    private const String PageHtml = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>分类模板绑定 · IQC</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; background: #f4f6f9; color: #1f2937;
         font: 14px/1.6 -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif; }
  .wrap { max-width: 1360px; margin: 0 auto; padding: 26px 20px 60px; }
  h1 { font-size: 20px; margin: 0 0 6px; }
  .hint { color: #6b7280; margin: 0 0 18px; font-size: 13px; }
  .hint code { background: #eef2f7; padding: 1px 5px; border-radius: 4px; }
  .panel { background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; overflow: hidden; margin-bottom: 18px; }
  .panel > header { display: flex; align-items: center; gap: 10px; padding: 12px 14px;
                    border-bottom: 1px solid #eef2f7; font-weight: 600; font-size: 15px; }
  .cnt { color: #6b7280; font-weight: 400; font-size: 12px; }
  .panel > header .sp { margin-left: auto; }
  .panel .body { max-height: 520px; overflow: auto; }
  table { width: 100%; border-collapse: collapse; font-size: 13px; }
  th, td { text-align: left; padding: 8px 10px; border-bottom: 1px solid #f1f5f9; vertical-align: middle; }
  th { position: sticky; top: 0; background: #fafbfc; color: #6b7280; font-weight: 500; font-size: 12px; z-index: 1; }
  td.code { font-family: Consolas, "Courier New", monospace; }
  tr.dirty td { background: #fffbeb; }
  .tag { display: inline-block; padding: 0 6px; border-radius: 4px; font-size: 12px; line-height: 18px; }
  .tag.pub { background: #ecfdf5; color: #047857; }
  .tag.draft { background: #eff6ff; color: #1d4ed8; }
  .tag.frz { background: #f3f4f6; color: #6b7280; }
  .tag.bad { background: #fef2f2; color: #b91c1c; }
  .tag.off { background: #f5f3ff; color: #6d28d9; }
  .tag.cat { background: #eef2ff; color: #4338ca; }
  button { border: 0; border-radius: 6px; padding: 6px 12px; cursor: pointer; font-size: 13px;
           background: #2563eb; color: #fff; }
  button:hover { background: #1d4ed8; }
  button:disabled { background: #cbd5e1; cursor: not-allowed; }
  button.ghost { background: #eef2f7; color: #374151; }
  button.ghost:hover { background: #e2e8f0; }
  button.sm { padding: 3px 9px; font-size: 12px; }
  input[type=search], select { border: 1px solid #d1d5db; border-radius: 6px; padding: 5px 8px;
                               font-size: 13px; background: #fff; color: #1f2937; max-width: 220px; }
  input[type=search] { width: 200px; }
  .bar { display: flex; align-items: center; gap: 12px; margin: 14px 0 18px; padding: 10px 14px;
         background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; }
  .bar .st { color: #6b7280; font-size: 13px; }
  .bar .st.on { color: #b45309; }
  .bar .sp { margin-left: auto; }
  .tip { color: #6b7280; font-size: 12px; }
  .rebind .body { padding: 12px 14px; display: flex; flex-wrap: wrap; align-items: center; gap: 10px; }
  .rebind-tip { font-size: 12px; color: #6b7280; width: 100%; }
  .rebind-tip.warn { color: #b45309; }
  .log { background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; padding: 4px 0; }
  .log h2 { font-size: 14px; margin: 14px 16px 6px; color: #374151; }
  .row { padding: 8px 16px; border-top: 1px solid #f1f5f9; font-size: 13px; }
  .row .time { color: #9ca3af; font-size: 12px; margin-right: 8px; }
  .row.err { color: #b91c1c; }
  .row.ok { color: #047857; }
  .empty { padding: 14px 16px; color: #9ca3af; font-size: 13px; }
</style>
</head>
<body>
<div class="wrap">
  <h1>分类模板绑定</h1>
  <p class="hint">
    模板按类别独立：<b>外观 / 功能</b>按产品族复用，<b>测量</b>按规格族复用；料号可逐类例外覆盖。
    所有指针锁<b>具体版本行</b>——升级要先发布新版本，再用「批量换版」整体切换。数据截至 <span id="asOf">—</span>。
  </p>

  <section class="panel">
    <header>方案库 <span class="cnt" id="planCnt"></span>
      <span class="sp"><button class="ghost sm" id="reload">刷新</button></span>
    </header>
    <div class="body"><table>
      <thead><tr><th>方案</th><th>类别</th><th>状态</th><th>引用</th><th>操作</th></tr></thead>
      <tbody id="planRows"><tr><td colspan="5" class="empty">加载中…</td></tr></tbody>
    </table></div>
  </section>

  <section class="panel">
    <header>族默认模板 <span class="cnt">产品族：外观/功能 · 规格族：测量</span></header>
    <div class="body"><table>
      <thead><tr><th>族</th><th>类型</th><th>外观</th><th>功能</th><th>测量</th><th>操作</th></tr></thead>
      <tbody id="familyRows"><tr><td colspan="6" class="empty">加载中…</td></tr></tbody>
    </table></div>
  </section>

  <section class="panel">
    <header>料号例外绑定 <span class="cnt" id="itemCnt"></span>
      <span class="sp"><input type="search" id="kw" placeholder="搜料号 / 名称" /></span>
    </header>
    <div class="body"><table>
      <thead><tr><th>料号</th><th>名称 / 所属族</th><th>外观</th><th>功能</th><th>测量</th></tr></thead>
      <tbody id="itemRows"><tr><td colspan="5" class="empty">加载中…</td></tr></tbody>
    </table></div>
  </section>

  <div class="bar">
    <span class="st" id="dirtyHint">没有未保存的变更</span>
    <span class="sp"></span>
    <button class="ghost" id="discard" disabled>撤销改动</button>
    <button id="save" disabled>保存料号例外</button>
  </div>

  <section class="panel rebind">
    <header>批量换版</header>
    <div class="body">
      <p class="tip">把引用「原版本」的料号槽位与族默认整体切到「目标版本」。只动指针，不回填历史检验单；同类模板才能互切。</p>
      原版本 <select id="fromPlan"></select>
      目标版本 <select id="toPlan"></select>
      <button id="rebind">执行换版</button>
      <span class="rebind-tip" id="rebindTip"></span>
    </div>
  </section>

  <div class="log">
    <h2>操作结果</h2>
    <div id="logRows"><div class="empty">还没有操作记录</div></div>
  </div>
</div>

<script>
(function () {
  var STATUS_TAG = { Published: 'pub', Draft: 'draft', Freezed: 'frz' };
  var STATUS_TEXT = { Published: '已发布', Draft: '草稿', Freezed: '已冻结' };
  var CAT_TEXT = { Visual: '外观', Function: '功能', Dimension: '测量' };

  var plans = [], items = [], productFamilies = [], specFamilies = [];
  var dirty = {};        // itemCode -> { Visual:id, Function:id, Dimension:id }
  var familyDirty = {};  // type:id -> { Category:id }
  var keyword = '';

  function $(id) { return document.getElementById(id); }
  function esc(s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }
  function label(p) { return p.planCode + ' v' + p.version; }
  function availablePlans() { return plans.filter(function (p) { return p.available; }); }
  function findPlan(id) { return plans.filter(function (p) { return p.id === id; })[0]; }

  function renderPlans() {
    var rows = $('planRows');
    $('planCnt').textContent = plans.length ? '共 ' + plans.length + ' 个版本' : '';
    if (!plans.length) { rows.innerHTML = '<tr><td colspan="5" class="empty">还没有模板。请先在「检验方案」里新建并维护明细。</td></tr>'; return; }

    rows.innerHTML = plans.map(function (p) {
      var tag = STATUS_TAG[p.status] || 'frz';
      var badges = '<span class="tag ' + tag + '">' + esc(STATUS_TEXT[p.status] || p.status) + '</span>';
      if (!p.enable) badges += ' <span class="tag off">已停用</span>';
      var act = p.status === 'Draft' && p.enable
        ? '<button class="sm" data-publish="' + p.id + '">发布</button>'
        : (p.status === 'Published' ? '<span class="cnt">当前可用版本</span>' : '');
      return '<tr><td class="code">' + esc(label(p)) + '</td><td><span class="tag cat">' +
             esc(CAT_TEXT[p.category] || p.category) + '</span></td><td>' + badges +
             '</td><td>' + (p.bindingCount || 0) + '</td><td>' + act + '</td></tr>';
    }).join('');
  }

  // 下拉只列同类别的可用版本；当前值若已不可用仍列出，避免假显示「未配置」
  function planOptions(selectedId, category, emptyText) {
    var groups = {};
    availablePlans().filter(function (p) { return p.category === category; })
      .forEach(function (p) { (groups[p.planCode] = groups[p.planCode] || []).push(p); });

    var html = '<option value="0"' + (selectedId ? '' : ' selected') + '>' + esc(emptyText || '（未配置）') + '</option>';
    var cur = findPlan(selectedId);
    if (cur && !cur.available) {
      html += '<option value="' + cur.id + '" selected>' + esc(label(cur)) +
              '（' + esc((STATUS_TEXT[cur.status] || cur.status) + (cur.enable ? '' : '·已停用')) + '）</option>';
    }
    Object.keys(groups).sort().forEach(function (code) {
      html += '<optgroup label="' + esc(code) + '">';
      groups[code].forEach(function (p) {
        html += '<option value="' + p.id + '"' + (p.id === selectedId ? ' selected' : '') + '>' + esc(label(p)) + '</option>';
      });
      html += '</optgroup>';
    });
    return html;
  }

  function slotHtml(slot, category, emptyText) {
    if (!slot || !slot.planId) return '<span class="cnt">' + esc(emptyText) + '</span>';
    var cls = slot.planAvailable ? 'dot ok' : 'dot no';
    return '<span class="' + cls + '"></span>' + esc(slot.planLabel || ('#' + slot.planId)) +
           (slot.planAvailable ? '' : ' <span class="tag bad">不可用</span>');
  }

  function renderFamilies() {
    var rows = $('familyRows');
    var list = productFamilies.concat(specFamilies);
    if (!list.length) { rows.innerHTML = '<tr><td colspan="6" class="empty">还没有族。请先在「产品族 / 规格族」里维护。</td></tr>'; return; }

    rows.innerHTML = list.map(function (f, idx) {
      var isProduct = f.familyType === 'Product';
      var key = f.familyType + ':' + f.id;
      var d = familyDirty[key] || {};
      var style = 'data-family="' + key + '"';
      var visualCell = isProduct
        ? '<select ' + style + ' data-cat="Visual">' +
          planOptions(d.Visual != null ? d.Visual : f.visual.planId, 'Visual', '（不检外观）') + '</select>'
        : '—';
      var functionCell = isProduct
        ? '<select ' + style + ' data-cat="Function">' +
          planOptions(d.Function != null ? d.Function : f.function.planId, 'Function', '（不检功能）') + '</select>'
        : '—';
      var dimensionCell = isProduct ? '—'
        : '<select ' + style + ' data-cat="Dimension">' +
          planOptions(d.Dimension != null ? d.Dimension : f.dimension.planId, 'Dimension', '（不检测量）') + '</select>';
      var changed = Object.keys(d).length > 0;
      return '<tr class="' + (changed ? 'dirty' : '') + '"><td class="code">' + esc(f.familyCode) + '</td>' +
             '<td>' + (isProduct ? '产品族 ' + esc(f.familyName) : '规格族 ' + esc(f.familyName)) + '</td>' +
             '<td>' + visualCell + '</td><td>' + functionCell + '</td><td>' + dimensionCell + '</td>' +
             '<td><button class="ghost sm" data-save-family="' + key + '"' + (changed ? '' : ' disabled') + '>保存</button>' +
             (changed ? ' <span class="tag draft">待保存</span>' : '') + '</td></tr>';
    }).join('');

    Array.prototype.forEach.call(rows.querySelectorAll('select[data-family]'), function (sel) {
      sel.addEventListener('change', function () {
        var key = sel.getAttribute('data-family');
        var cat = sel.getAttribute('data-cat');
        var f = list.filter(function (x) { return (x.familyType + ':' + x.id) === key; })[0];
        var origin = f[cat.toLowerCase()].planId;
        var want = parseInt(sel.value, 10) || 0;
        var d = familyDirty[key] || (familyDirty[key] = {});
        if (want === origin) delete d[cat]; else d[cat] = want;
        if (!Object.keys(d).length) delete familyDirty[key];
        renderFamilies();
      });
    });
  }

  function renderItems() {
    var rows = $('itemRows');
    var kw = keyword.trim().toLowerCase();
    var list = items.filter(function (i) {
      return !kw || (i.itemCode || '').toLowerCase().indexOf(kw) >= 0 || (i.itemName || '').toLowerCase().indexOf(kw) >= 0;
    });
    $('itemCnt').textContent = items.length ? '共 ' + items.length + ' 个料号' + (kw ? '，匹配 ' + list.length : '') : '';
    if (!list.length) { rows.innerHTML = '<tr><td colspan="5" class="empty">没有匹配的料号</td></tr>'; return; }

    rows.innerHTML = list.map(function (i) {
      var d = dirty[i.itemCode] || {};
      var isDirty = Object.keys(d).length > 0;
      var cells = ['Visual', 'Function', 'Dimension'].map(function (cat) {
        var lower = cat.toLowerCase();
        var selected = d[cat] != null ? d[cat] : i[lower].planId;
        var select = '<select data-item="' + esc(i.itemCode) + '" data-cat="' + cat + '">' +
                     planOptions(selected, cat, '（取族默认）') + '</select>';
        return '<td>' + (d[cat] != null
          ? '<span class="tag draft">待保存</span><br />' + select
          : slotHtml(i[lower], cat, '取族默认') + '<br />' + select) + '</td>';
      }).join('');
      return '<tr class="' + (isDirty ? 'dirty' : '') + '"><td class="code">' + esc(i.itemCode) + '</td>' +
             '<td>' + esc(i.itemName) + (i.productFamilyId ? ' <span class="tag cat">产品族#' + i.productFamilyId + '</span>' : '') +
             (i.specFamilyId ? ' <span class="tag cat">规格族#' + i.specFamilyId + '</span>' : '') + '</td>' + cells + '</tr>';
    }).join('');

    Array.prototype.forEach.call(rows.querySelectorAll('select[data-item]'), function (sel) {
      sel.addEventListener('change', function () {
        var code = sel.getAttribute('data-item');
        var cat = sel.getAttribute('data-cat');
        var i = items.filter(function (x) { return x.itemCode === code; })[0];
        var origin = i[cat.toLowerCase()].planId;
        var want = parseInt(sel.value, 10) || 0;
        var d = dirty[code] || (dirty[code] = {});
        if (want === origin) delete d[cat]; else d[cat] = want;
        if (!Object.keys(d).length) delete dirty[code];
        renderItems();
        renderBar();
      });
    });
  }

  function renderBar() {
    var n = Object.keys(dirty).length + Object.keys(familyDirty).length;
    $('dirtyHint').textContent = n ? '有 ' + n + ' 处待保存' : '没有未保存的变更';
    $('dirtyHint').className = 'st' + (n ? ' on' : '');
    $('save').disabled = !Object.keys(dirty).length;
  }

  function renderRebind() {
    var withRef = plans.filter(function (p) { return (p.bindingCount || 0) > 0; });
    var avail = availablePlans();
    $('fromPlan').innerHTML = withRef.length
      ? withRef.map(function (p) {
          return '<option value="' + p.id + '">' + esc(label(p)) + '（' + esc(CAT_TEXT[p.category] || p.category) +
                 '，' + p.bindingCount + ' 处引用）</option>';
        }).join('')
      : '<option value="0">（没有模板被引用）</option>';
    $('toPlan').innerHTML = avail.length
      ? avail.map(function (p) { return '<option value="' + p.id + '">' + esc(label(p)) + '（' + esc(CAT_TEXT[p.category] || p.category) + '）</option>'; }).join('')
      : '<option value="0">（没有已发布版本）</option>';
    $('rebind').disabled = !withRef.length || !avail.length;
    syncToPlan();
  }

  function syncToPlan() {
    var from = parseInt($('fromPlan').value, 10) || 0;
    var fp = findPlan(from);
    if (!fp) { $('rebindTip').textContent = ''; return; }
    var cand = availablePlans().filter(function (p) {
      return p.planCode === fp.planCode && p.category === fp.category && p.id !== fp.id;
    });
    cand.sort(function (a, b) { return b.version - a.version; });
    if (cand.length) $('toPlan').value = String(cand[0].id);
    renderRebindTip();
  }

  function renderRebindTip() {
    var tip = $('rebindTip');
    var fp = findPlan(parseInt($('fromPlan').value, 10) || 0);
    var tp = findPlan(parseInt($('toPlan').value, 10) || 0);
    if (!fp || !tp) { tip.className = 'rebind-tip'; tip.textContent = ''; return; }
    if (fp.id === tp.id) {
      tip.className = 'rebind-tip warn';
      tip.textContent = '原版本与目标版本相同：请先发布新版本。';
      $('rebind').disabled = true;
      return;
    }
    $('rebind').disabled = false;
    if (fp.planCode !== tp.planCode || fp.category !== tp.category) {
      tip.className = 'rebind-tip warn';
      tip.textContent = '注意：来源与目标不同编码或不同类别，服务端会拒绝跨类别换版。';
    } else {
      tip.className = 'rebind-tip';
      tip.textContent = '将把 ' + (fp.bindingCount || 0) + ' 处引用（含族默认）从 ' + label(fp) + ' 切到 ' + label(tp) + '。';
    }
  }

  function load() {
    fetch('/api/plan-binding', { credentials: 'same-origin' })
      .then(function (r) { return r.ok ? r.json() : null; })
      .then(function (d) {
        if (!d) {
          $('planRows').innerHTML = '<tr><td colspan="5" class="empty">读取失败（未登录或无权查看，需要 QE / 主管角色）</td></tr>';
          return;
        }
        plans = d.plans || [];
        items = d.items || [];
        productFamilies = d.productFamilies || [];
        specFamilies = d.specFamilies || [];
        dirty = {}; familyDirty = {};
        $('asOf').textContent = d.serverTime || '—';
        renderPlans(); renderFamilies(); renderItems(); renderBar(); renderRebind();
      })
      .catch(function (e) {
        $('planRows').innerHTML = '<tr><td colspan="5" class="empty">读取异常：' + esc(e) + '</td></tr>';
      });
  }

  function addRow(ok, text) {
    var rows = $('logRows');
    var empty = rows.querySelector('.empty');
    if (empty) rows.removeChild(empty);
    var div = document.createElement('div');
    div.className = 'row ' + (ok ? 'ok' : 'err');
    var time = document.createElement('span');
    time.className = 'time';
    time.textContent = new Date().toTimeString().slice(0, 8);
    div.appendChild(time);
    div.appendChild(document.createTextNode(text));
    rows.insertBefore(div, rows.firstChild);
  }

  function post(url, body, btn, busyText) {
    var text = btn ? btn.textContent : '';
    if (btn) { btn.disabled = true; btn.textContent = busyText; }
    return fetch(url, {
      method: 'POST', credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
    }).then(function (r) {
      return r.json().catch(function () { return {}; }).then(function (b) { return { ok: r.ok, body: b }; });
    }).then(function (res) {
      addRow(res.ok, res.body.message || ('HTTP ' + res.ok));
      return res.ok;
    }).catch(function (e) {
      addRow(false, '请求异常：' + e);
      return false;
    }).then(function (ok) {
      if (btn) { btn.disabled = false; btn.textContent = text; }
      load();
      return ok;
    });
  }

  $('planRows').addEventListener('click', function (ev) {
    var btn = ev.target.closest ? ev.target.closest('button[data-publish]') : null;
    if (!btn) return;
    var id = parseInt(btn.getAttribute('data-publish'), 10);
    var p = findPlan(id);
    if (!p) return;
    if (!confirm('发布 ' + label(p) + '（' + (CAT_TEXT[p.category] || p.category) + '）？\n同编码同类别的其它已发布版本会被冻结，引用者不会自动切换。')) return;
    post('/api/plan-binding/publish', { planId: id }, btn, '发布中…');
  });

  $('familyRows').addEventListener('click', function (ev) {
    var btn = ev.target.closest ? ev.target.closest('button[data-save-family]') : null;
    if (!btn) return;
    var key = btn.getAttribute('data-save-family');
    var d = familyDirty[key] || {};
    var parts = key.split(':');
    Object.keys(d).forEach(function (cat) {
      post('/api/plan-binding/family-default', {
        familyType: parts[0], familyId: parseInt(parts[1], 10), category: cat, planId: d[cat]
      }, null, '');
    });
    familyDirty = {};
    renderFamilies(); renderBar();
  });

  $('save').addEventListener('click', function () {
    var list = [];
    Object.keys(dirty).forEach(function (code) {
      Object.keys(dirty[code]).forEach(function (cat) {
        list.push({ itemCode: code, category: cat, planId: dirty[code][cat] });
      });
    });
    if (!list.length) return;
    post('/api/plan-binding/bind', { bindings: list }, $('save'), '保存中…');
  });

  $('discard').addEventListener('click', function () {
    dirty = {}; familyDirty = {};
    renderItems(); renderFamilies(); renderBar();
  });

  $('rebind').addEventListener('click', function () {
    var from = parseInt($('fromPlan').value, 10) || 0;
    var to = parseInt($('toPlan').value, 10) || 0;
    if (!from || !to) return;
    if (from === to) { addRow(false, '原版本与目标版本相同，无需换版'); return; }
    var fp = findPlan(from), tp = findPlan(to);
    if (!fp || !tp) return;
    if (!confirm('把引用 ' + label(fp) + ' 的 ' + (fp.bindingCount || 0) + ' 处槽位全部换绑到 ' + label(tp) + '？')) return;
    post('/api/plan-binding/rebind', { fromPlanId: from, toPlanId: to }, $('rebind'), '换版中…');
  });

  $('kw').addEventListener('input', function () { keyword = $('kw').value; renderItems(); });
  $('fromPlan').addEventListener('change', syncToPlan);
  $('toPlan').addEventListener('change', renderRebindTip);
  $('reload').addEventListener('click', load);

  load();
})();
</script>
</body>
</html>
""";
}
