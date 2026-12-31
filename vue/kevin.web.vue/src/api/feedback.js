import http from '../utils/http';

// 提交优化建议
export const addFeedback = (data) => {
  return http.post('/api/Feedback/Add', data);
};

// 删除优化建议
export const deleteFeedback = (id) => {
  return http.delete(`/api/Feedback/Delete?Id=${encodeURIComponent(id)}`);
};

// 优化建议分页列表
// 后端 FeedbackPagePar 继承 dtoPagePar<string>，Parameter 为非可空字符串，必须显式传空串
export const getMyFeedbackPage = (params) => {
  return http.post('/api/Feedback/GetMyPage', { ...params, parameter: '' });
};

// 全部用户优化建议分页列表（管理员）
export const getFeedbackPage = (params) => {
  return http.post('/api/Feedback/GetPage', { ...params, parameter: '' });
};

// 处理优化建议（管理员）
export const handleFeedback = (data) => {
  return http.post('/api/Feedback/Handle', data);
};
