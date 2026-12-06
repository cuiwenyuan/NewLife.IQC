<!--
  重算归族（Doc/18、Doc/21）：从 ItemMasterController 拆出的独立运维页。
  只给 ProductFamilyId 为空的料号按物料组映射补族，不覆盖人工归属。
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
          <span>重算归族</span>
          <span class="head-right"><span class="who">{{ who }}</span></span>
        </div>
      </template>

      <p class="tip">
        按 <code>IQC_ItemGroupMap</code> 映射给产品族为空的启用料号补归属。已人工指定产品族的料号不会被覆盖；
        未命中映射的料号补好映射后可再次重算。
      </p>

      <el-button v-if="canWrite" type="warning" :loading="running" @click="ask">开始重算</el-button>
      <div v-if="running" class="confirm-bar">
        <span>确认按当前物料组映射重算归族？该动作只填空缺，不覆盖人工归属。</span>
        <el-button type="danger" size="small" @click="doRecalc">确认重算</el-button>
        <el-button size="small" @click="running = false">取消</el-button>
      </div>

      <el-alert
        v-if="summary"
        class="alert"
        :type="summary.ok ? 'success' : 'error'"
        :closable="false"
        show-icon
        :title="summary.ok ? '重算完成' : '重算失败'"
        :description="summary.text"
      />
    </el-card>

    <ResultPanel :ok="result.ok" :text="result.text" />
  </div>
</template>

<script setup lang="ts">
  import { onMounted, ref } from 'vue';
  import { apiPostForm, describeResult } from '../../../api/admin';
  import type { FamilyRecalcResult } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import { useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcFamilyRecalcPage' });

  const PREFIX = '/api/Basics/FamilyRecalc';

  const { canWrite, who, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '重算按钮已隐藏。',
  });

  const loading = ref(false);
  const running = ref(false);
  const summary = ref<{ ok: boolean; text: string } | null>(null);

  function ask() {
    running.value = true;
  }

  async function doRecalc() {
    running.value = false;
    try {
      const json = await apiPostForm<FamilyRecalcResult>(`${PREFIX}/Recalc`, {}, 'Recalc');
      const r = describeResult(json);
      setResult(r.ok, r.text);
      summary.value = r;
    } catch (e) {
      handle(e);
      summary.value = { ok: result.ok, text: result.text };
    }
  }

  onMounted(async () => {
    loading.value = true;
    await loadCapability();
    loading.value = false;
  });
</script>
