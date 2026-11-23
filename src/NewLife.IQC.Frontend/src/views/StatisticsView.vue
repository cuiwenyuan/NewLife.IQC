<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import { getDefectAnalysis, getStatisticsOverview } from '../api/statistics';
import type { DefectAnalysisDto, RankItemDto, StatsOverviewDto } from '../types/api';
import { buildCategoryBars, buildPareto } from '../utils/statisticsChart';

const loading = ref(false);
const data = ref<StatsOverviewDto | null>(null);
/** 缺陷分析（C-11）：与概览分开存，任一失败不影响另一块。 */
const defect = ref<DefectAnalysisDto | null>(null);
const defectError = ref(false);

/** 默认区间：近 30 天（含今天），与后端 DefaultDays 一致。 */
function defaultRange(): [string, string] {
  const to = new Date();
  const from = new Date();
  from.setDate(from.getDate() - 29);
  const fmt = (d: Date) => {
    const m = `${d.getMonth() + 1}`.padStart(2, '0');
    const day = `${d.getDate()}`.padStart(2, '0');
    return `${d.getFullYear()}-${m}-${day}`;
  };
  return [fmt(from), fmt(to)];
}

const form = reactive({
  range: defaultRange() as [string, string],
  dimension: 'day',
  top: 10,
});

const quickRanges = [
  { text: '近 7 天', days: 7 },
  { text: '近 30 天', days: 30 },
  { text: '近 90 天', days: 90 },
];

function applyQuick(days: number) {
  const to = new Date();
  const from = new Date();
  from.setDate(from.getDate() - (days - 1));
  const fmt = (d: Date) => {
    const m = `${d.getMonth() + 1}`.padStart(2, '0');
    const day = `${d.getDate()}`.padStart(2, '0');
    return `${d.getFullYear()}-${m}-${day}`;
  };
  form.range = [fmt(from), fmt(to)];
  load();
}

async function load() {
  loading.value = true;
  const query = {
    dateFrom: form.range?.[0] || null,
    dateTo: form.range?.[1] || null,
  };

  try {
    data.value = await getStatisticsOverview({ ...query, dimension: form.dimension, top: form.top });
  } catch {
    data.value = null; // 拦截器已提示（400 会带具体原因，如区间超 366 天）
  }

  // 缺陷分析单独 try：新端点若未部署（404）也不该把合格率看板一起打空
  defectError.value = false;
  try {
    defect.value = await getDefectAnalysis({ ...query, top: form.top });
  } catch {
    defect.value = null;
    defectError.value = true;
  }

  loading.value = false;
}

// ---- 展示辅助 ----
function rate(v?: number | null): string {
  if (v == null) return '—';
  return `${(v * 100).toFixed(1)}%`;
}

function rateType(v?: number | null): '' | 'success' | 'warning' | 'danger' {
  if (v == null) return '';
  if (v >= 0.95) return 'success';
  if (v >= 0.9) return 'warning';
  return 'danger';
}

function rankName(row: RankItemDto): string {
  return row.name || row.code;
}

/**
 * 趋势图：柱＝批次总数，折线＝合格率（0~100%，右轴）。
 * 不用图表库（内网构建不引额外依赖），直接算坐标画 SVG。
 */
const chart = computed(() => {
  const pts = data.value?.trend ?? [];
  if (pts.length === 0) return null;

  const W = 960;
  const H = 300;
  const padL = 48;
  const padR = 52;
  const padT = 18;
  const padB = 36;
  const innerW = W - padL - padR;
  const innerH = H - padT - padB;

  const maxTotal = Math.max(1, ...pts.map((p) => p.total));
  const band = innerW / pts.length;
  const barW = Math.max(3, Math.min(26, band * 0.55));

  const bars = pts.map((p, i) => {
    const h = (innerH * p.total) / maxTotal;
    return {
      x: padL + band * i + (band - barW) / 2,
      y: padT + innerH - h,
      h,
      w: barW,
      p,
    };
  });

  const dots = pts.map((p, i) => ({
    cx: padL + band * i + band / 2,
    cy: padT + innerH - innerH * Math.max(0, Math.min(1, p.acceptRate)),
    p,
  }));

  const linePath = dots.map((d, i) => `${i === 0 ? 'M' : 'L'}${d.cx.toFixed(1)},${d.cy.toFixed(1)}`).join(' ');

  // 左轴：批次数 4 段；右轴：合格率 0/50/100%
  const ticks = [0, 0.5, 1].map((t) => ({
    y: padT + innerH - innerH * t,
    total: Math.round(maxTotal * t),
    rate: `${Math.round(t * 100)}%`,
  }));

  // 横轴标签：桶多时按间隔抽稀，避免文字挤在一起
  const labelEvery = Math.ceil(pts.length / 10);
  const labels = pts.map((p, i) => ({
    x: padL + band * i + band / 2,
    text: p.period,
    show: i % labelEvery === 0 || i === pts.length - 1,
  }));

  return { W, H, padL, padR, padT, padB, innerW, innerH, maxTotal, bars, dots, linePath, ticks, labels };
});

/** Pareto 图：横向条 + 累计占比，关键少数（累计到 80%）用主色、其余淡化。几何计算在 utils 里（可单测）。 */
const pareto = computed(() => buildPareto(defect.value?.byDefect ?? []));

/** 类别分布条：按件数占比画短条，不需要坐标轴。 */
const categoryBars = computed(() => buildCategoryBars(defect.value?.byCategory ?? []));

onMounted(load);
</script>

<template>
  <div class="statistics-page">
    <el-card class="card">
      <template #header>
        <span class="card-title">统计看板（批次合格率）</span>
      </template>

      <el-form :inline="true" @submit.prevent="load">
        <el-form-item label="统计区间">
          <el-date-picker
            v-model="form.range"
            type="daterange"
            value-format="YYYY-MM-DD"
            start-placeholder="起始日"
            end-placeholder="截止日"
            style="width:250px"
          />
        </el-form-item>
        <el-form-item label="时间维度">
          <el-select v-model="form.dimension" style="width:110px">
            <el-option label="按天" value="day" />
            <el-option label="按周" value="week" />
            <el-option label="按月" value="month" />
          </el-select>
        </el-form-item>
        <el-form-item label="排行条数">
          <el-select v-model="form.top" style="width:90px">
            <el-option :label="5" :value="5" />
            <el-option :label="10" :value="10" />
            <el-option :label="20" :value="20" />
          </el-select>
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="loading" @click="load">统计</el-button>
          <el-button v-for="q in quickRanges" :key="q.days" @click="applyQuick(q.days)">{{ q.text }}</el-button>
        </el-form-item>
      </el-form>

      <el-alert type="info" :closable="false" show-icon class="note">
        <template #title>
          口径：统计对象是<b>批次</b>（一个 RC 行的一次检验记 1 批），只统计<b>已出结论</b>的批次
          （接受 / 拒收 / 让步接收）；合格率 = 接受 ÷（接受 + 拒收 + 让步），
          <b>让步接收计入不合格</b>但单独列出；按检验单<b>创建时间</b>归期。
        </template>
      </el-alert>
    </el-card>

    <el-card class="card" v-loading="loading">
      <template #header>
        <div class="card-head">
          <span class="card-title">总体指标</span>
          <span v-if="data" class="as-of">{{ data.dateFrom }} ~ {{ data.dateTo }}</span>
        </div>
      </template>

      <div class="tiles" v-if="data">
        <div class="tile">
          <div class="tile-label">检验单总数</div>
          <div class="tile-value">{{ data.summary.total }}</div>
          <div class="tile-hint">含未出结论</div>
        </div>
        <div class="tile">
          <div class="tile-label">已出结论</div>
          <div class="tile-value">{{ data.summary.judged }}</div>
          <div class="tile-hint">合格率分母</div>
        </div>
        <div class="tile">
          <div class="tile-label">合格（接受）</div>
          <div class="tile-value ok">{{ data.summary.accept }}</div>
        </div>
        <div class="tile">
          <div class="tile-label">不合格（拒收）</div>
          <div class="tile-value bad">{{ data.summary.reject }}</div>
        </div>
        <div class="tile">
          <div class="tile-label">让步接收</div>
          <div class="tile-value warn">{{ data.summary.concession }}</div>
          <div class="tile-hint">计入不合格</div>
        </div>
        <div class="tile">
          <div class="tile-label">批次合格率</div>
          <div class="tile-value" :class="rateType(data.summary.acceptRate)">{{ rate(data.summary.acceptRate) }}</div>
        </div>
        <div class="tile">
          <div class="tile-label">不合格率</div>
          <div class="tile-value">{{ rate(data.summary.rejectRate) }}</div>
          <div class="tile-hint">拒收 + 让步</div>
        </div>
        <div class="tile">
          <div class="tile-label">复检批次</div>
          <div class="tile-value">{{ data.summary.recheck }}</div>
          <div class="tile-hint">同 RC 行多次检验</div>
        </div>
      </div>
      <el-empty v-else description="暂无统计数据" :image-size="70" />
    </el-card>

    <el-card class="card" v-loading="loading">
      <template #header>
        <div class="card-head">
          <span class="card-title">时间趋势</span>
          <span class="legend">
            <i class="lg-bar"></i>批次总数
            <i class="lg-line"></i>合格率
          </span>
        </div>
      </template>

      <svg v-if="chart" class="chart" :viewBox="`0 0 ${chart.W} ${chart.H}`" preserveAspectRatio="xMidYMid meet">
        <!-- 网格与左右轴刻度 -->
        <g>
          <template v-for="t in chart.ticks" :key="t.y">
            <line
              :x1="chart.padL"
              :x2="chart.W - chart.padR"
              :y1="t.y"
              :y2="t.y"
              stroke="#ebeef5"
              stroke-width="1"
            />
            <text :x="chart.padL - 10" :y="t.y + 4" text-anchor="end" font-size="11" fill="#909399">{{ t.total }}</text>
            <text :x="chart.W - chart.padR + 10" :y="t.y + 4" text-anchor="start" font-size="11" fill="#909399">{{ t.rate }}</text>
          </template>
        </g>

        <!-- 柱：批次总数 -->
        <g>
          <rect
            v-for="b in chart.bars"
            :key="`bar-${b.p.period}`"
            :x="b.x"
            :y="b.y"
            :width="b.w"
            :height="b.h"
            fill="#cfe2f5"
            rx="2"
          >
            <title>{{ b.p.period }}：{{ b.p.total }} 批（合格 {{ b.p.accept }} / 拒收 {{ b.p.reject }} / 让步 {{ b.p.concession }}）</title>
          </rect>
        </g>

        <!-- 折线 + 点：合格率 -->
        <g>
          <path :d="chart.linePath" fill="none" stroke="#e6a23c" stroke-width="2" />
          <circle
            v-for="d in chart.dots"
            :key="`dot-${d.p.period}`"
            :cx="d.cx"
            :cy="d.cy"
            r="2.5"
            fill="#e6a23c"
          >
            <title>{{ d.p.period }}：合格率 {{ rate(d.p.acceptRate) }}</title>
          </circle>
        </g>

        <!-- 横轴标签 -->
        <g>
          <template v-for="l in chart.labels" :key="`lb-${l.text}`">
            <text
              v-if="l.show"
              :x="l.x"
              :y="chart.padT + chart.innerH + 20"
              text-anchor="middle"
              font-size="11"
              fill="#909399"
            >{{ l.text }}</text>
          </template>
        </g>
      </svg>
      <el-empty v-else description="区间内没有已出结论的批次" :image-size="70" />
    </el-card>

    <!-- 缺陷分析（C-11）：问题集中在哪里 -->
    <el-card class="card" v-loading="loading">
      <template #header>
        <div class="card-head">
          <span class="card-title">缺陷类型 Pareto</span>
          <span v-if="defect" class="as-of">
            {{ defect.judgedOrders }} 批已出结论 · {{ defect.totalDefects }} 件不合格 · {{ defect.defectKinds }} 种类型
          </span>
        </div>
      </template>

      <el-alert
        v-if="defectError"
        type="warning"
        :closable="false"
        show-icon
        title="缺陷分析加载失败（可能是服务未更新或区间参数不合法）；上方合格率看板不受影响。"
      />
      <template v-else-if="defect">
        <el-alert v-if="defect.uncodedRate > 0" type="warning" :closable="false" show-icon class="note-tight">
          <template #title>
            有 <b>{{ defect.uncodedDefects }}</b> 件（{{ rate(defect.uncodedRate) }}）未选择缺陷类型，未计入下方占比
            （分母 = 已分类 {{ defect.codedDefects }} 件）。录入时只写文字不点下拉，这张图就会失真。
          </template>
        </el-alert>

        <div class="pareto-summary" v-if="pareto">
          <span><b>前 {{ pareto.vitalCount }} 类</b>累计占 {{ rate(pareto.vitalCountRate) }}（深色条＝关键少数）</span>
          <span class="pareto-legend">单位：不合格件记录（同一批 3 件划伤记 3 条）</span>
        </div>

        <svg v-if="pareto" class="chart" :viewBox="`0 0 ${pareto.W} ${pareto.H}`" preserveAspectRatio="xMidYMid meet">
          <g>
            <template v-for="e in pareto.items" :key="`df-${e.defectCode}`">
              <text
                :x="pareto.nameW - 8"
                :y="e.textY + 4"
                text-anchor="end"
                font-size="12"
                :fill="e.vital ? '#303133' : '#909399'"
              >{{ e.name }}</text>
              <rect
                :x="e.barX"
                :y="e.barY"
                :width="e.barW"
                :height="e.barH"
                rx="2"
                :fill="e.vital ? '#409eff' : '#c6d8ea'"
              >
                <title>{{ e.name }}（{{ e.defectCode }}）：{{ e.count }} 件，占 {{ rate(e.share) }}，累计 {{ rate(e.cumulativeShare) }}</title>
              </rect>
              <text :x="pareto.countX" :y="e.textY + 4" font-size="11" fill="#606266">{{ e.count }} 件 · {{ rate(e.share) }}</text>
              <text :x="pareto.cumX" :y="e.textY + 4" text-anchor="end" font-size="11" fill="#909399">{{ rate(e.cumulativeShare) }}</text>
            </template>
          </g>
        </svg>
        <el-empty
          v-else
          :image-size="60"
          :description="defect.totalDefects === 0 ? '区间内没有不合格件记录' : '缺陷记录还没选类型，先补类型才有 Pareto'"
        />
      </template>
      <el-empty v-else description="缺陷分析暂无数据" :image-size="70" />
    </el-card>

    <div class="rank-row">
      <el-card class="card rank-card" v-loading="loading">
        <template #header>
          <span class="card-title">缺陷类别分布</span>
        </template>
        <div v-if="categoryBars.rows.length" class="cat-list">
          <div v-for="c in categoryBars.rows" :key="c.category" class="cat-row">
            <span class="cat-name">{{ c.label }}</span>
            <span class="cat-track">
              <i :style="{ width: `${Math.max(2, c.percent * 100)}%` }"></i>
            </span>
            <span class="cat-value">{{ c.count }} 件 · {{ rate(c.percent) }}</span>
          </div>
        </div>
        <el-empty v-else description="暂无已分类缺陷" :image-size="60" />
      </el-card>

      <el-card class="card rank-card" v-loading="loading">
        <template #header>
          <span class="card-title">关键项不合格 Top N</span>
        </template>
        <el-table :data="defect?.keyItemFails ?? []" border stripe size="small">
          <el-table-column label="检验项目" min-width="170">
            <template #default="{ row }">
              <div class="rank-name">{{ row.itemName || row.inspectItemCode }}</div>
              <div class="rank-code">{{ row.inspectItemCode }}</div>
            </template>
          </el-table-column>
          <el-table-column prop="failOrders" label="涉及批次" width="86" align="right" />
          <el-table-column prop="failItems" label="不合格件" width="90" align="right" />
          <el-table-column label="依据" min-width="140">
            <template #default="{ row }">
              <span class="basis" :title="row.basis || ''">{{ row.basis || '—' }}</span>
            </template>
          </el-table-column>
        </el-table>
      </el-card>
    </div>

    <div class="rank-row">
      <el-card class="card rank-card" v-loading="loading">
        <template #header>
          <span class="card-title">供应商排行（按批次数）</span>
        </template>
        <el-table :data="data?.bySupplier ?? []" border stripe size="small">
          <el-table-column label="供应商" min-width="160">
            <template #default="{ row }">
              <div class="rank-name">{{ rankName(row) }}</div>
              <div class="rank-code">{{ row.code }}</div>
            </template>
          </el-table-column>
          <el-table-column prop="total" label="批次" width="64" align="right" />
          <el-table-column prop="reject" label="拒收" width="64" align="right" />
          <el-table-column prop="concession" label="让步" width="64" align="right" />
          <el-table-column label="合格率" width="86" align="right">
            <template #default="{ row }">
              <el-tag :type="rateType(row.acceptRate)" effect="plain">{{ rate(row.acceptRate) }}</el-tag>
            </template>
          </el-table-column>
        </el-table>
      </el-card>

      <el-card class="card rank-card" v-loading="loading">
        <template #header>
          <span class="card-title">物料排行（按批次数）</span>
        </template>
        <el-table :data="data?.byItem ?? []" border stripe size="small">
          <el-table-column label="物料" min-width="160">
            <template #default="{ row }">
              <div class="rank-name">{{ rankName(row) }}</div>
              <div class="rank-code">{{ row.code }}</div>
            </template>
          </el-table-column>
          <el-table-column prop="total" label="批次" width="64" align="right" />
          <el-table-column prop="reject" label="拒收" width="64" align="right" />
          <el-table-column prop="concession" label="让步" width="64" align="right" />
          <el-table-column label="合格率" width="86" align="right">
            <template #default="{ row }">
              <el-tag :type="rateType(row.acceptRate)" effect="plain">{{ rate(row.acceptRate) }}</el-tag>
            </template>
          </el-table-column>
        </el-table>
      </el-card>
    </div>
  </div>
</template>

<style scoped>
.statistics-page {
  max-width: 1280px;
  margin: 0 auto;
}
.card {
  margin-bottom: 16px;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.as-of {
  font-size: 12px;
  color: #909399;
}
.note {
  margin-top: 4px;
}
.tiles {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 12px;
}
.tile {
  border: 1px solid #e3e6eb;
  border-radius: 8px;
  padding: 12px 14px;
}
.tile-label {
  font-size: 13px;
  color: #606266;
}
.tile-value {
  font-size: 24px;
  font-weight: 600;
  line-height: 1.35;
  color: #303133;
}
.tile-value.ok {
  color: #67c23a;
}
.tile-value.bad {
  color: #f56c6c;
}
.tile-value.warn {
  color: #e6a23c;
}
.tile-value.success {
  color: #67c23a;
}
.tile-value.warning {
  color: #e6a23c;
}
.tile-value.danger {
  color: #f56c6c;
}
.tile-hint {
  font-size: 12px;
  color: #a8abb2;
}
.chart {
  width: 100%;
  height: auto;
}
.legend {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  color: #909399;
}
.lg-bar,
.lg-line {
  display: inline-block;
  width: 14px;
  margin-left: 8px;
}
.lg-bar {
  height: 9px;
  background: #cfe2f5;
  border-radius: 2px;
}
.lg-line {
  height: 2px;
  background: #e6a23c;
}
.rank-row {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 16px;
}
.rank-card {
  margin-bottom: 16px;
}
.rank-name {
  font-size: 13px;
  line-height: 1.4;
}
.rank-code {
  font-size: 11px;
  color: #a8abb2;
}
.note-tight {
  margin-bottom: 10px;
}
.pareto-summary {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  font-size: 12px;
  color: #606266;
  margin: 6px 0 4px;
}
.pareto-legend {
  color: #a8abb2;
}
.cat-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 4px 2px;
}
.cat-row {
  display: grid;
  grid-template-columns: 84px 1fr 108px;
  align-items: center;
  gap: 10px;
}
.cat-name {
  font-size: 13px;
  color: #303133;
}
.cat-track {
  display: block;
  height: 12px;
  background: #f0f2f5;
  border-radius: 6px;
  overflow: hidden;
}
.cat-track i {
  display: block;
  height: 100%;
  background: #409eff;
  border-radius: 6px;
}
.cat-value {
  font-size: 12px;
  color: #909399;
  text-align: right;
}
.basis {
  font-size: 12px;
  color: #606266;
  display: inline-block;
  max-width: 100%;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
</style>
