<!--
  检验方案（Menu 57）列表页覆盖（Doc/21）：标准 Cube 引擎驱动列表与增删改，
  只追加一个行内「发布」动作——以前方案本体在本页维护、发布却只能在「检验方案绑定」页，
  建完方案不知道去哪发布；现在行内即可发布（/api/Basics/InspectPlan/Publish），
  与绑定页方案库 tab 同一服务（PlanBindingService.Publish），不另起炉灶。
-->
<template>
  <div class="iqc-page">
    <el-alert
      v-if="limitTip"
      type="warning"
      :closable="false"
      show-icon
      class="limit-tip"
      :title="limitTip"
    />

    <CubeTable :context="ctx" :extra-row-actions="rowActions" class="plan-table">
      <!-- 状态列：tag 着色，与绑定页方案库 tab 同一口径 -->
      <template #col-Status="{ value }">
        <el-tag :type="value === 'Published' ? 'success' : value === 'Freezed' ? 'info' : 'warning'" size="small" effect="light">
          {{ statusText(value) }}
        </el-tag>
      </template>

      <!-- 类别列：英文业务码转中文 -->
      <template #col-Category="{ value }">
        {{ categoryText(value) }}
      </template>
    </CubeTable>

    <ResultPanel :ok="result.ok" :text="result.text" />
  </div>
</template>

<script setup lang="ts">
  import { onMounted } from 'vue';
  import { useRoute } from 'vue-router';
  import { ElMessage } from 'element-plus';
  import CubeTable from '@newlifex/cube-vue/core/components/CubeTable/CubeTable.vue';
  import { useCubeEngine } from '@newlifex/cube-vue/core/engine/useCubeEngine';
  import type { CubeRowAction } from '@newlifex/cube-vue/core/components/CubeTable/types';
  import { getValueByKey } from '@newlifex/cube-vue/core/utils/url';
  import { apiPostJson, describeResult } from '../../../api/admin';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import { useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcInspectPlanListPage' });

  const ROUTE_PATH = '/Basics/InspectPlan';
  const PREFIX = '/api/Basics/InspectPlan';

  // Capability 与 Publish 同一判据（ConfigurePlan 或菜单修改位），按钮显隐和接口 403 不会打起来
  const { canWrite, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '发布按钮已禁用。',
  });

  const route = useRoute();
  const ctx = useCubeEngine({ routePath: route.path || ROUTE_PATH });

  const STATUS_TEXT: Record<string, string> = {
    Draft: '草稿',
    Published: '已发布',
    Freezed: '已冻结',
  };

  function statusText(value: unknown): string {
    const key = String(value ?? '');
    return STATUS_TEXT[key] || key;
  }

  const CATEGORY_TEXT: Record<string, string> = {
    Visual: '外观',
    Dimension: '尺寸',
    Function: '功能',
  };

  function categoryText(value: unknown): string {
    const key = String(value ?? '');
    return CATEGORY_TEXT[key] || key;
  }

  /** 与绑定页方案库 tab 同一发布口径：已发布且启用时禁用（重复发布=冻结旧版），其余状态都可发。 */
  const rowActions: CubeRowAction[] = [
    {
      key: 'publish',
      label: '发布',
      type: 'success',
      disabled: (row) => {
        if (!canWrite.value) return true;
        const status = String(getValueByKey(row, 'Status') ?? '');
        const enable = getValueByKey(row, 'Enable');
        return status === 'Published' && enable !== false;
      },
      onClick: async (row) => {
        const id = Number(getValueByKey(row, 'Id') ?? 0);
        if (id <= 0) return;
        try {
          const json = await apiPostJson<{ message: string; changed: number }>(`${PREFIX}/Publish`, { planId: id });
          const r = describeResult(json);
          if (r.ok) {
            setResult(true, json.data?.message || r.text);
            ElMessage.success(json.data?.message || r.text);
            ctx.refresh();
          } else {
            setResult(false, r.text);
            ElMessage.error(r.text);
          }
        } catch (e) {
          handle(e);
        }
      },
    },
  ];

  onMounted(async () => {
    await loadCapability();
  });
</script>
