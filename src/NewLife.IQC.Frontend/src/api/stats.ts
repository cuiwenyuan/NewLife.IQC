import http from './http';
import type { StatsOverviewDto, StatsQueryDto } from '../types/api';

/**
 * GET /api/stats/overview —— 统计概览（总体指标 + 时间趋势 + 供应商 / 物料排行）。
 * 口径由后端 StatisticsService 统一：只统计已出结论批次，让步计入不合格，按创建时间归期。
 */
export async function getStatsOverview(query: StatsQueryDto = {}): Promise<StatsOverviewDto> {
  const resp = await http.get<StatsOverviewDto>('/stats/overview', { params: query });
  return resp.data;
}
