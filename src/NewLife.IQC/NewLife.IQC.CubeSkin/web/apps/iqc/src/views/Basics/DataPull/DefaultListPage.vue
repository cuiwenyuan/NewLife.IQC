<!--
  主数据拉取（Doc/21）：菜单 Section 覆盖入口。
  控制器只提供 Capability / Status / 三个拉取动作，页面全部走 JSON。
-->
<template>
  <div class="iqc-page" v-loading="loading">
    <el-alert
      v-if="limitTip"
      type="warning"
      :closable="false"
      show-icon
      class="limit-tip"
      :title="limitTip"
    />

    <el-card shadow="never" class="card">
      <template #header>
        <div class="card-head">
          <span>同步水位</span>
          <span class="head-right">
            <span class="who">{{ who }}</span>
            <el-button size="small" :loading="loading" @click="loadStatus">刷新</el-button>
          </span>
        </div>
      </template>

      <el-descriptions v-if="status" :column="3" border size="small">
        <el-descriptions-item label="收货单定时任务">
          {{ status.receiptSyncEnabled ? '启用' : '停用' }}
          <el-tag :type="status.receiptSyncConfigured ? 'success' : 'danger'" size="small">
            {{ status.receiptSyncConfigured ? '已配置' : '未配置' }}
          </el-tag>
        </el-descriptions-item>
        <el-descriptions-item label="主数据定时任务">
          {{ status.masterDataPullEnabled ? '启用' : '停用' }}
          <el-tag :type="status.masterDataPullConfigured ? 'success' : 'danger'" size="small">
            {{ status.masterDataPullConfigured ? '已配置' : '未配置' }}
          </el-tag>
        </el-descriptions-item>
        <el-descriptions-item label="数据截至">{{ formatTime(status.serverTime) }}</el-descriptions-item>

        <el-descriptions-item label="收货单上次同步">
          {{ formatTime(status.receiptLastSyncTime) }}
          <div class="sub">{{ status.receiptLastSummary || '暂无摘要' }}</div>
        </el-descriptions-item>
        <el-descriptions-item label="供应商上次同步">
          {{ formatTime(status.supplierLastSyncTime) }}
          <div class="sub">{{ status.supplierLastSummary || '暂无摘要' }}</div>
        </el-descriptions-item>
        <el-descriptions-item label="物料上次同步">
          {{ formatTime(status.itemMasterLastSyncTime) }}
          <div class="sub">{{ status.itemMasterLastSummary || '暂无摘要' }}</div>
        </el-descriptions-item>
      </el-descriptions>
      <div v-else class="empty">（尚未取到同步状态）</div>
    </el-card>

    <el-row :gutter="16">
      <el-col v-for="item in actions" :key="item.key" :xs="24" :lg="8">
        <el-card v-if="canWrite" shadow="never" class="card">
          <template #header>
            <div class="card-head">
              <span>{{ item.title }}</span>
              <el-tag size="small" type="warning">写操作</el-tag>
            </div>
          </template>
          <p class="tip">{{ item.tip }}</p>
          <el-form label-position="top" size="default">
            <el-form-item label="起始时间（留空按水位增量）">
              <el-date-picker
                v-model="since"
                type="datetime"
                placeholder="留空则按上次水位"
                value-format="YYYY-MM-DDTHH:mm:ss"
                style="width: 100%"
              />
            </el-form-item>
            <el-button type="warning" :loading="running === item.key" @click="ask(item)">
              {{ item.title }}
            </el-button>
            <div v-if="running === item.key" class="confirm-bar">
              <span>确认按{{ since ? '所选起始时间' : '上次水位' }}{{ item.title }}？</span>
              <el-button type="danger" size="small" @click="doPull(item)">确认</el-button>
              <el-button size="small" @click="running = ''">取消</el-button>
            </div>
          </el-form>
        </el-card>
      </el-col>
    </el-row>

    <ResultPanel :ok="result.ok" :text="result.text" />
  </div>
</template>

<script setup lang="ts">
  import { onMounted, ref } from 'vue';
  import { apiGet, apiPostForm, describeResult } from '../../../api/admin';
  import type { PullResult, SyncStatus } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import { formatTime, useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcDataPullPage' });

  const PREFIX = '/api/Basics/DataPull';

  const { canWrite, who, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '手动拉取按钮已隐藏。',
  });

  interface PullAction {
    key: string;
    title: string;
    action: string;
    tip: string;
  }

  const actions: PullAction[] = [
    {
      key: 'receipts',
      title: '拉取收货单',
      action: 'PullReceipts',
      tip: '从 ERP/OA 拉取收货单并按方案生成待检验单；重复单按收货单号跳过。',
    },
    {
      key: 'suppliers',
      title: '拉取供应商',
      action: 'PullSuppliers',
      tip: '按水位增量同步供应商主数据；未配置上游地址时只给出提示，不写水位。',
    },
    {
      key: 'item-masters',
      title: '拉取物料',
      action: 'PullItemMasters',
      tip: '按水位增量同步物料主数据；产品分类由检验员在「产品分类」页自行维护。',
    },
  ];

  const loading = ref(false);
  const running = ref('');
  const since = ref('');
  const status = ref<(SyncStatus & { serverTime?: string }) | null>(null);

  async function loadStatus() {
    try {
      const json = await apiGet<SyncStatus & { serverTime?: string }>(`${PREFIX}/Status`);
      if (json.code !== 0) {
        setResult(false, json.message || '同步状态读取失败');
        return;
      }
      status.value = json.data || null;
    } catch (e) {
      handle(e);
    }
  }

  function ask(item: PullAction) {
    running.value = item.key;
  }

  async function doPull(item: PullAction) {
    running.value = '';
    try {
      const json = await apiPostForm<PullResult>(`${PREFIX}/${item.action}`, since.value ? { since: since.value } : {});
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) await loadStatus();
    } catch (e) {
      handle(e);
    }
  }

  onMounted(async () => {
    loading.value = true;
    await loadCapability();
    await loadStatus();
    loading.value = false;
  });
</script>
