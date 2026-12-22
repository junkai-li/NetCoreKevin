import http from '../../utils/http';
export const getAIChatsMyPageData = (params) => {
  return http.post('/api/AIChats/GetMyPageData', params);
};

// 获取我的单个对话详情（含 AI 任务隐藏对话，供"查看对话"只读展示）
export const getAIChatsDetail = (id) => {
  return http.get('/api/AIChats/GetDetail', { params: { Id: id } });
};

export const addAIChats = (data) => {
  return http.post('/api/AIChats/Add', data);
};
export const deleteAIChats = (id) => {
  return http.delete('/api/AIChats/Delete?Id='+id);
};