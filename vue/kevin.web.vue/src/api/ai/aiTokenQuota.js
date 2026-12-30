import http from '../../utils/http';

// 获取当前登录用户当月 Token 额度
export const getMyTokenQuota = () => {
  return http.get('/api/AIUserTokenQuota/GetMyQuota');
};

// 当月用户 Token 额度分页列表（管理页）
// 后端 AIUserTokenQuotaPagePar 继承 dtoPagePar<string>，Parameter 为非可空字符串，必须显式传空串
export const getCurrentMonthTokenQuotaPage = (params) => {
  return http.post('/api/AIUserTokenQuota/GetCurrentMonthPage', { ...params, parameter: '' });
};

// 调整指定用户当月 Token 总额度（管理页）
export const adjustUserMonthlyTokenQuota = (data) => {
  return http.post('/api/AIUserTokenQuota/AdjustQuota', data);
};
