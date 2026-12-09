<!--
  尺寸规格导入（Doc/14、Doc/18、Doc/21）：菜单 Section 覆盖入口。
  模板下载 / 复制 / Excel 导入 / 单料号导出全部走 /api/Basics/DimensionSpecImport/*。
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

    <el-card shadow="never" class="card stats">
      <template #header>
        <div class="card-head">
          <span>维护概览</span>
          <span class="head-right">
            <span class="who">{{ who }}</span>
            <el-button size="small" :loading="loading" @click="loadAll">刷新</el-button>
          </span>
        </div>
      </template>
      <el-row :gutter="12">
        <el-col :xs="24" :sm="8">
          <el-statistic title="启用料号" :value="stats.enabledItems" class="stat" />
        </el-col>
        <el-col :xs="24" :sm="8">
          <el-statistic title="已配产品分类" :value="stats.withCategory" class="stat ok" />
        </el-col>
        <el-col :xs="24" :sm="8">
          <el-statistic title="规格待补齐" :value="stats.incompleteItems" class="stat bad" />
        </el-col>
      </el-row>
    </el-card>

    <el-row :gutter="16">
      <!-- 1. 模板与导入 -->
      <el-col :xs="24" :lg="12">
        <el-card shadow="never" class="card">
          <template #header>
            <div class="card-head">
              <span>Excel 长表导入</span>
              <el-tag size="small" type="warning">写操作</el-tag>
            </div>
          </template>
          <p class="tip">一行 = 一个料号 + 一个测量项。导入按自然键 (ItemCode, InspectItemCode) 覆盖；任一行有误则整批不落库。</p>
          <div class="toolbar">
            <el-button size="small" @click="downloadTemplate">下载模板</el-button>
            <el-upload
              :auto-upload="false"
              :limit="1"
              accept=".xlsx"
              :on-change="onFileChange"
              :show-file-list="true"
            >
              <el-button size="small" type="primary">选择 xlsx</el-button>
            </el-upload>
            <el-button v-if="canWrite" size="small" type="warning" :disabled="!file" @click="doImport">
              开始导入
            </el-button>
          </div>
          <div class="tip small">文件上限 10MB，仅支持 .xlsx（模板即为 .xlsx）。</div>
        </el-card>
      </el-col>

      <!-- 2. 复制规格 -->
      <el-col :xs="24" :lg="12">
        <el-card shadow="never" class="card">
          <template #header>
            <div class="card-head">
              <span>从料号复制</span>
              <el-tag size="small" type="warning">写操作</el-tag>
            </div>
          </template>
          <p class="tip">选一个已有规格的源料号，把规格行复制到目标料号；可只勾选部分测量项。</p>
          <el-form label-position="top" size="small">
            <el-form-item label="源料号">
              <!-- 远程搜索（2026-12-09）：料号数千条，整表塞进下拉会卡；输入才查，最多列 50 条 -->
              <el-select
                v-model="copyForm.sourceItemCode"
                filterable
                remote
                reserve-keyword
                clearable
                :remote-method="searchSources"
                :loading="sourceLoading"
                placeholder="输入料号 / 名称 / 模板搜索，如 M1001"
                style="width: 100%"
                @change="loadRows"
              >
                <el-option
                  v-for="s in sources"
                  :key="s.itemCode"
                  :label="`${s.itemCode} ${s.itemName || ''}（${s.specCount} 行 ${s.dimensionPlanTitle || ''}）`"
                  :value="s.itemCode"
                />
              </el-select>
              <div class="hint">
                共 {{ sourceTotal }} 个已有规格的料号{{ sources.length < sourceTotal ? `，当前列出前 ${sources.length} 个，可继续输入缩小范围` : '' }}。
              </div>
            </el-form-item>
            <el-form-item label="目标料号（逗号/分号/空格/换行分隔）">
              <el-input v-model="copyForm.targetItemCodes" type="textarea" :rows="2" placeholder="例如：M1001, M1002" />
            </el-form-item>
            <el-row :gutter="12">
              <el-col :span="12">
                <el-form-item label="冲突策略">
                  <el-select v-model="copyForm.strategy" style="width: 100%">
                    <el-option label="覆盖已有（Overwrite）" value="Overwrite" />
                    <el-option label="跳过已有（Skip）" value="Skip" />
                    <el-option label="遇冲突报错（Error）" value="Error" />
                  </el-select>
                </el-form-item>
              </el-col>
              <el-col :span="12">
                <el-form-item label="连带绑定测量模板">
                  <el-switch v-model="copyForm.copyDimensionPlan" />
                </el-form-item>
              </el-col>
            </el-row>
            <el-form-item label="复制的测量项（不选 = 全部）">
              <el-checkbox-group v-model="copyForm.inspectItemCodes">
                <el-checkbox v-for="r in rows" :key="r.inspectItemCode" :value="r.inspectItemCode">
                  {{ r.inspectItemCode }}（{{ r.itemName || '—' }}）
                </el-checkbox>
              </el-checkbox-group>
              <div v-if="rows.length === 0" class="hint">选择源料号后显示其规格行。</div>
            </el-form-item>
            <el-button v-if="canWrite" type="warning" :disabled="!canCopy" @click="doCopy">复制规格</el-button>
            <el-button size="small" :disabled="!copyForm.sourceItemCode" @click="exportForSource">导出源料号规格</el-button>
          </el-form>
        </el-card>
      </el-col>
    </el-row>

    <ResultPanel :ok="result.ok" :text="result.text" />

    <!-- 导入错误明细（2026-12-09）：以前只显示「N 行有误」，用户拿着 Excel 对不出错在哪行 -->
    <el-card v-if="importErrors.length > 0" shadow="never" class="card error-card">
      <template #header>
        <div class="card-head">
          <span>导入错误明细（{{ importErrors.length }} 行，整批未落库）</span>
          <el-button size="small" @click="importErrors = []">收起</el-button>
        </div>
      </template>
      <el-table :data="importErrors" size="small" border max-height="320">
        <el-table-column prop="rowNo" label="Excel 行号" width="110" />
        <el-table-column prop="itemCode" label="料号" min-width="140" />
        <el-table-column prop="inspectItemCode" label="测量项" min-width="140" />
        <el-table-column prop="message" label="错误原因" min-width="260" />
      </el-table>
    </el-card>
  </div>
</template>

<script setup lang="ts">
  import { computed, onMounted, reactive, ref } from 'vue';
  import type { UploadFile } from 'element-plus';
  import {
    apiDownload,
    apiGet,
    apiPostJson,
    apiUpload,
    describeResult,
    saveBlob,
  } from '../../../api/admin';
  import type {
    DimensionSpecCopyRequest,
    DimensionSpecImportError,
    DimensionSpecImportResult,
    DimensionSpecSource,
    DimensionSpecSourcePage,
    DimensionSpecSourceRow,
    DimensionSpecStats,
  } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import { useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcDimensionSpecImportPage' });

  const PREFIX = '/api/Basics/DimensionSpecImport';

  const { canWrite, who, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '导入与复制按钮已隐藏。',
  });

  const loading = ref(false);
  const file = ref<File | null>(null);
  const sources = ref<DimensionSpecSource[]>([]);
  const sourceTotal = ref(0);
  const sourceLoading = ref(false);
  const rows = ref<DimensionSpecSourceRow[]>([]);
  const stats = reactive<DimensionSpecStats>({ withCategory: 0, enabledItems: 0, incompleteItems: 0 });
  /** 最近一次导入的错误行（整批未落库时逐行列出，帮用户对着 Excel 排错）。 */
  const importErrors = ref<DimensionSpecImportError[]>([]);
  const copyForm = reactive<DimensionSpecCopyRequest>({
    sourceItemCode: '',
    targetItemCodes: '',
    inspectItemCodes: [],
    strategy: 'Overwrite',
    copyDimensionPlan: false,
  });

  const canCopy = computed(
    () => !!copyForm.sourceItemCode && copyForm.targetItemCodes.trim().length > 0 && canWrite.value,
  );

  function onFileChange(uploadFile: UploadFile) {
    file.value = uploadFile.raw || null;
  }

  async function loadStats() {
    try {
      const json = await apiGet<DimensionSpecStats>(`${PREFIX}/Stats`);
      if (json.code !== 0) {
        setResult(false, json.message || '统计读取失败');
        return;
      }
      Object.assign(stats, json.data || {});
    } catch (e) {
      handle(e);
    }
  }

  /** 远程搜索源料号：输入才查，服务端最多回 50 条 + 命中总数。 */
  async function searchSources(keyword = '') {
    sourceLoading.value = true;
    try {
      const params = new URLSearchParams({ keyword: keyword.trim() });
      const json = await apiGet<DimensionSpecSourcePage>(`${PREFIX}/Sources?${params.toString()}`);
      if (json.code !== 0) {
        setResult(false, json.message || '源料号读取失败');
        return;
      }
      sources.value = json.data?.items || [];
      sourceTotal.value = json.data?.total || 0;
    } catch (e) {
      handle(e);
    } finally {
      sourceLoading.value = false;
    }
  }

  async function loadRows() {
    rows.value = [];
    copyForm.inspectItemCodes = [];
    if (!copyForm.sourceItemCode) return;
    try {
      const json = await apiGet<DimensionSpecSourceRow[]>(
        `${PREFIX}/Rows?itemCode=${encodeURIComponent(copyForm.sourceItemCode)}`,
      );
      if (json.code !== 0) {
        setResult(false, json.message || '规格行读取失败');
        return;
      }
      rows.value = json.data || [];
    } catch (e) {
      handle(e);
    }
  }

  async function loadAll() {
    loading.value = true;
    await Promise.all([loadStats(), searchSources('')]);
    loading.value = false;
  }

  async function download(path: string) {
    try {
      const { blob, fileName } = await apiDownload(path);
      saveBlob(blob, fileName);
      setResult(true, `已下载 ${fileName}（${blob.size} 字节）`);
    } catch (e) {
      handle(e);
    }
  }

  function downloadTemplate() {
    return download(`${PREFIX}/Template`);
  }

  function exportForSource() {
    return download(`${PREFIX}/Export?itemCode=${encodeURIComponent(copyForm.sourceItemCode)}`);
  }

  async function doImport() {
    if (!file.value) return;
    try {
      const json = await apiUpload<DimensionSpecImportResult>(`${PREFIX}/Import`, file.value);
      const r = describeResult(json);
      // 无论成败都记录错误明细：失败=整批未落库的错行；成功=空（新导入清掉上一轮的旧错误）
      importErrors.value = json.data?.errors || [];
      setResult(r.ok, r.text);
      if (r.ok) await loadAll();
    } catch (e) {
      handle(e);
    }
  }

  async function doCopy() {
    try {
      const json = await apiPostJson(`${PREFIX}/Copy`, { ...copyForm });
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) await loadAll();
    } catch (e) {
      handle(e);
    }
  }

  onMounted(async () => {
    await loadCapability();
    await loadAll();
  });
</script>
