using System;
using System.ComponentModel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 主数据拉取运维页（Cube 后台，拉取模式的手动入口）。
/// </summary>
/// <remarks>
/// <para>
/// 为什么做成后台页而不是 SPA 按钮：拉取主数据是「配置/运维」动作（对应 <c>Iqc:MasterDataPull</c> 配置域），
/// 使用者是管理员而不是检验员；
/// 放 Cube 后台与供应商/物料维护页同处一个区域，管理员看完数据顺手就能拉。
/// </para>
/// <para>
/// 页面用 <see cref="ContentResult"/> 直出自包含 HTML（本项目没有 Razor 视图目录，也不引入视图引擎配置），
/// 交互全部走既有的 <c>/api/sync/*</c>：登录态 Cookie + <c>IqcPermission</c> 在服务端兜底，
/// 本页只负责触发与展示，不重复实现任何业务逻辑。
/// </para>
/// </remarks>
[BasicsArea]
[Menu(65, true, Icon = "fa-cloud-download")]
[DisplayName("主数据拉取")]
public class DataPullController : Controller
{
    /// <summary>渲染拉取控制台页面。</summary>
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
<title>主数据拉取 · IQC</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; background: #f4f6f9; color: #1f2937;
         font: 14px/1.6 -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif; }
  .wrap { max-width: 980px; margin: 0 auto; padding: 28px 20px 60px; }
  h1 { font-size: 20px; margin: 0 0 6px; }
  .hint { color: #6b7280; margin: 0 0 20px; font-size: 13px; }
  .hint code { background: #eef2f7; padding: 1px 5px; border-radius: 4px; }
  .cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(280px, 1fr)); gap: 16px; }
  .card { background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; padding: 16px;
          display: flex; flex-direction: column; gap: 8px; }
  .card .t { font-weight: 600; font-size: 15px; }
  .card .s { font-size: 12px; color: #6b7280; }
  .card .s.warn { color: #b45309; }
  .card .s.ok { color: #047857; }
  .card .m { font-size: 12px; color: #4b5563; min-height: 18px; word-break: break-all; }
  .card button { margin-top: auto; border: 0; border-radius: 6px; padding: 8px 14px; cursor: pointer;
                 background: #2563eb; color: #fff; font-size: 13px; }
  .card button:hover { background: #1d4ed8; }
  .card button:disabled { background: #9ca3af; cursor: not-allowed; }
  .log { margin-top: 22px; background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; padding: 4px 0; }
  .log h2 { font-size: 14px; margin: 14px 16px 6px; color: #374151; }
  .row { padding: 8px 16px; border-top: 1px solid #f1f5f9; font-size: 13px; }
  .row .time { color: #9ca3af; font-size: 12px; margin-right: 8px; }
  .row.err { color: #b91c1c; }
  .row.ok { color: #047857; }
  .row .sub { color: #6b7280; font-size: 12px; margin-top: 2px; }
  .empty { padding: 10px 16px 14px; color: #9ca3af; font-size: 13px; }
</style>
</head>
<body>
<div class="wrap">
  <h1>从 ERP / OA 拉取数据</h1>
  <p class="hint">
    这里是<b>拉取模式</b>：IQC 主动调上游接口，按水位增量取数。ERP/OA 主动推给 IQC 的<b>推送模式</b>不需要本页。
    上游地址与凭证见 <code>appsettings.json</code> 的 <code>Iqc:ReceiptSync</code> / <code>Iqc:MasterDataPull</code>；
    未配置时点按钮会明确提示「未配置」。
  </p>

  <div class="cards">
    <div class="card">
      <div class="t">收货单</div>
      <div class="s" id="s-receipts">状态加载中…</div>
      <div class="m" id="m-receipts"></div>
      <button data-target="receipts">拉取收货单</button>
    </div>
    <div class="card">
      <div class="t">供应商主数据</div>
      <div class="s" id="s-suppliers">状态加载中…</div>
      <div class="m" id="m-suppliers"></div>
      <button data-target="suppliers">拉取供应商</button>
    </div>
    <div class="card">
      <div class="t">物料主数据</div>
      <div class="s" id="s-item-masters">状态加载中…</div>
      <div class="m" id="m-item-masters"></div>
      <button data-target="item-masters">拉取物料</button>
    </div>
  </div>

  <div class="log">
    <h2>本次操作结果</h2>
    <div id="rows"><div class="empty">还没有操作记录</div></div>
  </div>
</div>

<script>
(function () {
  var LABEL = { receipts: '收货单', suppliers: '供应商', 'item-masters': '物料' };

  function $(id) { return document.getElementById(id); }

  function stamp(d) {
    if (!d) return '—';
    return String(d).replace('T', ' ').slice(0, 16);
  }

  // 状态卡：区分「未启用定时 / 未配置上游 / 已同步过」
  function renderCard(key, enabled, configured, lastTime, summary) {
    var s = $('s-' + key);
    var m = $('m-' + key);
    s.className = 's';
    if (!configured) {
      s.className = 's warn';
      s.textContent = '上游地址未配置（BaseUrl 为空）';
    } else if (lastTime) {
      s.className = 's ok';
      s.textContent = '上次拉取 ' + stamp(lastTime) + (enabled ? ' · 定时已启用' : ' · 定时未启用');
    } else {
      s.textContent = enabled ? '尚未拉取过 · 定时已启用' : '尚未拉取过';
    }
    m.textContent = summary || '';
  }

  function refresh() {
    fetch('/api/sync/status', { credentials: 'same-origin' })
      .then(function (r) { return r.ok ? r.json() : null; })
      .then(function (st) {
        if (!st) {
          ['receipts', 'suppliers', 'item-masters'].forEach(function (k) {
            $('s-' + k).className = 's warn';
            $('s-' + k).textContent = '状态读取失败（无权限或未登录）';
          });
          return;
        }
        renderCard('receipts', st.receiptSyncEnabled, st.receiptSyncConfigured, st.receiptLastSyncTime, st.receiptLastSummary);
        renderCard('suppliers', st.masterDataPullEnabled, st.masterDataPullConfigured, st.supplierLastSyncTime, st.supplierLastSummary);
        renderCard('item-masters', st.masterDataPullEnabled, st.masterDataPullConfigured, st.itemMasterLastSyncTime, st.itemMasterLastSummary);
      })
      .catch(function () {
        ['receipts', 'suppliers', 'item-masters'].forEach(function (k) {
          $('s-' + k).className = 's warn';
          $('s-' + k).textContent = '状态读取失败';
        });
      });
  }

  function addRow(ok, text, sub) {
    var rows = $('rows');
    var empty = rows.querySelector('.empty');
    if (empty) rows.removeChild(empty);

    var div = document.createElement('div');
    div.className = 'row ' + (ok ? 'ok' : 'err');

    var time = document.createElement('span');
    time.className = 'time';
    time.textContent = new Date().toTimeString().slice(0, 8);
    div.appendChild(time);
    div.appendChild(document.createTextNode(text));

    if (sub) {
      var s = document.createElement('div');
      s.className = 'sub';
      s.textContent = sub;
      div.appendChild(s);
    }

    rows.insertBefore(div, rows.firstChild);
  }

  // 按目标拼结果文案：收货单看「新建/跳过/失败」，主数据看「新增/更新/跳过」
  function describe(key, r) {
    if (key === 'receipts') {
      var parts = ['拉取 ' + r.fetched, '新建 ' + r.created, '跳过 ' + r.duplicated];
      if (r.failed) parts.push('失败 ' + r.failed);
      return parts.join(' · ');
    }
    return ['拉取 ' + r.fetched, '新增 ' + r.inserted, '更新 ' + r.updated, '跳过 ' + r.skipped].join(' · ');
  }

  function pull(key, btn) {
    if (key === 'receipts' && !confirm('拉取收货单会按检验方案生成待检验单，确定继续？')) return;

    var text = btn.textContent;
    btn.disabled = true;
    btn.textContent = '拉取中…';

    fetch('/api/sync/' + key, { method: 'POST', credentials: 'same-origin' })
      .then(function (r) {
        return r.json().then(function (body) { return { ok: r.ok, body: body }; });
      })
      .then(function (res) {
        var body = res.body || {};
        if (!res.ok) {
          addRow(false, LABEL[key] + ' 拉取失败：' + (body.message || ('HTTP 错误')), null);
        } else if (!body.success) {
          addRow(false, LABEL[key] + ' 未拉取：' + (body.message || '未知原因'), null);
        } else {
          var sub = describe(key, body);
          if (body.orderNos && body.orderNos.length) {
            sub += ' · 单号 ' + body.orderNos.slice(0, 5).join('、') + (body.orderNos.length > 5 ? ' …' : '');
          }
          if (body.failures && body.failures.length) {
            var f = body.failures[0];
            sub += ' · 首个失败 ' + (f.key || '—') + ' ' + (f.message || '');
          }
          addRow(true, LABEL[key] + '：' + body.message, sub);
        }
        refresh();
      })
      .catch(function (e) {
        addRow(false, LABEL[key] + ' 请求异常：' + e, null);
      })
      .then(function () {
        btn.disabled = false;
        btn.textContent = text;
      });
  }

  Array.prototype.forEach.call(document.querySelectorAll('.card button'), function (btn) {
    btn.addEventListener('click', function () { pull(btn.getAttribute('data-target'), btn); });
  });

  refresh();
})();
</script>
</body>
</html>
""";
}
