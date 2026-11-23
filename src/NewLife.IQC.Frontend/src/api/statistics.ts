import http from './http';
import type { StatsOverviewDto, StatsQueryDto } from '../types/api';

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
