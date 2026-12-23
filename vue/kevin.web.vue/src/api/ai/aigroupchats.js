import http from '../../utils/http';
export const getAIGroupChatsPageData = (params) => {
  return http.post('/api/AIGroupChats/GetPageData', params);
};

export const getMyGroupChats = () => {
  return http.get('/api/AIGroupChats/GetMyGroupChats');
};

export const getAIGroupChatsDetails = (id) => {
  return http.get('/api/AIGroupChats/GetDetails?Id=' + id);
};

export const addEditAIGroupChat = (data) => {
  return http.post('/api/AIGroupChats/AddEdit', data);
};

export const deleteAIGroupChat = (id) => {
  return http.delete('/api/AIGroupChats/Delete?Id=' + id);
};

// 创建群聊会话（聊天页发起群聊用）
export const addAIGroupChatChat = (groupChatId) => {
  return http.post('/api/AIGroupChats/AddChat?GroupChatId=' + groupChatId);
};

// 群聊协调流转轨迹（主持人规划/门控/交接/@点名）：历史回看插入提示条用
export const getGroupChatGateLogs = (aiChatsId) => {
  return http.get('/api/AIGroupChats/GetGateLogs?AIChatsId=' + aiChatsId);
};
