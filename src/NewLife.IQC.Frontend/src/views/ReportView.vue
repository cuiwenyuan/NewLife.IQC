<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage, ElMessageBox } from 'element-plus';
import { exportReport, getReport, previewReportSend, sendReport } from '../api/report';
import { recheckOrder } from '../api/inspectionOrder';
import type { ReportExportFormat } from '../api/report';
import type { InspectionReportDto, ReportSendResultDto } from '../types/api';

const route = useRoute();
const router = useRouter();
const orderId = Number(route.params.orderId);
const report = ref<InspectionReportDto | null>(null);
const loading = ref(false);
/** 导出语言：与后端 ReportText 一致，zh-CN / en-US。 */
const lang = ref<'zh-CN' | 'en-US'>('zh-CN');
/** 正在导出的格式，用于按钮 loading（空串表示空闲）。 */
const exporting = ref<'' | ReportExportFormat>('');
/** 发送中（预检 + 确认 + 投递整体）。 */
const sending = ref(false);
/** 发送渠道：Screen 恒可用；Email 需服务端 Iqc:Smtp.Enabled=true（未启用时后端会给出明确失败原因）。 */
const channel = ref<'Screen' | 'Email'>('Screen');
/** 最近一次发送回执。 */
const sentInfo = ref<ReportSendResultDto | null>(null);
/** 正在生成复检单（按钮 loading）。 */
const rechecking = ref(false);

/**
 * 发起复检（FR-03 / §4.3）：仅对已锁定（审核完成）的单开放。
 * 看到不合格报告后往往当场就想重检，所以这个入口放在报告页而不只是查询页。
 */
async function doRecheck() {
  const r = report.value;
  if (!r || rechecking.value) return;
  if (r.status !== 'Completed') {
    ElMessage.warning('只有审核完成的检验单才能发起复检；未完成的单请直接继续录入');
    return;
  }
  try {
    await ElMessageBox.confirm(
      `确定对 ${r.orderNo} 发起复检？将生成一张新的检验单（检验次数 +1，原单号指向 ${r.orderNo}），原单数据永久保留且不会被修改。`,
      '发起复检',
      { type: 'warning', confirmButtonText: '生成复检单', cancelButtonText: '取消' },
    );
  } catch {
    return; // 用户取消，无副作用
  }
  rechecking.value = true;
  try {
    const res = await recheckOrder(r.orderID);
    ElMessage.success(`已生成复检单 ${res.orderNo}（第 ${res.inspectCount} 次检验），即将进入录入页`);
    router.push({ path: '/entry', query: { orderId: String(res.orderID) } });
  } catch (e: any) {
    // 409（已有未完成复检单 / 状态已变）被全局拦截器静默，这里单独提示
    if (e?.response?.status === 409) {
      ElMessage.warning(e.response.data?.message ?? '当前检验单不满足复检条件');
    }
  } finally {
    rechecking.value = false;
  }
}

/**
 * 发送给供应商（两段式）：先预检拿收件人，弹二次确认，再带 confirmed=true 真正发送。
 * 预检不落库，取消确认即完全无副作用。
 */
async function doSend() {
  if (!orderId || sending.value) return;
  sending.value = true;
  try {
    const preview = await previewReportSend(orderId, channel.value, lang.value);
    if (!preview.canSend) {
      ElMessage.error(preview.message);
      return;
    }

    // 用 VNode 而不是拼接 HTML：收件人来自数据库，避免字符串拼接带来的注入风险
    const content = h('div', { style: 'line-height:1.8' }, [
      h('div', `渠道：${preview.channel}`),
      h('div', `主题：${preview.subject ?? '—'}`),
      h('div', '收件人：'),
      ...preview.recipients.map((r) =>
        h('div', { style: 'padding-left:14px' }, `${r.name}${r.email ? ` <${r.email}>` : '（缺邮箱）'}`),
      ),
      h('div', { style: 'margin-top:10px;color:#e24b4a' }, '发送后不可撤回，请确认收件人无误。'),
    ]);

    try {
      await ElMessageBox.confirm(content, '发送前确认', {
        confirmButtonText: '确认发送',
        cancelButtonText: '取消',
        type: 'warning',
      });
    } catch {
      return; // 用户取消：不投递、无副作用
    }

    const result = await sendReport({
      orderID: orderId,
      channel: preview.channel,
      confirmed: true,
      language: lang.value,
    });
    sentInfo.value = result;
    if (result.success) ElMessage.success(result.message);
    else ElMessage.error(result.message);
  } catch (e: any) {
    // 后端把「收件人缺失 / 渠道不支持」作为 400 + 可读文案返回
    const msg = e?.response?.status === 400 ? e.response.data?.message : null;
    ElMessage.error(msg ?? '发送失败');
  } finally {
    sending.value = false;
  }
}

async function doExport(format: ReportExportFormat) {
  if (!orderId || exporting.value) return;
  exporting.value = format;
  try {
    await exportReport(orderId, format, lang.value);
    ElMessage.success(format === 'xlsx' ? 'Excel 已开始下载' : 'PDF 已开始下载');
  } catch (e: any) {
    // 服务端缺中文字体时返回 400 与可读文案，这里兜底提示，避免只有控制台报错
    if (e?.response?.status === 400) ElMessage.error('导出失败：服务端未配置可用的中文字体');
  } finally {
    exporting.value = '';
  }
}

async function load() {
  if (!orderId) return;
  loading.value = true;
  try {
    report.value = await getReport(orderId);
  } catch (e: any) {
    if (e?.response?.status === 404) ElMessage.error('检验单不存在');
  } finally {
    loading.value = false;
  }
}

function printReport() {
  window.print();
}

function dispLabel(d: string): string {
  return d === 'Accept' ? '接收' : d === 'Reject' ? '拒收' : d === 'Concession' ? '让步接收' : d;
}
function itemResultLabel(r: string): string {
  return r === 'Pass' ? '合格' : r === 'Fail' ? '不合格' : r === 'NA' ? '不适用' : r === 'Pending' ? '待判定' : r;
}

onMounted(load);
</script>

<template>
  <div class="report-page" v-loading="loading">
    <el-card v-if="report" class="card">
      <template #header>
        <span class="card-title">检验报告 · {{ report.orderNo }}</span>
        <span class="header-actions">
          <el-select v-model="lang" size="small" class="lang-select">
            <el-option label="中文" value="zh-CN" />
            <el-option label="English" value="en-US" />
          </el-select>
          <el-button size="small" :loading="exporting === 'xlsx'" @click="doExport('xlsx')">导出 Excel</el-button>
          <el-button size="small" :loading="exporting === 'pdf'" @click="doExport('pdf')">导出 PDF</el-button>
          <el-select v-model="channel" size="small" class="channel-select">
            <el-option label="屏幕回执" value="Screen" />
            <el-option label="邮件 Email" value="Email" />
          </el-select>
          <el-button size="small" type="primary" :loading="sending" @click="doSend">发送给供应商</el-button>
          <el-button
            v-if="report.status === 'Completed'"
            size="small"
            type="warning"
            :loading="rechecking"
            @click="doRecheck"
          >发起复检</el-button>
          <el-button text type="primary" @click="printReport">打印</el-button>
          <!-- 水印由服务端生成，页面不提供开关；提前说明，避免用户以为是导出件被污染 -->
          <span class="hint">导出件含水印：单号 / 件号 / 生成时间</span>
        </span>
      </template>

      <div v-if="sentInfo" class="sent-banner">
        已发送（渠道 {{ sentInfo.channel }}）至 {{ sentInfo.receiver ?? '—' }} · 日志 #{{ sentInfo.logID }} ·
        {{ sentInfo.sentAt }}
      </div>

      <el-descriptions :column="3" border size="small" class="desc">
        <el-descriptions-item label="检验单号">{{ report.orderNo }}</el-descriptions-item>
        <el-descriptions-item label="收货单 / 行">{{ report.rcNumber ?? '—' }} / {{ report.rcLineNo }}</el-descriptions-item>
        <el-descriptions-item label="PO / 行">{{ report.poNumber ?? '—' }} / {{ report.poLineNo ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="物料">{{ report.itemCode }} {{ report.itemName ?? '' }}</el-descriptions-item>
        <el-descriptions-item label="供应商">
          {{ report.supplierCode ?? '—' }} {{ report.supplierName ?? '' }}
        </el-descriptions-item>
        <el-descriptions-item label="检验次数">
          {{ report.inspectCount }}
          <span v-if="report.originalOrderNo" class="hint">（复检自 {{ report.originalOrderNo }}）</span>
        </el-descriptions-item>
        <el-descriptions-item label="检验员">{{ report.createUserName ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="状态">{{ report.status }}</el-descriptions-item>
        <el-descriptions-item label="整批处置">{{ dispLabel(report.disposition) }}</el-descriptions-item>
        <el-descriptions-item label="处置批准人">{{ report.dispositionApprover ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="创建时间">{{ report.createTime }}</el-descriptions-item>
        <el-descriptions-item label="提交时间">{{ report.submitTime ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="处置日期">{{ report.dispositionDate ?? '—' }}</el-descriptions-item>
      </el-descriptions>

      <div class="summary-line">
        <span>检验项总数：<b>{{ report.itemCount }}</b></span>
        <span>不合格项数：<b :class="{ danger: report.failItemCount > 0 }">{{ report.failItemCount }}</b></span>
        <span class="hint">报告生成时间：{{ report.generatedAt }}</span>
      </div>

      <el-table :data="report.items" border stripe style="width:100%">
        <el-table-column prop="itemName" label="检验项" min-width="160" />
        <el-table-column prop="category" label="类别" width="110" />
        <el-table-column label="单项结论" width="120">
          <template #default="{ row }">
            <el-tag
              :type="row.itemResult === 'Fail' ? 'danger' : row.itemResult === 'Pass' ? 'success' : 'info'"
              effect="light"
            >{{ itemResultLabel(row.itemResult) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="关键项" width="80" align="center">
          <template #default="{ row }">{{ row.isKeyItem ? '✓' : '—' }}</template>
        </el-table-column>
        <el-table-column label="禁让步" width="80" align="center">
          <template #default="{ row }">{{ row.forbidConcession ? '✓' : '—' }}</template>
        </el-table-column>
        <el-table-column prop="sampleCount" label="抽检件数" width="100" align="center" />
        <el-table-column prop="failCount" label="不合格件数" width="110" align="center">
          <template #default="{ row }"><b :class="{ danger: row.failCount > 0 }">{{ row.failCount }}</b></template>
        </el-table-column>
      </el-table>
    </el-card>
    <el-empty v-else-if="!loading" description="暂无报告数据" />
  </div>
</template>

<style scoped>
.report-page {
  max-width: 1100px;
  margin: 0 auto;
  min-height: 200px;
}
.card {
  margin-bottom: 16px;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.header-actions {
  display: flex;
  gap: 8px;
  align-items: center;
  float: right;
}
.lang-select {
  width: 100px;
}
.channel-select {
  width: 120px;
}
.summary-line {
  display: flex;
  gap: 24px;
  align-items: center;
  flex-wrap: wrap;
  margin: 14px 0;
  font-size: 14px;
}
.hint {
  color: #6b7280;
  font-size: 12px;
}
.sent-banner {
  background: #e6f6ef;
  border: 1px solid #b7e3cd;
  color: #1d9e75;
  padding: 8px 12px;
  border-radius: 8px;
  font-size: 12px;
  margin-bottom: 12px;
}
.danger {
  color: #e24b4a;
}
</style>
