<template>
  <div class="token-usage-page">
    <!-- 全平台概览 -->
    <a-card class="overview-card" :bordered="false">
      <div class="overview-header">
        <div class="overview-title">
          <BarChartOutlined class="title-icon" />
          <span>全平台 Token 消耗统计</span>
        </div>
        <a-radio-group v-model:value="range" button-style="solid" @change="loadSummary">
          <a-radio-button value="week">最近一周</a-radio-button>
          <a-radio-button value="month">最近一个月</a-radio-button>
          <a-radio-button value="year">最近一年</a-radio-button>
        </a-radio-group>
      </div>
      <a-row :gutter="[16, 16]" class="overview-stats">
        <a-col :xs="12" :sm="8" :lg="4">
          <div class="stat-tile">
            <div class="stat-label">今日消耗</div>
            <a-tooltip :title="formatTokenFull(overview.todayTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.todayTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub">{{ overview.todayCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="8" :lg="4">
          <div class="stat-tile">
            <div class="stat-label">近一周消耗</div>
            <a-tooltip :title="formatTokenFull(overview.weekTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.weekTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub">{{ overview.weekCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="8" :lg="4">
          <div class="stat-tile">
            <div class="stat-label">近一个月消耗</div>
            <a-tooltip :title="formatTokenFull(overview.monthTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.monthTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub">{{ overview.monthCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="8" :lg="4">
          <div class="stat-tile">
            <div class="stat-label">近一年消耗</div>
            <a-tooltip :title="formatTokenFull(overview.yearTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.yearTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub">{{ overview.yearCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="8" :lg="4">
          <div class="stat-tile">
            <div class="stat-label">累计消耗</div>
            <a-tooltip :title="formatTokenFull(overview.totalTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.totalTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub">{{ overview.totalCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="8" :lg="4">
          <div class="stat-tile stat-tile-user">
            <div class="stat-label">近 30 天活跃用户</div>
            <div class="stat-value">{{ overview.monthActiveUsers || 0 }}</div>
            <div class="stat-sub">有消耗记录的用户数</div>
          </div>
        </a-col>
      </a-row>
    </a-card>

    <!-- 趋势 + 饼图 -->
    <a-row :gutter="[16, 16]" class="chart-row">
      <a-col :xs="24" :lg="15">
        <a-card class="chart-card" :bordered="false">
          <template #title>
            <span class="card-title">Token 消耗趋势</span>
            <span class="card-tip">{{ trendTip }}</span>
          </template>
          <a-spin :spinning="summaryLoading">
            <TokenTrendChart :data="summary.trend" :range="range" height="320px" />
          </a-spin>
        </a-card>
      </a-col>
      <a-col :xs="24" :lg="9">
        <a-card class="chart-card" :bordered="false">
          <template #title>
            <span class="card-title">智能体消耗占比</span>
            <span class="card-tip">{{ rangeLabel }}</span>
          </template>
          <a-spin :spinning="summaryLoading">
            <TokenAppPieChart :appStats="summary.appStats" height="320px" />
          </a-spin>
        </a-card>
      </a-col>
    </a-row>

    <!-- 智能体排行 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">智能体消耗排行</span>
        <span class="card-tip">{{ rangeLabel }}各智能体消耗量排序</span>
      </template>
      <a-table
        :columns="appColumns"
        :data-source="summary.appStats"
        :loading="summaryLoading"
        :pagination="false"
        row-key="rowKey"
        size="middle"
        :scroll="{ x: 800 }"
      >
        <template #bodyCell="{ column, record, index }">
          <template v-if="column.key === 'rank'">
            <span class="rank-badge" :class="{ top: index < 3 }">{{ index + 1 }}</span>
          </template>
          <template v-else-if="column.key === 'appName'">
            <span class="app-name">{{ record.appName }}</span>
          </template>
          <template v-else-if="column.key === 'totalTokens'">
            <span class="num-strong">{{ formatTokenFull(record.totalTokens) }}</span>
          </template>
          <template v-else-if="column.key === 'inputTokens'">
            {{ formatTokenFull(record.inputTokens) }}
          </template>
          <template v-else-if="column.key === 'outputTokens'">
            {{ formatTokenFull(record.outputTokens) }}
          </template>
          <template v-else-if="column.key === 'percent'">
            <div class="percent-cell">
              <a-progress
                :percent="Math.min(100, Number(record.percent) || 0)"
                size="small"
                :show-info="false"
                :stroke-color="'#1677ff'"
              />
              <span class="percent-text">{{ record.percent }}%</span>
            </div>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 每日消耗统计 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">{{ range === 'year' ? '每月消耗统计' : '每日消耗统计' }}</span>
        <span class="card-tip">{{ rangeLabel }}</span>
      </template>
      <a-table
        :columns="trendColumns"
        :data-source="trendRows"
        :loading="summaryLoading"
        :pagination="{ pageSize: 10, showSizeChanger: false, size: 'small' }"
        row-key="date"
        size="small"
        :scroll="{ x: 640 }"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'tokens'">
            <span class="num-strong">{{ formatTokenFull(record.tokens) }}</span>
          </template>
          <template v-else-if="column.key === 'inputTokens'">
            {{ formatTokenFull(record.inputTokens) }}
          </template>
          <template v-else-if="column.key === 'outputTokens'">
            {{ formatTokenFull(record.outputTokens) }}
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 全平台消耗明细 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">全平台 Token 消耗明细</span>
        <span class="card-tip">点击「查看对话」可查看完整提问与回复内容</span>
      </template>
      <div class="filter-bar">
        <a-range-picker
          v-model:value="dateRange"
          value-format="YYYY-MM-DD"
          :placeholder="['开始日期', '结束日期']"
          style="width: 240px"
          @change="onFilterChange"
        />
        <a-select
          v-model:value="filterAppId"
          :options="appOptions"
          style="width: 180px"
          @change="onFilterChange"
        />
        <a-input-search
          v-model:value="searchKey"
          placeholder="搜索会话名称或回复内容"
          allow-clear
          style="width: 240px"
          @search="onFilterChange"
        />
        <a-button @click="resetFilter">
          <template #icon><ReloadOutlined /></template>
          重置
        </a-button>
      </div>
      <a-table
        :columns="usageColumns"
        :data-source="usageList"
        :loading="usageLoading"
        :pagination="pagination"
        row-key="id"
        size="middle"
        :scroll="{ x: 1200 }"
        @change="handleTableChange"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'userName'">
            {{ record.userName || '-' }}
          </template>
          <template v-else-if="column.key === 'appName'">
            <a-tag color="blue">{{ record.appName }}</a-tag>
          </template>
          <template v-else-if="column.key === 'askContent'">
            <a-tooltip :title="record.askContent">
              <span class="ellipsis-text">{{ record.askContent || '-' }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'inputTokenCount'">
            {{ formatTokenFull(record.inputTokenCount) }}
          </template>
          <template v-else-if="column.key === 'outputTokenCount'">
            {{ formatTokenFull(record.outputTokenCount) }}
          </template>
          <template v-else-if="column.key === 'totalTokenCount'">
            <span class="num-strong">{{ formatTokenFull(record.totalTokenCount) }}</span>
          </template>
          <template v-else-if="column.key === 'action'">
            <a-button type="link" size="small" @click="openDetail(record)">
              <template #icon><EyeOutlined /></template>
              查看对话
            </a-button>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 对话详情弹窗 -->
    <a-modal v-model:open="detailVisible" title="对话内容" :footer="null" width="860px" destroy-on-close>
      <a-spin :spinning="detailLoading">
        <div v-if="detailData" class="detail-body">
          <a-descriptions :column="2" bordered size="small">
            <a-descriptions-item label="智能体">
              <a-tag color="blue">{{ detailData.appName }}</a-tag>
              <span v-if="detailData.authorName" class="detail-extra">发言人：{{ detailData.authorName }}</span>
            </a-descriptions-item>
            <a-descriptions-item label="使用人">{{ detailData.userName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="会话名称">{{ detailData.chatName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="消耗时间">{{ detailData.createTime || '-' }}</a-descriptions-item>
            <a-descriptions-item label="提问时间">{{ detailData.askTime || '-' }}</a-descriptions-item>
            <a-descriptions-item label="回复耗时">
              {{ detailData.durationSeconds !== null && detailData.durationSeconds !== undefined ? detailData.durationSeconds + ' 秒' : '-' }}
            </a-descriptions-item>
            <a-descriptions-item label="输入 Token">{{ formatTokenFull(detailData.inputTokenCount) }}</a-descriptions-item>
            <a-descriptions-item label="输出 Token">{{ formatTokenFull(detailData.outputTokenCount) }}</a-descriptions-item>
            <a-descriptions-item label="合计 Token">
              <span class="num-strong">{{ formatTokenFull(detailData.totalTokenCount) }}</span>
            </a-descriptions-item>
            <a-descriptions-item label="缓存命中(输入)">{{ formatTokenFull(detailData.cachedInputTokenCount) }}</a-descriptions-item>
            <a-descriptions-item label="推理 Token">{{ formatTokenFull(detailData.reasoningTokenCount) }}</a-descriptions-item>
          </a-descriptions>

          <div class="dialog-block">
            <div class="dialog-label ask-label">用户提问</div>
            <div class="dialog-content">{{ detailData.askContent || '（未找到对应提问记录）' }}</div>
          </div>
          <div class="dialog-block">
            <div class="dialog-label answer-label">AI 回复</div>
            <div class="dialog-content">{{ detailData.answerContent || '（无回复内容）' }}</div>
          </div>
        </div>
        <a-empty v-else-if="!detailLoading" description="暂无详情数据" />
      </a-spin>
    </a-modal>
  </div>
</template>

<script setup>
import { ref, reactive, computed, onMounted } from 'vue';
import { BarChartOutlined, EyeOutlined, ReloadOutlined } from '@ant-design/icons-vue';
import TokenTrendChart from '../../components/TokenTrendChart.vue';
import TokenAppPieChart from '../../components/TokenAppPieChart.vue';
import { getPlatformTokenUsageSummary, getPlatformTokenUsagePage, getPlatformTokenUsageDetail } from '../../api/ai/aitokenusage';
import { formatTokenFull, formatTokenShort, toNumber } from '../../utils/tokenFormat';

// 统计范围：week / month / year
const range = ref('week');
const summaryLoading = ref(false);
const summary = ref({ overview: {}, trend: [], appStats: [] });

const rangeLabel = computed(() => {
  if (range.value === 'month') return '最近一个月';
  if (range.value === 'year') return '最近一年';
  return '最近一周';
});
const trendTip = computed(() => (range.value === 'year' ? '按月统计最近 12 个月' : '按天统计'));

const overview = computed(() => summary.value.overview || {});

const normalizeAppStats = (list) => {
  return (list || [])
    .map((t) => ({
      ...t,
      rowKey: t.appId != null ? String(t.appId) : 'unknown',
      appName: t.appName || '未知智能体',
      callCount: toNumber(t.callCount),
      inputTokens: toNumber(t.inputTokens),
      outputTokens: toNumber(t.outputTokens),
      totalTokens: toNumber(t.totalTokens),
      percent: toNumber(t.percent),
    }))
    .sort((a, b) => b.totalTokens - a.totalTokens);
};

const loadSummary = async () => {
  summaryLoading.value = true;
  try {
    const res = await getPlatformTokenUsageSummary(range.value);
    const data = res?.data || {};
    summary.value = {
      overview: {
        todayTokens: toNumber(data.overview?.todayTokens),
        weekTokens: toNumber(data.overview?.weekTokens),
        monthTokens: toNumber(data.overview?.monthTokens),
        yearTokens: toNumber(data.overview?.yearTokens),
        totalTokens: toNumber(data.overview?.totalTokens),
        todayCount: toNumber(data.overview?.todayCount),
        weekCount: toNumber(data.overview?.weekCount),
        monthCount: toNumber(data.overview?.monthCount),
        yearCount: toNumber(data.overview?.yearCount),
        totalCount: toNumber(data.overview?.totalCount),
        monthActiveUsers: toNumber(data.overview?.monthActiveUsers),
      },
      trend: (data.trend || []).map((t) => ({
        date: t.date,
        tokens: toNumber(t.tokens),
        inputTokens: toNumber(t.inputTokens),
        outputTokens: toNumber(t.outputTokens),
        count: toNumber(t.count),
      })),
      appStats: normalizeAppStats(data.appStats),
    };
  } catch (error) {
    console.error('获取全平台Token消耗统计失败:', error);
  } finally {
    summaryLoading.value = false;
  }
};

// ===== 智能体排行 =====
const appColumns = [
  { title: '排名', key: 'rank', width: 70, align: 'center' },
  { title: '智能体', dataIndex: 'appName', key: 'appName', width: 180, ellipsis: true },
  { title: '调用次数', dataIndex: 'callCount', key: 'callCount', width: 100, align: 'right' },
  { title: '输入 Token', dataIndex: 'inputTokens', key: 'inputTokens', width: 140, align: 'right' },
  { title: '输出 Token', dataIndex: 'outputTokens', key: 'outputTokens', width: 140, align: 'right' },
  { title: '合计 Token', dataIndex: 'totalTokens', key: 'totalTokens', width: 150, align: 'right' },
  { title: '消耗占比', dataIndex: 'percent', key: 'percent', width: 200 },
];

// ===== 每日/每月消耗统计（按时间倒序） =====
const trendColumns = computed(() => [
  { title: range.value === 'year' ? '月份' : '日期', dataIndex: 'date', key: 'date', width: 120 },
  { title: '消耗 Token', dataIndex: 'tokens', key: 'tokens', width: 160, align: 'right' },
  { title: '输入 Token', dataIndex: 'inputTokens', key: 'inputTokens', width: 150, align: 'right' },
  { title: '输出 Token', dataIndex: 'outputTokens', key: 'outputTokens', width: 150, align: 'right' },
  { title: '调用次数', dataIndex: 'count', key: 'count', width: 100, align: 'right' },
]);
const trendRows = computed(() => {
  return [...(summary.value.trend || [])].reverse();
});

// ===== 全平台消耗明细 =====
const usageList = ref([]);
const usageLoading = ref(false);
const dateRange = ref([]);
const filterAppId = ref(0);
const searchKey = ref('');
const pagination = reactive({
  current: 1,
  pageSize: 10,
  total: 0,
  showSizeChanger: true,
  showQuickJumper: true,
  showTotal: (total) => `共 ${total} 条记录`,
});

const appOptions = computed(() => {
  const options = [{ value: 0, label: '全部智能体' }];
  summary.value.appStats.forEach((t) => {
    const id = toNumber(t.appId);
    if (id > 0 && !options.some((o) => o.value === id)) {
      options.push({ value: id, label: t.appName });
    }
  });
  return options;
});

const usageColumns = [
  { title: '时间', dataIndex: 'createTime', key: 'createTime', width: 170 },
  { title: '使用人', dataIndex: 'userName', key: 'userName', width: 120, ellipsis: true },
  { title: '智能体', dataIndex: 'appName', key: 'appName', width: 140 },
  { title: '会话', dataIndex: 'chatName', key: 'chatName', width: 150, ellipsis: true },
  { title: '提问摘要', dataIndex: 'askContent', key: 'askContent', width: 240 },
  { title: '输入 Token', dataIndex: 'inputTokenCount', key: 'inputTokenCount', width: 120, align: 'right' },
  { title: '输出 Token', dataIndex: 'outputTokenCount', key: 'outputTokenCount', width: 120, align: 'right' },
  { title: '合计 Token', dataIndex: 'totalTokenCount', key: 'totalTokenCount', width: 130, align: 'right' },
  { title: '操作', key: 'action', width: 120, fixed: 'right' },
];

const loadUsageList = async () => {
  usageLoading.value = true;
  try {
    const params = {
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      searchKey: searchKey.value || '',
      AppId: filterAppId.value || 0,
      StartTime: dateRange.value && dateRange.value.length === 2 ? dateRange.value[0] : null,
      EndTime: dateRange.value && dateRange.value.length === 2 ? dateRange.value[1] : null,
    };
    const res = await getPlatformTokenUsagePage(params);
    const data = res?.data || {};
    usageList.value = (data.data || []).map((item) => ({
      ...item,
      inputTokenCount: toNumber(item.inputTokenCount),
      outputTokenCount: toNumber(item.outputTokenCount),
      totalTokenCount: toNumber(item.totalTokenCount),
    }));
    pagination.total = toNumber(data.total);
  } catch (error) {
    console.error('获取全平台Token消耗明细失败:', error);
  } finally {
    usageLoading.value = false;
  }
};

const onFilterChange = () => {
  pagination.current = 1;
  loadUsageList();
};

const resetFilter = () => {
  dateRange.value = [];
  filterAppId.value = 0;
  searchKey.value = '';
  pagination.current = 1;
  loadUsageList();
};

const handleTableChange = (pager) => {
  pagination.current = pager.current;
  pagination.pageSize = pager.pageSize;
  loadUsageList();
};

// ===== 对话详情 =====
const detailVisible = ref(false);
const detailLoading = ref(false);
const detailData = ref(null);

const openDetail = async (record) => {
  detailVisible.value = true;
  detailData.value = null;
  detailLoading.value = true;
  try {
    const res = await getPlatformTokenUsageDetail(record.id);
    detailData.value = res?.data || null;
  } catch (error) {
    console.error('获取消耗明细详情失败:', error);
    detailVisible.value = false;
  } finally {
    detailLoading.value = false;
  }
};

onMounted(() => {
  loadSummary();
  loadUsageList();
});
</script>

<style scoped>
.token-usage-page {
  padding: 4px;
}
.overview-card,
.chart-card,
.section-card {
  border-radius: 10px;
  margin-bottom: 16px;
}
.chart-card {
  margin-bottom: 0;
}
.chart-row {
  margin-bottom: 16px;
}
.overview-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 12px;
  margin-bottom: 16px;
}
.overview-title {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 16px;
  font-weight: 600;
  color: #262626;
}
.title-icon {
  color: #1677ff;
  font-size: 18px;
}
.stat-tile {
  padding: 16px;
  border-radius: 10px;
  background: linear-gradient(135deg, #f5f9ff 0%, #eef5ff 100%);
  border: 1px solid #e6f0ff;
  height: 100%;
}
.stat-tile-user {
  background: linear-gradient(135deg, #f6ffed 0%, #edfbdd 100%);
  border-color: #d9f7be;
}
.stat-tile-user .stat-value {
  color: #389e0d;
}
.stat-label {
  color: #8c8c8c;
  font-size: 13px;
  margin-bottom: 6px;
}
.stat-value {
  font-size: 22px;
  font-weight: 700;
  color: #1677ff;
  line-height: 1.2;
}
.stat-sub {
  margin-top: 6px;
  color: #8c8c8c;
  font-size: 12px;
}
.card-title {
  font-size: 15px;
  font-weight: 600;
  color: #262626;
}
.card-tip {
  margin-left: 10px;
  font-size: 12px;
  font-weight: 400;
  color: #8c8c8c;
}
.num-strong {
  font-weight: 600;
  color: #262626;
}
.app-name {
  font-weight: 500;
}
.rank-badge {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 22px;
  height: 22px;
  border-radius: 50%;
  background: #f0f0f0;
  color: #595959;
  font-size: 12px;
  font-weight: 600;
}
.rank-badge.top {
  background: #fff7e6;
  color: #d46b08;
}
.percent-cell {
  display: flex;
  align-items: center;
  gap: 8px;
}
.percent-cell :deep(.ant-progress) {
  flex: 1;
  margin: 0;
  min-width: 90px;
}
.percent-text {
  width: 56px;
  text-align: right;
  color: #595959;
  font-size: 12px;
}
.filter-bar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 10px;
  margin-bottom: 14px;
}
.ellipsis-text {
  display: inline-block;
  max-width: 220px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: #595959;
}
.detail-body {
  display: flex;
  flex-direction: column;
  gap: 14px;
}
.detail-extra {
  margin-left: 8px;
  color: #8c8c8c;
  font-size: 12px;
}
.dialog-block {
  border: 1px solid #f0f0f0;
  border-radius: 8px;
  overflow: hidden;
}
.dialog-label {
  padding: 8px 12px;
  font-size: 13px;
  font-weight: 600;
}
.ask-label {
  background: #f0f7ff;
  color: #1677ff;
}
.answer-label {
  background: #f6ffed;
  color: #389e0d;
}
.dialog-content {
  padding: 12px;
  max-height: 260px;
  overflow-y: auto;
  white-space: pre-wrap;
  word-break: break-word;
  color: #262626;
  line-height: 1.7;
  font-size: 13px;
  background: #fff;
}
</style>
