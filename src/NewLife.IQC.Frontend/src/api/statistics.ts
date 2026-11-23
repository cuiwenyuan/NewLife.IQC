import http from './http';
import type { DefectAnalysisDto, StatsOverviewDto, StatsQueryDto } from '../types/api';

/**
 * GET /api/stats/overview —— 统计概览（总体指标 + 时间趋势 + 供应商 / 物料排行）。
 * 口径由后端 StatisticsService 统一：只统计已出结论批次，让步计入不合格，按创建时间归期。
 *
 * 注：前端模块与路由统一用全拼 statistics；请求路径仍为后端既有的 `/api/stats/overview`，
 * 该端点属服务端契约，改名会影响外部调用方，故不动。
 */
export async function getStatisticsOverview(query: StatsQueryDto = {}): Promise<StatsOverviewDto> {
  const resp = await http.get<StatsOverviewDto>('/stats/overview', { params: query });
  return resp.data;
}

/**
 * GET /api/stats/defect-pareto —— 缺陷类型 Pareto + 关键项不合格 Top N（C-11）。
 * 与概览共用日期区间与区间上限（后端 ResolveRange），dimension 无意义故不传。
 *
 * 静默统一错误提示：本接口与概览同参同校验，一起失败会弹两条一模一样的红条，
 * 由 StatisticsView 在缺陷卡片里显示行内错误更清楚。
 */
export async function getDefectAnalysis(query: StatsQueryDto = {}): Promise<DefectAnalysisDto> {
  const resp = await http.get<DefectAnalysisDto>('/stats/defect-pareto', {
    params: { dateFrom: query.dateFrom, dateTo: query.dateTo, top: query.top },
    suppressErrorMessage: true
  });
  return resp.data;
}
