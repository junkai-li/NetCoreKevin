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

  return {
    color: [TOKEN_CHART_COLORS[0], TOKEN_CHART_COLORS[1]],
    tooltip: {
      trigger: 'axis',
      axisPointer: { type: 'line' },
      formatter: (params) => {
        if (!params || params.length === 0) return '';
        const point = data[params[0].dataIndex] || {};
        const lines = [
          `<div style="font-weight:600;margin-bottom:4px">${point.date || ''}</div>`,
          `<div>Token 合计：<b>${formatTokenFull(point.tokens)}</b></div>`,
          `<div>输入 Token：${formatTokenFull(point.inputTokens)}</div>`,
          `<div>输出 Token：${formatTokenFull(point.outputTokens)}</div>`,
          `<div>调用次数：${formatTokenFull(point.count)} 次</div>`,
        ];
        return lines.join('');
      },
    },
    legend: {
      data: ['Token消耗', '调用次数'],
      top: 0,
      textStyle: { color: '#595959' },
    },
    grid: { left: 12, right: 16, top: 40, bottom: 8, containLabel: true },
    xAxis: {
      type: 'category',
      boundaryGap: false,
      data: xData,
      axisLabel: {
        color: '#8c8c8c',
        formatter: (value) => (props.range === 'year' ? value : String(value).slice(5)),
      },
      axisLine: { lineStyle: { color: '#e8e8e8' } },
    },
    yAxis: [
      {
        type: 'value',
        name: 'Token',
        nameTextStyle: { color: '#8c8c8c' },
        axisLabel: { color: '#8c8c8c', formatter: (value) => formatTokenShort(value) },
        splitLine: { lineStyle: { type: 'dashed', color: '#eef0f3' } },
      },
      {
        type: 'value',
        name: '调用次数',
        nameTextStyle: { color: '#8c8c8c' },
        minInterval: 1,
        axisLabel: { color: '#8c8c8c' },
        splitLine: { show: false },
      },
    ],
    series: [
      {
        name: 'Token消耗',
        type: 'line',
        smooth: true,
        symbol: 'circle',
        symbolSize: 6,
        lineStyle: { width: 2.5 },
        areaStyle: { color: 'rgba(22, 119, 255, 0.12)' },
        data: tokenData,
      },
      {
        name: '调用次数',
        type: 'line',
        smooth: true,
        yAxisIndex: 1,
        symbol: 'none',
        lineStyle: { width: 1.5, type: 'dashed' },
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
