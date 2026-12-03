import http from './http';
import type { GaugeOptionDto, GaugeStatsDto } from '../types/api';

/**
 * GET /api/gauge/options —— 量具下拉数据源（Doc/27，C-6）。
 *
 * 只含启用且在用的量具（带校准状态徽标口径）。台账为空返回空数组，检具下拉退化成手输（与改造前等价）。
 * 失败由调用方静默降级——检具输入是辅助能力，拉不到不该挡住检验录入。
 */
export async function getGaugeOptions(): Promise<GaugeOptionDto[]> {
  const resp = await http.get<GaugeOptionDto[]>('/gauge/options');
  return resp.data;
}

/**
 * GET /api/gauge/stats —— 量具台账统计条：在用 / 30 天内到期 / 已过期。
 *
 * 权限 ConfigurePlan（后台基础数据域），落在规格导入自建页顶部统计区。
 */
export async function getGaugeStats(): Promise<GaugeStatsDto> {
  const resp = await http.get<GaugeStatsDto>('/gauge/stats');
  return resp.data;
}
