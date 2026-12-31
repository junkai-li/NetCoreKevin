// 优化建议反馈类别/状态常量与附件展示辅助

export const FEEDBACK_CATEGORY_OPTIONS = [
  { value: 1, label: '功能建议' },
  { value: 2, label: '优化建议' },
  { value: 3, label: '问题反馈' },
  { value: 4, label: '投诉' },
  { value: 5, label: '其他' },
];

export const FEEDBACK_STATUS_OPTIONS = [
  { value: 1, label: '提交成功' },
  { value: 2, label: '处理中' },
  { value: 3, label: '已处理' },
];

const CATEGORY_COLOR_MAP = { 1: 'blue', 2: 'cyan', 3: 'orange', 4: 'red', 5: 'default' };
const STATUS_COLOR_MAP = { 1: 'gold', 2: 'processing', 3: 'success' };

const API_BASE_URL = process.env.VUE_APP_API_BASE_URL || '';

export const getFeedbackCategoryLabel = (value) => {
  const found = FEEDBACK_CATEGORY_OPTIONS.find((t) => t.value === Number(value));
  return found ? found.label : '-';
};

export const getFeedbackCategoryColor = (value) => CATEGORY_COLOR_MAP[Number(value)] || 'default';

export const getFeedbackStatusLabel = (value) => {
  const found = FEEDBACK_STATUS_OPTIONS.find((t) => t.value === Number(value));
  return found ? found.label : '-';
};

export const getFeedbackStatusColor = (value) => STATUS_COLOR_MAP[Number(value)] || 'default';

// 附件访问地址：文件表 url 为空时走后端文件流接口
export const getFeedbackFileUrl = (file) => {
  if (!file) return '';
  if (file.url && /^https?:\/\//i.test(file.url)) return file.url;
  return `${API_BASE_URL}/api/File/GetFile?fileid=${file.id}`;
};

export const isImageFile = (name) => /\.(jpe?g|png|gif|bmp|webp|svg)$/i.test(name || '');

export const isVideoFile = (name) => /\.(mp4|webm|ogg|mov|m4v)$/i.test(name || '');

// 下载附件：同源走 blob 下载，失败回退新窗口打开
export const downloadFeedbackFile = async (file) => {
  if (!file) return;
  const url = getFeedbackFileUrl(file);
  const fileName = file.name || 'attachment';
  try {
    const res = await fetch(url);
    if (!res.ok) throw new Error('download failed');
    const blob = await res.blob();
    const objectUrl = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = objectUrl;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
  } catch (error) {
    window.open(url, '_blank');
  }
};

export const formatFeedbackTime = (time) => (time ? String(time).replace('T', ' ').slice(0, 19) : '');
