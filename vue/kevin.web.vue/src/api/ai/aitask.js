import http from '../../utils/http';
//查询我的任务（旧接口，字符串拼接格式，保留兼容）
export const getTaskList = () => {
  return http.post('/api/AITasks/GetTaskList');
};
//分页查询我的任务（结构化：任务类型/暂停状态/下次与上次执行时间）
export const getMyTaskPage = (params) => {
  return http.post('/api/AITasks/GetMyTaskPage', params);
};
//删除任务 返回 true or false
export const removeCronTask = (name) => {
  return http.delete('/api/AITasks/RemoveCronTask?name='+name);
};
//执行任务 返回 true or false
export const triggerCronTask = (name) => {
  return http.get('/api/AITasks/TriggerCronTask?name='+name);
};
//暂停任务（暂停后不再执行，可恢复） 返回 true or false
export const pauseTask = (name) => {
  return http.post('/api/AITasks/PauseTask?name='+name);
};
//恢复任务（按落库配置重新注册调度） 返回 true or false
export const resumeTask = (name) => {
  return http.post('/api/AITasks/ResumeTask?name='+name);
};
//新增自动任务（选择执行时间/智能体/任务描述，智能体以 AI 上下文快照 AIShareInfoDto JSON 传入） 返回 true or false
export const addTask = (params) => {
  return http.post('/api/AITasks/AddTask', params);
};
//编辑自动任务（原地更新配置与调度，不删除重建） 返回 true or false
export const updateTask = (params) => {
  return http.post('/api/AITasks/UpdateTask', params);
};
//分页查询任务执行记录（含执行结果与本次执行的隐藏对话ID）
export const getTaskRunLogPage = (params) => {
  return http.post('/api/AITasks/GetTaskRunLogPage', params);
};
