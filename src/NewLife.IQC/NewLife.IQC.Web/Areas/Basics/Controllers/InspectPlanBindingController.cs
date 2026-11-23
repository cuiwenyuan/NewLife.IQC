using System;
using System.ComponentModel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 检验方案绑定运维页（Cube 后台）：维护「料号 → 方案版本」的指针，并提供发布与批量换版。
/// </summary>
/// <remarks>
/// <para>
/// 为什么需要这一页：方案改成模板库后（Doc/01 §FR-03-02d），<see cref="Entities.ItemMaster.DefaultPlanId"/>
/// 指向**具体方案版本行**，而 Cube 自动生成的编辑页把它当裸数字输入，既容易填错也看不出指向的是哪一版；
/// 方案 `Status` 同样靠手改，会并存多个 `Published`。两个动作都属配置/运维，放在后台由 QE/主管操作。
/// </para>
/// <para>
/// 页面同样是 <see cref="ContentResult"/> 直出自包含 HTML（本项目没有 Razor 视图目录，也不引入视图引擎），
/// 交互全部走 <c>/api/plan-binding</c>：登录态 Cookie + <see cref="Security.IqcPermission.ConfigurePlan"/>
/// 在服务端兜底，本页只负责触发与展示，不重复实现业务规则。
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
<title>检验方案绑定 · IQC</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; background: #f4f6f9; color: #1f2937;
         font: 14px/1.6 -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif; }
  .wrap { max-width: 1240px; margin: 0 auto; padding: 26px 20px 60px; }
  h1 { font-size: 20px; margin: 0 0 6px; }
  .hint { color: #6b7280; margin: 0 0 18px; font-size: 13px; }
  .hint code { background: #eef2f7; padding: 1px 5px; border-radius: 4px; }
  .cols { display: grid; grid-template-columns: minmax(0, 5fr) minmax(0, 7fr); gap: 16px; align-items: start; }
  @media (max-width: 980px) { .cols { grid-template-columns: 1fr; } }
  .panel { background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; overflow: hidden; }
  .panel > header { display: flex; align-items: center; gap: 10px; padding: 12px 14px;
                    border-bottom: 1px solid #eef2f7; font-weight: 600; font-size: 15px; }
  .cnt { color: #6b7280; font-weight: 400; font-size: 12px; }
  .panel > header .cnt { font-weight: 400; color: #6b7280; font-size: 12px; }
  .panel > header .sp { margin-left: auto; }
  .panel .body { max-height: 560px; overflow: auto; }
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
  .dot { display: inline-block; width: 7px; height: 7px; border-radius: 50%; margin-right: 5px; }
  .dot.ok { background: #10b981; }
  .dot.no { background: #ef4444; }
  button { border: 0; border-radius: 6px; padding: 6px 12px; cursor: pointer; font-size: 13px;
           background: #2563eb; color: #fff; }
  button:hover { background: #1d4ed8; }
  button:disabled { background: #cbd5e1; cursor: not-allowed; }
  button.ghost { background: #eef2f7; color: #374151; }
  button.ghost:hover { background: #e2e8f0; }
  button.sm { padding: 3px 9px; font-size: 12px; }
  input[type=search], select { border: 1px solid #d1d5db; border-radius: 6px; padding: 5px 8px;
                               font-size: 13px; background: #fff; color: #1f2937; }
  input[type=search] { width: 200px; }
  .bar { display: flex; align-items: center; gap: 12px; margin: 14px 0 18px; padding: 10px 14px;
         background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; }
  .bar .st { color: #6b7280; font-size: 13px; }
  .bar .st.on { color: #b45309; }
  .bar .sp { margin-left: auto; }
  .rebind { margin-bottom: 18px; }
  .rebind .body { max-height: none; padding: 12px 14px; display: flex; flex-wrap: wrap; align-items: center; gap: 10px; }
  .rebind .tip { color: #6b7280; font-size: 12px; width: 100%; margin: 0 0 4px; }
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
  <h1>检验方案绑定</h1>
  <p class="hint">
    方案是<b>模板库</b>：一份方案可被多个料号引用。<code>默认方案</code> 指向<b>具体版本行</b>，所以<b>版本由料号锁定</b>——
    改模板不会影响在用料号，方案升级要先把新版本「发布」，再用下方「批量换版」把引用者整体切过去。
    数据截至 <span id="asOf">—</span>。
  </p>

  <div class="cols">
    <section class="panel">
      <header>方案库 <span class="cnt" id="planCnt"></span>
        <span class="sp"><button class="ghost sm" id="reload">刷新</button></span>
      </header>
      <div class="body"><table>
        <thead><tr><th>方案</th><th>状态</th><th>引用</th><th>操作</th></tr></thead>
        <tbody id="planRows"><tr><td colspan="4" class="empty">加载中…</td></tr></tbody>
      </table></div>
    </section>

    <section class="panel">
      <header>料号绑定 <span class="cnt" id="itemCnt"></span>
        <span class="sp"><input type="search" id="kw" placeholder="搜料号 / 名称" /></span>
      </header>
      <div class="body"><table>
        <thead><tr><th>料号</th><th>名称</th><th>当前方案</th><th>改绑到</th></tr></thead>
        <tbody id="itemRows"><tr><td colspan="4" class="empty">加载中…</td></tr></tbody>
      </table></div>
    </section>
  </div>

  <div class="bar">
    <span class="st" id="dirtyHint">没有未保存的变更</span>
    <span class="sp"></span>
    <button class="ghost" id="discard" disabled>撤销改动</button>
    <button id="save" disabled>保存绑定</button>
  </div>

  <section class="panel rebind">
    <header>批量换版</header>
    <div class="body">
      <p class="tip">把当前引用「原版本」的料号整体切到「目标版本」。目标版本须已发布；换版只动指针，不回填历史检验单。</p>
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

  var plans = [];        // 方案库
  var items = [];        // 料号绑定
  var dirty = {};        // itemCode -> planId（仅记录真正改动）
  var keyword = '';

  function $(id) { return document.getElementById(id); }
  function esc(s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }
  function label(p) { return p.planCode + ' v' + p.version; }
  function availablePlans() { return plans.filter(function (p) { return p.available; }); }

  // ---------- 渲染：方案库 ----------
  function renderPlans() {
    var rows = $('planRows');
    $('planCnt').textContent = plans.length ? '共 ' + plans.length + ' 个版本' : '';

    if (!plans.length) {
      rows.innerHTML = '<tr><td colspan="4" class="empty">还没有检验方案。请先在「检验方案」里新建并维护明细。</td></tr>';
      return;
    }

    var html = plans.map(function (p) {
      var tag = STATUS_TAG[p.status] || 'frz';
      var badges = '<span class="tag ' + tag + '">' + esc(STATUS_TEXT[p.status] || p.status) + '</span>';
      if (!p.enable) badges += ' <span class="tag off">已停用</span>';

      var act = '';
      if (p.status === 'Draft' && p.enable) {
        act = '<button class="sm" data-publish="' + p.id + '">发布</button>';
      } else if (p.status === 'Published') {
        act = '<span class="cnt">当前可用版本</span>';
      }

      return '<tr><td class="code">' + esc(label(p)) + '</td><td>' + badges + '</td>' +
             '<td>' + (p.bindingCount || 0) + '</td><td>' + act + '</td></tr>';
    }).join('');

    rows.innerHTML = html;
  }

  // ---------- 渲染：料号 ----------
  function planOptions(selectedId) {
    var groups = {};
    availablePlans().forEach(function (p) { (groups[p.planCode] = groups[p.planCode] || []).push(p); });

    var html = '<option value="0"' + (selectedId ? '' : ' selected') + '>（未配置）</option>';

    // 当前绑定的版本可能已冻结/停用：仍需作为一项列出，否则下拉会假显示「未配置」，
    // 让人误以为料号没绑方案（真正的状况是绑了但不可用，建单会挂起）。
    var cur = plans.filter(function (p) { return p.id === selectedId; })[0];
    if (cur && !cur.available) {
      html += '<option value="' + cur.id + '" selected>' + esc(label(cur)) +
              '（' + esc((STATUS_TEXT[cur.status] || cur.status) + (cur.enable ? '' : '·已停用')) + '）</option>';
    }

    Object.keys(groups).sort().forEach(function (code) {
      html += '<optgroup label="' + esc(code) + '">';
      groups[code].forEach(function (p) {
        html += '<option value="' + p.id + '"' + (p.id === selectedId ? ' selected' : '') + '>' +
                esc(label(p)) + '</option>';
      });
      html += '</optgroup>';
    });
    return html;
  }

  function renderItems() {
    var rows = $('itemRows');
    var kw = keyword.trim().toLowerCase();
    var list = items.filter(function (i) {
      if (!kw) return true;
      return (i.itemCode || '').toLowerCase().indexOf(kw) >= 0 || (i.itemName || '').toLowerCase().indexOf(kw) >= 0;
    });

    $('itemCnt').textContent = items.length ? '共 ' + items.length + ' 个料号' + (kw ? '，匹配 ' + list.length : '') : '';

    if (!list.length) {
      rows.innerHTML = '<tr><td colspan="4" class="empty">没有匹配的料号</td></tr>';
      return;
    }

    rows.innerHTML = list.map(function (i) {
      var isDirty = Object.prototype.hasOwnProperty.call(dirty, i.itemCode);
      var cur = i.defaultPlanId;
      if (isDirty) cur = dirty[i.itemCode];

      // 当前绑定：未配置灰字；可用绿点；不可用（草稿/冻结/停用）红点并说明原因
      var curHtml;
      if (!cur) {
        curHtml = '<span class="cnt">未配置</span>';
      } else if (isDirty) {
        var np = plans.filter(function (p) { return p.id === cur; })[0];
        curHtml = '<span class="dot ok"></span>' + esc(np ? label(np) : ('#' + cur)) + ' <span class="tag draft">待保存</span>';
      } else if (i.planAvailable) {
        curHtml = '<span class="dot ok"></span>' + esc(i.planLabel);
      } else {
        curHtml = '<span class="dot no"></span>' + esc(i.planLabel) + ' <span class="tag bad">不可用</span>';
      }

      return '<tr class="' + (isDirty ? 'dirty' : '') + '"><td class="code">' + esc(i.itemCode) + '</td>' +
             '<td>' + esc(i.itemName) + (i.enable ? '' : ' <span class="tag off">停用</span>') + '</td>' +
             '<td>' + curHtml + '</td>' +
             '<td><select data-item="' + esc(i.itemCode) + '">' + planOptions(cur) + '</select></td></tr>';
    }).join('');

    // 下拉改绑
    Array.prototype.forEach.call(rows.querySelectorAll('select[data-item]'), function (sel) {
      sel.addEventListener('change', function () {
        var code = sel.getAttribute('data-item');
        var want = parseInt(sel.value, 10) || 0;
        var origin = (items.filter(function (i) { return i.itemCode === code; })[0] || {}).defaultPlanId || 0;
        if (want === origin) delete dirty[code]; else dirty[code] = want;
        renderItems();
        renderBar();
      });
    });
  }

  function renderBar() {
    var n = Object.keys(dirty).length;
    $('dirtyHint').textContent = n ? '有 ' + n + ' 个料号待保存' : '没有未保存的变更';
    $('dirtyHint').className = 'st' + (n ? ' on' : '');
    $('save').disabled = !n;
    $('discard').disabled = !n;
  }

  function renderRebind() {
    var withRef = plans.filter(function (p) { return (p.bindingCount || 0) > 0; });
    var avail = availablePlans();

    $('fromPlan').innerHTML = withRef.length
      ? withRef.map(function (p) {
          return '<option value="' + p.id + '">' + esc(label(p)) + '（' + p.bindingCount + ' 个料号）</option>';
        }).join('')
      : '<option value="0">（没有料号引用任何版本）</option>';

    $('toPlan').innerHTML = avail.length
      ? avail.map(function (p) { return '<option value="' + p.id + '">' + esc(label(p)) + '</option>'; }).join('')
      : '<option value="0">（没有已发布版本）</option>';

    $('rebind').disabled = !withRef.length || !avail.length;

    syncToPlan();
  }

  // 原版本一改，就把目标版本收窄到「同编码的另一个可用版本」，避免默认落到同一版本
  // 或落到别的编码（换错方案比换错版本严重得多）。
  function syncToPlan() {
    var from = parseInt($('fromPlan').value, 10) || 0;
    var fp = plans.filter(function (p) { return p.id === from; })[0];
    if (!fp) { $('rebindTip').textContent = ''; return; }

    var cand = availablePlans().filter(function (p) { return p.planCode === fp.planCode && p.id !== fp.id; });
    cand.sort(function (a, b) { return b.version - a.version; });
    if (cand.length) $('toPlan').value = String(cand[0].id);

    renderRebindTip();
  }

  // 换版前的预演文案：正常给「将把 N 个料号切到 Y」；同版本直接禁用；跨编码给出警告
  function renderRebindTip() {
    var tip = $('rebindTip');
    var from = parseInt($('fromPlan').value, 10) || 0;
    var to = parseInt($('toPlan').value, 10) || 0;
    var fp = plans.filter(function (p) { return p.id === from; })[0];
    var tp = plans.filter(function (p) { return p.id === to; })[0];

    if (!fp || !tp) { tip.className = 'rebind-tip'; tip.textContent = ''; return; }

    if (fp.id === tp.id) {
      tip.className = 'rebind-tip warn';
      tip.textContent = '原版本与目标版本相同：请到「方案库」把新版本发布出来，再回到这里换版。';
      $('rebind').disabled = true;
      return;
    }

    $('rebind').disabled = false;
    if (fp.planCode !== tp.planCode) {
      tip.className = 'rebind-tip warn';
      tip.textContent = '注意：来源与目标不是同一方案编码（' + fp.planCode + ' → ' + tp.planCode +
                        '），确认这是「换方案」而不仅是「升版本」。';
    } else {
      tip.className = 'rebind-tip';
      tip.textContent = '将把引用 ' + label(fp) + ' 的 ' + (fp.bindingCount || 0) + ' 个料号切到 ' +
                        label(tp) + '；只动指针，不回填历史检验单。';
    }
  }

  // ---------- 数据 ----------
  function load() {
    fetch('/api/plan-binding', { credentials: 'same-origin' })
      .then(function (r) { return r.ok ? r.json() : null; })
      .then(function (d) {
        if (!d) {
          $('planRows').innerHTML = '<tr><td colspan="4" class="empty">读取失败（未登录或无权查看，需要 QE / 主管角色）</td></tr>';
          $('itemRows').innerHTML = '<tr><td colspan="4" class="empty">读取失败</td></tr>';
          return;
        }
        plans = d.plans || [];
        items = d.items || [];
        dirty = {};
        $('asOf').textContent = d.serverTime || '—';
        renderPlans();
        renderItems();
        renderBar();
        renderRebind();
      })
      .catch(function (e) {
        $('planRows').innerHTML = '<tr><td colspan="4" class="empty">读取异常：' + esc(e) + '</td></tr>';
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
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body)
    }).then(function (r) {
      return r.json().catch(function () { return {}; }).then(function (b) { return { ok: r.ok, body: b }; });
    }).then(function (res) {
      if (!res.ok) addRow(false, res.body.message || ('HTTP ' + res.ok));
      else addRow(true, res.body.message || '完成');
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

  // ---------- 事件 ----------
  $('planRows').addEventListener('click', function (ev) {
    var btn = ev.target.closest ? ev.target.closest('button[data-publish]') : null;
    if (!btn) return;
    var id = parseInt(btn.getAttribute('data-publish'), 10);
    var p = plans.filter(function (x) { return x.id === id; })[0];
    if (!p) return;
    if (!confirm('发布 ' + label(p) + '？\n发布后该编码的其它已发布版本会自动冻结，引用旧版本的料号不会自动切换（需要的话用下方「批量换版」）。')) return;
    post('/api/plan-binding/publish', { planId: id }, btn, '发布中…');
  });

  $('save').addEventListener('click', function () {
    var list = Object.keys(dirty).map(function (code) { return { itemCode: code, planId: dirty[code] }; });
    if (!list.length) return;
    post('/api/plan-binding/bind', { bindings: list }, $('save'), '保存中…');
  });

  $('discard').addEventListener('click', function () {
    dirty = {};
    renderItems();
    renderBar();
  });

  $('rebind').addEventListener('click', function () {
    var from = parseInt($('fromPlan').value, 10) || 0;
    var to = parseInt($('toPlan').value, 10) || 0;
    if (!from || !to) return;
    if (from === to) { addRow(false, '原版本与目标版本相同，无需换版'); return; }

    var fp = plans.filter(function (x) { return x.id === from; })[0];
    var tp = plans.filter(function (x) { return x.id === to; })[0];
    if (!fp || !tp) return;
    if (!confirm('把引用 ' + label(fp) + ' 的 ' + (fp.bindingCount || 0) + ' 个料号，全部换绑到 ' + label(tp) + '？')) return;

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
