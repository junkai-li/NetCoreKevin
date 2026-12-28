// Token 数量展示工具：后端 long 字段可能以字符串序列化，统一转数字后再格式化

export const toNumber = (value) => {
  const num = Number(value);
  return Number.isFinite(num) ? num : 0;
};

// 千分位完整数字：1,234,567
export const formatTokenFull = (value) => {
  return toNumber(value).toLocaleString('zh-CN');
};

// 紧凑展示：1.23万 / 1.23亿，用于卡片与图表坐标轴
export const formatTokenShort = (value) => {
  const num = toNumber(value);
  if (num >= 100000000) {
    return `${(num / 100000000).toFixed(2).replace(/\.?0+$/, '')}亿`;
  }
  if (num >= 10000) {
    return `${(num / 10000).toFixed(2).replace(/\.?0+$/, '')}万`;
  }
  return num.toLocaleString('zh-CN');
};

// 预估费用展示：≥1 元保留 2 位小数，小于 1 元保留 4 位小数
export const formatCost = (value) => {
  const num = toNumber(value);
  if (num <= 0) {
    return '¥0.00';
  }
  return num >= 1 ? `¥${num.toFixed(2)}` : `¥${num.toFixed(4)}`;
};

// 百分比展示（缓存命中率等，后端返回 0-100）
export const formatPercent = (value) => `${toNumber(value).toFixed(2)}%`;

// 图表统一配色（按智能体维度/系列循环取色）
export const TOKEN_CHART_COLORS = [
  '#1677ff',
  '#52c41a',
  '#faad14',
  '#722ed1',
  '#13c2c2',
  '#eb2f96',
  '#fa541c',
  '#2f54eb',
  '#a0d911',
  '#fa8c16',
];
