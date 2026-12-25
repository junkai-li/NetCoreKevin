<template>
  <div ref="chartRef" class="token-trend-chart" :style="{ height: height }"></div>
</template>

<script setup>
/* global defineProps */
import { ref, onMounted, onBeforeUnmount, watch, nextTick } from 'vue';
import * as echarts from 'echarts/core';
import { LineChart } from 'echarts/charts';
import { GridComponent, TooltipComponent, LegendComponent } from 'echarts/components';
import { CanvasRenderer } from 'echarts/renderers';
import { formatTokenFull, formatTokenShort, toNumber, TOKEN_CHART_COLORS } from '../utils/tokenFormat';

echarts.use([LineChart, GridComponent, TooltipComponent, LegendComponent, CanvasRenderer]);

const props = defineProps({
  // 趋势点：[{ date, tokens, inputTokens, outputTokens, count }]
  data: {
    type: Array,
    default: () => [],
  },
  // 统计范围：week / month / year（year 按月聚合，X 轴直接展示 yyyy-MM）
  range: {
    type: String,
    default: 'week',
  },
  height: {
    type: String,
    default: '300px',
  },
});

const chartRef = ref(null);
let chart = null;
let resizeObserver = null;

const handleWindowResize = () => {
  if (chart) chart.resize();
};

const buildOption = () => {
  const data = props.data || [];
  const xData = data.map((t) => t.date);
  const tokenData = data.map((t) => toNumber(t.tokens));
  const countData = data.map((t) => toNumber(t.count));
  const tokenColor = TOKEN_CHART_COLORS[0];
  const countColor = TOKEN_CHART_COLORS[1];
  const tooltipRow = (color, label, value) =>
    `<div style="display:flex;align-items:center;justify-content:space-between;gap:24px;line-height:22px">` +
    `<span style="display:inline-flex;align-items:center"><span style="display:inline-block;width:7px;height:7px;border-radius:50%;background:${color};margin-right:6px"></span>${label}</span>` +
    `<b style="font-variant-numeric:tabular-nums">${value}</b></div>`;

  return {
    color: [tokenColor, countColor],
    tooltip: {
      trigger: 'axis',
      backgroundColor: '#fff',
      borderColor: '#e9eef5',
      borderWidth: 1,
      padding: [10, 14],
      textStyle: { color: '#374151', fontSize: 12 },
      extraCssText: 'border-radius:10px;box-shadow:0 12px 28px -12px rgba(15, 35, 95, 0.28);',
      axisPointer: { type: 'line', lineStyle: { color: '#d6e4ff', width: 1, type: 'dashed' } },
      formatter: (params) => {
        if (!params || params.length === 0) return '';
        const point = data[params[0].dataIndex] || {};
        return [
          `<div style="font-weight:600;color:#1f2937;margin-bottom:4px">${point.date || ''}</div>`,
          tooltipRow(tokenColor, 'Token 合计', formatTokenFull(point.tokens)),
          tooltipRow('#9aa4b2', '输入 Token', formatTokenFull(point.inputTokens)),
          tooltipRow('#9aa4b2', '输出 Token', formatTokenFull(point.outputTokens)),
          tooltipRow(countColor, '调用次数', `${formatTokenFull(point.count)} 次`),
        ].join('');
      },
    },
    legend: {
      data: ['Token消耗', '调用次数'],
      top: 0,
      right: 0,
      icon: 'circle',
      itemWidth: 8,
      itemHeight: 8,
      itemGap: 18,
      textStyle: { color: '#596273', fontSize: 12 },
    },
    grid: { left: 8, right: 12, top: 38, bottom: 4, containLabel: true },
    xAxis: {
      type: 'category',
      boundaryGap: false,
      data: xData,
      axisTick: { show: false },
      axisLine: { lineStyle: { color: '#eef2f7' } },
      axisLabel: {
        color: '#8c9aae',
        fontSize: 11,
        margin: 12,
        formatter: (value) => (props.range === 'year' ? value : String(value).slice(5)),
      },
    },
    yAxis: [
      {
        type: 'value',
        axisLabel: { color: '#8c9aae', fontSize: 11, formatter: (value) => formatTokenShort(value) },
        splitLine: { lineStyle: { type: 'dashed', color: '#eef2f7' } },
      },
      {
        type: 'value',
        minInterval: 1,
        axisLabel: { color: '#8c9aae', fontSize: 11 },
        splitLine: { show: false },
      },
    ],
    series: [
      {
        name: 'Token消耗',
        type: 'line',
        smooth: true,
        symbol: 'circle',
        symbolSize: 7,
        showSymbol: xData.length <= 12,
        itemStyle: { color: tokenColor, borderColor: '#fff', borderWidth: 2 },
        lineStyle: {
          width: 3,
          color: tokenColor,
          shadowColor: 'rgba(22, 119, 255, 0.3)',
          shadowBlur: 12,
          shadowOffsetY: 4,
        },
        areaStyle: {
          color: {
            type: 'linear',
            x: 0,
            y: 0,
            x2: 0,
            y2: 1,
            colorStops: [
              { offset: 0, color: 'rgba(22, 119, 255, 0.26)' },
              { offset: 1, color: 'rgba(22, 119, 255, 0.02)' },
            ],
          },
        },
        emphasis: { focus: 'series' },
        data: tokenData,
      },
      {
        name: '调用次数',
        type: 'line',
        smooth: true,
        yAxisIndex: 1,
        symbol: 'none',
        lineStyle: { width: 1.8, type: 'dashed', color: countColor },
        itemStyle: { color: countColor },
        emphasis: { focus: 'series' },
        data: countData,
      },
    ],
  };
};

const render = () => {
  if (!chart) return;
  chart.setOption(buildOption(), true);
};

onMounted(() => {
  if (!chartRef.value) return;
  chart = echarts.init(chartRef.value);
  render();
  if (window.ResizeObserver) {
    resizeObserver = new ResizeObserver(() => {
      if (chart) chart.resize();
    });
    resizeObserver.observe(chartRef.value);
  } else {
    window.addEventListener('resize', handleWindowResize);
  }
});

onBeforeUnmount(() => {
  if (resizeObserver) {
    resizeObserver.disconnect();
    resizeObserver = null;
  }
  window.removeEventListener('resize', handleWindowResize);
  if (chart) {
    chart.dispose();
    chart = null;
  }
});

watch(
  () => [props.data, props.range],
  async () => {
    await nextTick();
    render();
  },
  { deep: true }
);
</script>

<style scoped>
.token-trend-chart {
  width: 100%;
}
</style>
