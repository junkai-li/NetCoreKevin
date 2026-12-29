<template>
  <div v-if="hasData" ref="chartRef" class="token-app-pie-chart" :style="{ height: height }"></div>
  <a-empty v-else description="暂无消耗数据" class="token-app-pie-empty" />
</template>

<script setup>
/* global defineProps */
import { ref, computed, onMounted, onBeforeUnmount, watch, nextTick } from 'vue';
import * as echarts from 'echarts/core';
import { PieChart } from 'echarts/charts';
import { TooltipComponent, LegendComponent, TitleComponent } from 'echarts/components';
import { CanvasRenderer } from 'echarts/renderers';
import { formatTokenFull, formatTokenShort, toNumber, TOKEN_CHART_COLORS } from '../utils/tokenFormat';

echarts.use([PieChart, TooltipComponent, LegendComponent, TitleComponent, CanvasRenderer]);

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
  const total = raw.reduce((sum, t) => sum + toNumber(t.totalTokens), 0);
  const seriesData = raw.map((t) => {
    const value = toNumber(t.totalTokens);
    const isTiny = total > 0 && value / total < 0.03;
    return {
      name: t.appName || '未知智能体',
      value,
      callCount: toNumber(t.callCount),
      percent: toNumber(t.percent),
      // 占比过小的扇区去掉白色描边与圆角，避免颜色被描边遮住
      itemStyle: isTiny ? { borderWidth: 0, borderRadius: 0 } : undefined,
    };
  });
  const tooltipRow = (label, value) =>
    `<div style="display:flex;align-items:center;justify-content:space-between;gap:24px;line-height:22px">` +
    `<span style="color:#6b7280">${label}</span>` +
    `<b style="font-variant-numeric:tabular-nums">${value}</b></div>`;

  return {
    color: TOKEN_CHART_COLORS,
    title: [
      {
        text: formatTokenShort(total),
        left: 'center',
        top: '42%',
        textStyle: { color: '#1f2937', fontSize: 20, fontWeight: 700 },
      },
      {
        text: '总消耗 Token',
        left: 'center',
        top: '53%',
        textStyle: { color: '#9aa4b2', fontSize: 12, fontWeight: 400 },
      },
    ],
    tooltip: {
      trigger: 'item',
      confine: true,
      backgroundColor: '#fff',
      borderColor: '#e9eef5',
      borderWidth: 1,
      padding: [10, 14],
      textStyle: { color: '#374151', fontSize: 12 },
      extraCssText: 'border-radius:10px;box-shadow:0 12px 28px -12px rgba(15, 35, 95, 0.28);',
      formatter: (param) => {
        const item = param.data || {};
        return [
          `<div style="font-weight:600;color:#1f2937;margin-bottom:4px">${item.name || ''}</div>`,
          tooltipRow('消耗 Token', formatTokenFull(item.value)),
          tooltipRow('调用次数', `${formatTokenFull(item.callCount)} 次`),
          tooltipRow('占比', `${toNumber(param.percent).toFixed(1)}%`),
        ].join('');
      },
    },
    legend: {
      type: 'scroll',
      orient: 'horizontal',
      bottom: 0,
      left: 'center',
      icon: 'circle',
      itemWidth: 8,
      itemHeight: 8,
      itemGap: 14,
      textStyle: { color: '#596273', fontSize: 12 },
      pageIconSize: 10,
      pageTextStyle: { color: '#9aa4b2' },
      formatter: (name) => {
        const item = seriesData.find((t) => t.name === name);
        return item ? `${name}（${formatTokenShort(item.value)}）` : name;
      },
    },
    series: [
      {
        name: '智能体Token消耗',
        type: 'pie',
        radius: ['48%', '68%'],
        center: ['50%', '50%'],
        padAngle: 2,
        minAngle: 5,
        avoidLabelOverlap: true,
        itemStyle: { borderRadius: 8, borderColor: '#fff', borderWidth: 3 },
        label: { show: false },
        labelLine: { show: false },
        emphasis: {
          scale: true,
          scaleSize: 6,
          itemStyle: { shadowBlur: 14, shadowColor: 'rgba(15, 35, 95, 0.22)' },
        },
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
