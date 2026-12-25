<template>
  <div v-if="hasData" ref="chartRef" class="token-app-pie-chart" :style="{ height: height }"></div>
  <a-empty v-else description="暂无消耗数据" class="token-app-pie-empty" />
</template>

<script setup>
/* global defineProps */
import { ref, computed, onMounted, onBeforeUnmount, watch, nextTick } from 'vue';
import * as echarts from 'echarts/core';
import { PieChart } from 'echarts/charts';
import { TooltipComponent, LegendComponent } from 'echarts/components';
import { CanvasRenderer } from 'echarts/renderers';
import { formatTokenFull, formatTokenShort, toNumber, TOKEN_CHART_COLORS } from '../utils/tokenFormat';

echarts.use([PieChart, TooltipComponent, LegendComponent, CanvasRenderer]);

const props = defineProps({
  // 智能体统计：[{ appId, appName, totalTokens, callCount, percent }]
  appStats: {
    type: Array,
    default: () => [],
  },
  height: {
    type: String,
    default: '320px',
  },
});

const chartRef = ref(null);
let chart = null;
let resizeObserver = null;
let windowResizeBound = false;

const hasData = computed(() => {
  return (props.appStats || []).some((t) => toNumber(t.totalTokens) > 0);
});

const handleWindowResize = () => {
  if (chart) chart.resize();
};

const disposeChart = () => {
  if (chart) {
    chart.dispose();
    chart = null;
  }
};

const ensureChart = () => {
  if (!hasData.value || !chartRef.value) return null;
  if (!chart) {
    chart = echarts.init(chartRef.value);
    if (window.ResizeObserver) {
      resizeObserver = new ResizeObserver(() => {
        if (chart) chart.resize();
      });
      resizeObserver.observe(chartRef.value);
    } else {
      window.addEventListener('resize', handleWindowResize);
      windowResizeBound = true;
    }
  }
  return chart;
};

const buildOption = () => {
  const raw = (props.appStats || []).filter((t) => toNumber(t.totalTokens) > 0);
  const seriesData = raw.map((t) => ({
    name: t.appName || '未知智能体',
    value: toNumber(t.totalTokens),
    callCount: toNumber(t.callCount),
    percent: toNumber(t.percent),
  }));
  return {
    color: TOKEN_CHART_COLORS,
    tooltip: {
      trigger: 'item',
      formatter: (param) => {
        const item = param.data || {};
        return [
          `<div style="font-weight:600;margin-bottom:4px">${item.name || ''}</div>`,
          `<div>消耗 Token：<b>${formatTokenFull(item.value)}</b></div>`,
          `<div>调用次数：${formatTokenFull(item.callCount)} 次</div>`,
          `<div>占比：${param.percent}%</div>`,
        ].join('');
      },
    },
    legend: {
      type: 'scroll',
      orient: 'vertical',
      right: 0,
      top: 'middle',
      textStyle: { color: '#595959' },
      formatter: (name) => {
        const item = seriesData.find((t) => t.name === name);
        return item ? `${name}（${formatTokenShort(item.value)}）` : name;
      },
    },
    series: [
      {
        name: '智能体Token消耗',
        type: 'pie',
        radius: ['45%', '70%'],
        center: ['38%', '50%'],
        avoidLabelOverlap: true,
        itemStyle: { borderRadius: 6, borderColor: '#fff', borderWidth: 2 },
        label: {
          show: true,
          formatter: '{b}\n{d}%',
          color: '#595959',
          fontSize: 12,
        },
        labelLine: { length: 10, length2: 8 },
        data: seriesData,
      },
    ],
  };
};

const render = async () => {
  await nextTick();
  if (!hasData.value) {
    disposeChart();
    return;
  }
  const instance = ensureChart();
  if (instance) {
    instance.setOption(buildOption(), true);
  }
};

onMounted(() => {
  render();
});

onBeforeUnmount(() => {
  if (resizeObserver) {
    resizeObserver.disconnect();
    resizeObserver = null;
  }
  if (windowResizeBound) {
    window.removeEventListener('resize', handleWindowResize);
    windowResizeBound = false;
  }
  disposeChart();
});

watch(
  () => props.appStats,
  () => {
    render();
  },
  { deep: true }
);
</script>

<style scoped>
.token-app-pie-chart {
  width: 100%;
}
.token-app-pie-empty {
  padding: 48px 0;
}
</style>
