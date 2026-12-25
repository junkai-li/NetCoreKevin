import http from '../../utils/http';

// 我的 Token 消耗统计汇总（range：week / month / year）
export const getMyTokenUsageSummary = (range = 'week') => {
  return http.get('/api/AITokenUsage/GetMySummary', { params: { range } });
};

// 我的 Token 消耗明细（分页）
// 后端 dtoPagePar<string> 的 Parameter 为非可空字符串，必须显式传空串，否则模型绑定校验报 Parameter required
export const getMyTokenUsagePage = (params) => {
  return http.post('/api/AITokenUsage/GetMyUsagePage', { ...params, parameter: '' });
};

// 我的消耗明细详情（查看对话内容）
export const getMyTokenUsageDetail = (id) => {
  return http.get('/api/AITokenUsage/GetMyUsageDetail', { params: { Id: id } });
};

// 全平台 Token 消耗统计汇总（range：week / month / year）
export const getPlatformTokenUsageSummary = (range = 'week') => {
  return http.get('/api/AITokenUsage/GetPlatformSummary', { params: { range } });
};

// 全平台 Token 消耗明细（分页）
export const getPlatformTokenUsagePage = (params) => {
  return http.post('/api/AITokenUsage/GetPlatformUsagePage', { ...params, parameter: '' });
};

// 全平台消耗明细详情（查看对话内容）
export const getPlatformTokenUsageDetail = (id) => {
  return http.get('/api/AITokenUsage/GetPlatformUsageDetail', { params: { Id: id } });
};
