import http from '../../utils/http';

// 技能调用统计汇总（总览 + 按技能聚合：调用次数 / 累计耗时 / 平均响应耗时）
// 后端 dtoPagePar<string> 的 Parameter 为非可空字符串，必须显式传空串，否则模型绑定校验报 Parameter required
export const getSkillCallLogSummary = (params) => {
  return http.post('/api/AISkillCallLog/GetSummary', { ...params, parameter: '' });
};

// 技能调用日志明细（分页）
export const getSkillCallLogPage = (params) => {
  return http.post('/api/AISkillCallLog/GetPage', { ...params, parameter: '' });
};

// 技能调用日志详情（含调用参数与结果摘要）
export const getSkillCallLogDetail = (id) => {
  return http.get('/api/AISkillCallLog/GetDetail', { params: { Id: id } });
};
