<template>
  <div class="token-usage-page">
    <!-- 概览 -->
    <a-card class="overview-card" :bordered="false">
      <div class="overview-header">
        <div class="overview-title">
          <span class="title-badge"><BarChartOutlined /></span>
          <div class="title-text">
            <span class="title-main">我的 Token 消耗</span>
            <span class="title-desc">个人对话与自动任务的 Token 使用情况</span>
          </div>
        </div>
        <div class="overview-actions">
          <span class="update-tip"><ClockCircleOutlined /> 统计数据每小时更新一次</span>
          <a-radio-group v-model:value="range" class="range-switch" button-style="solid" @change="onRangeChange">
            <a-radio-button value="week">近一周</a-radio-button>
            <a-radio-button value="month">近一个月</a-radio-button>
            <a-radio-button value="year">近一年</a-radio-button>
          </a-radio-group>
        </div>
      </div>
      <a-row :gutter="[16, 16]" class="overview-stats">
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-blue">
            <div class="stat-top">
              <span class="stat-label">今日消耗</span>
              <span class="stat-icon"><ThunderboltOutlined /></span>
            </div>
            <a-tooltip :title="formatTokenFull(overview.todayTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.todayTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub"><span class="stat-dot"></span>{{ overview.todayCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-cyan">
            <div class="stat-top">
              <span class="stat-label">近 7 天消耗</span>
              <span class="stat-icon"><CalendarOutlined /></span>
            </div>
            <a-tooltip :title="formatTokenFull(overview.weekTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.weekTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub"><span class="stat-dot"></span>{{ overview.weekCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-violet">
            <div class="stat-top">
              <span class="stat-label">近 30 天消耗</span>
              <span class="stat-icon"><RiseOutlined /></span>
            </div>
            <a-tooltip :title="formatTokenFull(overview.monthTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.monthTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub"><span class="stat-dot"></span>{{ overview.monthCount || 0 }} 次调用</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-primary">
            <div class="stat-top">
              <span class="stat-label">累计消耗</span>
              <span class="stat-icon"><FundOutlined /></span>
            </div>
            <a-tooltip :title="formatTokenFull(overview.totalTokens)">
              <div class="stat-value">{{ formatTokenShort(overview.totalTokens) }}</div>
            </a-tooltip>
            <div class="stat-sub"><span class="stat-dot"></span>{{ overview.totalCount || 0 }} 次调用</div>
          </div>
        </a-col>
      </a-row>
    </a-card>

    <!-- 当月额度使用情况 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">当月额度使用情况</span>
        <span class="card-tip">{{ quotaMonthLabel }} · 每月 1 日自动颁发并重置</span>
      </template>
      <a-spin :spinning="quotaLoading">
        <a-row :gutter="[16, 16]" class="overview-stats">
          <a-col :xs="12" :sm="12" :md="6">
            <div class="stat-tile tone-primary">
              <div class="stat-top">
                <span class="stat-label">当月总额度</span>
                <span class="stat-icon"><WalletOutlined /></span>
              </div>
              <a-tooltip :title="formatTokenFull(quota.totalQuota)">
                <div class="stat-value">{{ formatTokenShort(quota.totalQuota) }}</div>
              </a-tooltip>
              <div class="stat-sub"><span class="stat-dot"></span>{{ quotaMonthLabel }} 额度</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="6">
            <div class="stat-tile tone-blue">
              <div class="stat-top">
                <span class="stat-label">当月已用额度</span>
                <span class="stat-icon"><ThunderboltOutlined /></span>
              </div>
              <a-tooltip :title="formatTokenFull(quota.usedQuota)">
                <div class="stat-value">{{ formatTokenShort(quota.usedQuota) }}</div>
              </a-tooltip>
              <div class="stat-sub"><span class="stat-dot"></span>按对话输入+输出 Token 累计</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="6">
            <div class="stat-tile tone-green">
              <div class="stat-top">
                <span class="stat-label">当月剩余额度</span>
                <span class="stat-icon"><FundOutlined /></span>
              </div>
              <a-tooltip :title="formatTokenFull(quota.remainingQuota)">
                <div class="stat-value">{{ formatTokenShort(quota.remainingQuota) }}</div>
              </a-tooltip>
              <div class="stat-sub"><span class="stat-dot"></span>{{ quotaUsagePercent >= 100 ? '额度已用完' : '额度内可继续对话' }}</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="6">
            <div class="stat-tile tone-amber">
              <div class="stat-top">
                <span class="stat-label">额度使用进度</span>
                <span class="stat-icon"><PercentageOutlined /></span>
              </div>
              <div class="stat-value">{{ quotaUsagePercent.toFixed(2) }}%</div>
              <a-progress
                :percent="quotaUsagePercent"
                :show-info="false"
                size="small"
                class="quota-progress"
                :stroke-color="quotaProgressStroke"
              />
            </div>
          </a-col>
        </a-row>
      </a-spin>
    </a-card>

    <!-- 所选范围：输入输出 / 缓存 / 预估费用 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">输入输出与费用统计</span>
        <span class="card-tip">{{ rangeLabel }}</span>
      </template>
      <a-spin :spinning="summaryLoading">
        <a-row :gutter="[16, 16]" class="overview-stats">
          <a-col :xs="12" :sm="12" :md="8" :lg="4">
            <div class="stat-tile tone-blue">
              <div class="stat-top">
                <span class="stat-label">输入 Token</span>
                <span class="stat-icon"><ArrowDownOutlined /></span>
              </div>
              <a-tooltip :title="formatTokenFull(rangeStats.inputTokens)">
                <div class="stat-value">{{ formatTokenShort(rangeStats.inputTokens) }}</div>
              </a-tooltip>
              <div class="stat-sub"><span class="stat-dot"></span>含缓存命中部分</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="8" :lg="4">
            <div class="stat-tile tone-violet">
              <div class="stat-top">
                <span class="stat-label">输出 Token</span>
                <span class="stat-icon"><ArrowUpOutlined /></span>
              </div>
              <a-tooltip :title="formatTokenFull(rangeStats.outputTokens)">
                <div class="stat-value">{{ formatTokenShort(rangeStats.outputTokens) }}</div>
              </a-tooltip>
              <div class="stat-sub"><span class="stat-dot"></span>模型生成内容</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="8" :lg="4">
            <div class="stat-tile tone-cyan">
              <div class="stat-top">
                <span class="stat-label">缓存命中 Token</span>
                <span class="stat-icon"><DatabaseOutlined /></span>
              </div>
              <a-tooltip :title="formatTokenFull(rangeStats.cachedInputTokens)">
                <div class="stat-value">{{ formatTokenShort(rangeStats.cachedInputTokens) }}</div>
              </a-tooltip>
              <div class="stat-sub"><span class="stat-dot"></span>命中缓存的输入 Token</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="8" :lg="4">
            <div class="stat-tile tone-green">
              <div class="stat-top">
                <span class="stat-label">缓存命中率</span>
                <span class="stat-icon"><PercentageOutlined /></span>
              </div>
              <div class="stat-value">{{ formatPercent(rangeStats.cacheHitRate) }}</div>
              <div class="stat-sub"><span class="stat-dot"></span>缓存命中 / 输入 Token</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="8" :lg="4">
            <div class="stat-tile tone-amber">
              <div class="stat-top">
                <span class="stat-label">预估费用</span>
                <span class="stat-icon"><AccountBookOutlined /></span>
              </div>
              <a-tooltip :title="rangeStats.hasPricing ? '按模型配置单价与 Token 用量估算' : '所选范围内的模型均未配置单价'">
                <div class="stat-value">{{ rangeStats.hasPricing ? formatCost(rangeStats.estimatedCost) : '-' }}</div>
              </a-tooltip>
              <div class="stat-sub"><span class="stat-dot"></span>{{ rangeStats.hasPricing ? '按模型单价估算' : '未配置模型单价' }}</div>
            </div>
          </a-col>
          <a-col :xs="12" :sm="12" :md="8" :lg="4">
            <div class="stat-tile tone-primary">
              <div class="stat-top">
                <span class="stat-label">调用次数</span>
                <span class="stat-icon"><ThunderboltOutlined /></span>
              </div>
              <div class="stat-value">{{ rangeStats.callCount || 0 }}</div>
              <div class="stat-sub"><span class="stat-dot"></span>所选范围调用次数</div>
            </div>
          </a-col>
        </a-row>
      </a-spin>
    </a-card>

    <!-- 趋势 + 占比 -->
    <a-row :gutter="[16, 16]" class="chart-row">
      <a-col :xs="24" :lg="15">
        <a-card class="chart-card" :bordered="false">
          <template #title>
            <span class="card-title">每日消耗趋势</span>
            <span class="card-tip">{{ trendTip }}</span>
          </template>
          <a-spin :spinning="summaryLoading">
            <TokenTrendChart :data="summary.trend" :range="range" height="300px" />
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
            <TokenAppPieChart :appStats="summary.appStats" height="300px" />
          </a-spin>
        </a-card>
      </a-col>
    </a-row>

    <!-- 智能体维度统计 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">按智能体统计</span>
        <span class="card-tip">{{ rangeLabel }}</span>
      </template>
      <a-table
        :columns="appColumns"
        :data-source="summary.appStats"
        :loading="summaryLoading"
        :pagination="false"
        row-key="rowKey"
        size="middle"
        :scroll="{ x: 1080 }"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'appName'">
            <span class="app-name">{{ record.appName }}</span>
          </template>
          <template v-else-if="column.key === 'totalTokens'">
            <a-tooltip :title="formatTokenFull(record.totalTokens)">
              <span class="num-strong">{{ formatTokenFull(record.totalTokens) }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'inputTokens'">
            {{ formatTokenFull(record.inputTokens) }}
          </template>
          <template v-else-if="column.key === 'outputTokens'">
            {{ formatTokenFull(record.outputTokens) }}
          </template>
          <template v-else-if="column.key === 'cachedInputTokens'">
            {{ formatTokenFull(record.cachedInputTokens) }}
          </template>
          <template v-else-if="column.key === 'cacheHitRate'">
            {{ formatPercent(record.cacheHitRate) }}
          </template>
          <template v-else-if="column.key === 'estimatedCost'">
            <span class="num-strong">{{ formatCost(record.estimatedCost) }}</span>
          </template>
          <template v-else-if="column.key === 'percent'">
            <div class="percent-cell">
              <a-progress
                :percent="Math.min(100, Number(record.percent) || 0)"
                size="small"
                :show-info="false"
                :stroke-color="{ '0%': '#7cb8ff', '100%': '#1677ff' }"
              />
              <span class="percent-text">{{ record.percent }}%</span>
            </div>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 按模型统计 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">按模型统计</span>
        <span class="card-tip">{{ rangeLabel }}</span>
      </template>
      <a-table
        :columns="modelColumns"
        :data-source="summary.modelStats"
        :loading="summaryLoading"
        :pagination="false"
        row-key="modelName"
        size="middle"
        :scroll="{ x: 1180 }"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'modelName'">
            <span class="app-name">{{ record.modelName }}</span>
          </template>
          <template v-else-if="column.key === 'inputTokens'">
            {{ formatTokenFull(record.inputTokens) }}
          </template>
          <template v-else-if="column.key === 'outputTokens'">
            {{ formatTokenFull(record.outputTokens) }}
          </template>
          <template v-else-if="column.key === 'totalTokens'">
            <span class="num-strong">{{ formatTokenFull(record.totalTokens) }}</span>
          </template>
          <template v-else-if="column.key === 'cachedInputTokens'">
            {{ formatTokenFull(record.cachedInputTokens) }}
          </template>
          <template v-else-if="column.key === 'cacheHitRate'">
            {{ formatPercent(record.cacheHitRate) }}
          </template>
          <template v-else-if="column.key === 'estimatedCost'">
            <a-tooltip v-if="record.hasPricing" :title="modelPriceTip(record)">
              <span class="num-strong">{{ formatCost(record.estimatedCost) }}</span>
            </a-tooltip>
            <a-tag v-else>未配置单价</a-tag>
          </template>
          <template v-else-if="column.key === 'percent'">
            <div class="percent-cell">
              <a-progress
                :percent="Math.min(100, Number(record.percent) || 0)"
                size="small"
                :show-info="false"
                :stroke-color="{ '0%': '#7cb8ff', '100%': '#1677ff' }"
              />
              <span class="percent-text">{{ record.percent }}%</span>
            </div>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 消耗明细 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">Token 消耗明细</span>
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
          placeholder="全部智能体"
          show-search
          option-filter-prop="label"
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
        :scroll="{ x: 1300 }"
        @change="handleTableChange"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'appName'">
            <a-tag color="blue">{{ record.appName }}</a-tag>
          </template>
          <template v-else-if="column.key === 'modelName'">
            <span class="ellipsis-text">{{ record.modelName || '-' }}</span>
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
          <template v-else-if="column.key === 'cachedInputTokenCount'">
            {{ formatTokenFull(record.cachedInputTokenCount) }}
          </template>
          <template v-else-if="column.key === 'estimatedCost'">
            <span class="num-strong">{{ formatCost(record.estimatedCost) }}</span>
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
            <a-descriptions-item label="会话名称">{{ detailData.chatName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="消耗时间">{{ detailData.createTime || '-' }}</a-descriptions-item>
            <a-descriptions-item label="提问时间">{{ detailData.askTime || '-' }}</a-descriptions-item>
            <a-descriptions-item label="输入 Token">{{ formatTokenFull(detailData.inputTokenCount) }}</a-descriptions-item>
            <a-descriptions-item label="输出 Token">{{ formatTokenFull(detailData.outputTokenCount) }}</a-descriptions-item>
            <a-descriptions-item label="合计 Token">
              <span class="num-strong">{{ formatTokenFull(detailData.totalTokenCount) }}</span>
            </a-descriptions-item>
            <a-descriptions-item label="缓存命中(输入)">{{ formatTokenFull(detailData.cachedInputTokenCount) }}</a-descriptions-item>
            <a-descriptions-item label="缓存命中率">{{ formatPercent(detailData.cacheHitRate) }}</a-descriptions-item>
            <a-descriptions-item label="推理 Token">{{ formatTokenFull(detailData.reasoningTokenCount) }}</a-descriptions-item>
            <a-descriptions-item label="使用模型">{{ detailData.modelName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="预估费用">
              <span class="num-strong">{{ formatCost(detailData.estimatedCost) }}</span>
            </a-descriptions-item>
            <a-descriptions-item label="回复耗时">
              {{ detailData.durationSeconds !== null && detailData.durationSeconds !== undefined ? detailData.durationSeconds + ' 秒' : '-' }}
            </a-descriptions-item>
          </a-descriptions>

          <div class="dialog-block">
            <div class="dialog-label ask-label">我的提问</div>
            <div class="dialog-content">{{ detailData.askContent || '（未找到对应提问记录）' }}</div>
          </div>
          <div class="dialog-block">
            <div class="dialog-label answer-label">AI 回复</div>
            <div class="dialog-content">{{ detailData.answerContent || '（无回复内容）' }}</div>
          </div>
          <a-collapse
            v-if="detailData.aiReasoningContent || detailData.aiToolsContent || (detailData.bindLogs && detailData.bindLogs.length > 0)"
            class="detail-collapse"
            ghost
          >
            <a-collapse-panel v-if="detailData.aiReasoningContent" key="reasoning" header="思考过程">
              <div class="collapse-content">{{ detailData.aiReasoningContent }}</div>
            </a-collapse-panel>
            <a-collapse-panel v-if="detailData.aiToolsContent" key="tools" header="调用工具">
              <div class="collapse-content tools-content">{{ detailData.aiToolsContent }}</div>
            </a-collapse-panel>
            <a-collapse-panel v-if="detailData.bindLogs && detailData.bindLogs.length > 0" key="logs" header="AI相关日志">
              <div class="collapse-content">
                <div v-for="(log, index) in detailData.bindLogs" :key="index" class="log-item">
                  <span class="log-type-tag">{{ getLogTypeName(log.logType) }}</span>
                  <span class="log-text">{{ log.logContent }}</span>
                </div>
              </div>
            </a-collapse-panel>
          </a-collapse>
        </div>
        <a-empty v-else-if="!detailLoading" description="暂无详情数据" />
      </a-spin>
    </a-modal>
  </div>
</template>

<script setup>
import { ref, reactive, computed, onMounted } from 'vue';
import {
  AccountBookOutlined,
  ArrowDownOutlined,
  ArrowUpOutlined,
  BarChartOutlined,
  CalendarOutlined,
  ClockCircleOutlined,
  DatabaseOutlined,
  EyeOutlined,
  FundOutlined,
  PercentageOutlined,
  ReloadOutlined,
  RiseOutlined,
  ThunderboltOutlined,
  WalletOutlined,
} from '@ant-design/icons-vue';
import TokenTrendChart from '../../components/TokenTrendChart.vue';
import TokenAppPieChart from '../../components/TokenAppPieChart.vue';
import { getMyTokenUsageSummary, getMyTokenUsagePage, getMyTokenUsageDetail } from '../../api/ai/aitokenusage';
import { getMyTokenQuota } from '../../api/ai/aiTokenQuota';
import { formatCost, formatPercent, formatTokenFull, formatTokenShort, toNumber } from '../../utils/tokenFormat';

// ===== 当月额度 =====
const quotaLoading = ref(false);
const quota = ref({ userId: '', quotaMonth: 0, totalQuota: 0, usedQuota: 0, remainingQuota: 0 });
const quotaMonthLabel = computed(() => {
  const month = quota.value.quotaMonth;
  if (!month) return '当月';
  return `${Math.floor(month / 100)} 年 ${String(month % 100).padStart(2, '0')} 月`;
});
const quotaUsagePercent = computed(() => {
  const total = toNumber(quota.value.totalQuota);
  const used = toNumber(quota.value.usedQuota);
  if (total <= 0) return used > 0 ? 100 : 0;
  return Math.min(100, (used / total) * 100);
});
const quotaProgressStroke = computed(() => {
  if (quotaUsagePercent.value >= 90) return { '0%': '#ffb3b3', '100%': '#f5222d' };
  if (quotaUsagePercent.value >= 70) return { '0%': '#ffe0a3', '100%': '#faad14' };
  return { '0%': '#7cb8ff', '100%': '#1677ff' };
});
const loadQuota = async () => {
  quotaLoading.value = true;
  try {
    const res = await getMyTokenQuota();
    const data = res?.data || {};
    quota.value = {
      userId: data.userId != null ? String(data.userId) : '',
      quotaMonth: toNumber(data.quotaMonth),
      totalQuota: toNumber(data.totalQuota),
      usedQuota: toNumber(data.usedQuota),
      remainingQuota: Math.max(0, toNumber(data.remainingQuota)),
    };
  } catch (error) {
    console.error('获取当月Token额度失败:', error);
  } finally {
    quotaLoading.value = false;
  }
};

// 统计范围：week / month / year
const range = ref('week');
const summaryLoading = ref(false);
const summary = ref({ overview: {}, rangeStats: {}, trend: [], appStats: [], modelStats: [] });

const rangeLabel = computed(() => {
  if (range.value === 'month') return '近一个月';
  if (range.value === 'year') return '近一年';
  return '近一周';
});
const trendTip = computed(() => (range.value === 'year' ? '按月统计最近 12 个月' : '按天统计'));

// 顶部时间范围对应的起止日期（与后端统计窗口一致）
const formatDateStr = (d) => {
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
};
const getRangeDateRange = (val) => {
  const today = new Date();
  let start;
  if (val === 'month') {
    start = new Date(today.getFullYear(), today.getMonth(), today.getDate() - 29);
  } else if (val === 'year') {
    start = new Date(today.getFullYear(), today.getMonth() - 11, 1);
  } else {
    start = new Date(today.getFullYear(), today.getMonth(), today.getDate() - 6);
  }
  return [formatDateStr(start), formatDateStr(today)];
};

const overview = computed(() => summary.value.overview || {});
const rangeStats = computed(() => summary.value.rangeStats || {});

const normalizeAppStats = (list) => {
  return (list || [])
    .map((t) => ({
      ...t,
      rowKey: t.appId != null ? String(t.appId) : 'unknown',
      appId: t.appId,
      appName: t.appName || '未知智能体',
      callCount: toNumber(t.callCount),
      inputTokens: toNumber(t.inputTokens),
      outputTokens: toNumber(t.outputTokens),
      cachedInputTokens: toNumber(t.cachedInputTokens),
      cacheHitRate: toNumber(t.cacheHitRate),
      estimatedCost: toNumber(t.estimatedCost),
      totalTokens: toNumber(t.totalTokens),
      percent: toNumber(t.percent),
    }))
    .sort((a, b) => b.totalTokens - a.totalTokens);
};

const normalizeModelStats = (list) => {
  return (list || [])
    .map((t) => ({
      ...t,
      modelName: t.modelName || '未知模型',
      callCount: toNumber(t.callCount),
      inputTokens: toNumber(t.inputTokens),
      outputTokens: toNumber(t.outputTokens),
      cachedInputTokens: toNumber(t.cachedInputTokens),
      cacheHitRate: toNumber(t.cacheHitRate),
      totalTokens: toNumber(t.totalTokens),
      estimatedCost: toNumber(t.estimatedCost),
      hasPricing: !!t.hasPricing,
      inputPricePerMillion: toNumber(t.inputPricePerMillion),
      outputPricePerMillion: toNumber(t.outputPricePerMillion),
      cachedInputPricePerMillion: toNumber(t.cachedInputPricePerMillion),
      percent: toNumber(t.percent),
    }))
    .sort((a, b) => b.totalTokens - a.totalTokens);
};

const loadSummary = async () => {
  summaryLoading.value = true;
  try {
    const res = await getMyTokenUsageSummary(range.value);
    const data = res?.data || {};
    const rs = data.rangeStats || {};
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
      },
      rangeStats: {
        callCount: toNumber(rs.callCount),
        totalTokens: toNumber(rs.totalTokens),
        inputTokens: toNumber(rs.inputTokens),
        outputTokens: toNumber(rs.outputTokens),
        cachedInputTokens: toNumber(rs.cachedInputTokens),
        cacheHitRate: toNumber(rs.cacheHitRate),
        estimatedCost: toNumber(rs.estimatedCost),
        hasPricing: !!rs.hasPricing,
      },
      trend: (data.trend || []).map((t) => ({
        date: t.date,
        tokens: toNumber(t.tokens),
        inputTokens: toNumber(t.inputTokens),
        outputTokens: toNumber(t.outputTokens),
        cachedInputTokens: toNumber(t.cachedInputTokens),
        cacheHitRate: toNumber(t.cacheHitRate),
        estimatedCost: toNumber(t.estimatedCost),
        count: toNumber(t.count),
      })),
      appStats: normalizeAppStats(data.appStats),
      modelStats: normalizeModelStats(data.modelStats),
    };
  } catch (error) {
    console.error('获取我的Token消耗统计失败:', error);
  } finally {
    summaryLoading.value = false;
  }
};

// ===== 智能体维度表 =====
const appColumns = [
  { title: '智能体', dataIndex: 'appName', key: 'appName', width: 180, ellipsis: true },
  { title: '调用次数', dataIndex: 'callCount', key: 'callCount', width: 100, align: 'right' },
  { title: '输入 Token', dataIndex: 'inputTokens', key: 'inputTokens', width: 140, align: 'right' },
  { title: '输出 Token', dataIndex: 'outputTokens', key: 'outputTokens', width: 140, align: 'right' },
  { title: '合计 Token', dataIndex: 'totalTokens', key: 'totalTokens', width: 150, align: 'right' },
  { title: '缓存命中', dataIndex: 'cachedInputTokens', key: 'cachedInputTokens', width: 140, align: 'right' },
  { title: '缓存命中率', dataIndex: 'cacheHitRate', key: 'cacheHitRate', width: 110, align: 'right' },
  { title: '预估费用', dataIndex: 'estimatedCost', key: 'estimatedCost', width: 120, align: 'right' },
  { title: '消耗占比', dataIndex: 'percent', key: 'percent', width: 180 },
];

// ===== 模型维度表 =====
const modelColumns = [
  { title: '模型', dataIndex: 'modelName', key: 'modelName', width: 180, ellipsis: true },
  { title: '调用次数', dataIndex: 'callCount', key: 'callCount', width: 100, align: 'right' },
  { title: '输入 Token', dataIndex: 'inputTokens', key: 'inputTokens', width: 140, align: 'right' },
  { title: '输出 Token', dataIndex: 'outputTokens', key: 'outputTokens', width: 140, align: 'right' },
  { title: '合计 Token', dataIndex: 'totalTokens', key: 'totalTokens', width: 150, align: 'right' },
  { title: '缓存命中', dataIndex: 'cachedInputTokens', key: 'cachedInputTokens', width: 140, align: 'right' },
  { title: '缓存命中率', dataIndex: 'cacheHitRate', key: 'cacheHitRate', width: 110, align: 'right' },
  { title: '预估费用', dataIndex: 'estimatedCost', key: 'estimatedCost', width: 120, align: 'right' },
  { title: '消耗占比', dataIndex: 'percent', key: 'percent', width: 170 },
];

const modelPriceTip = (record) => {
  const cachedPrice = record.cachedInputPricePerMillion > 0 ? record.cachedInputPricePerMillion : record.inputPricePerMillion;
  return `输入 ${record.inputPricePerMillion} 元/百万Token，输出 ${record.outputPricePerMillion} 元/百万Token，缓存命中 ${cachedPrice} 元/百万Token`;
};

// ===== 消耗明细 =====
const usageList = ref([]);
const usageLoading = ref(false);
const dateRange = ref(getRangeDateRange(range.value));
const filterAppId = ref('0');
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
  const options = [{ value: '0', label: '全部智能体' }];
  summary.value.appStats.forEach((t) => {
    const id = t.appId != null ? String(t.appId) : '';
    if (id && id !== '0' && !options.some((o) => o.value === id)) {
      options.push({ value: id, label: t.appName });
    }
  });
  return options;
});

const usageColumns = [
  { title: '时间', dataIndex: 'createTime', key: 'createTime', width: 155 },
  { title: '智能体', dataIndex: 'appName', key: 'appName', width: 120 },
  { title: '模型', dataIndex: 'modelName', key: 'modelName', width: 140, ellipsis: true },
  { title: '会话', dataIndex: 'chatName', key: 'chatName', width: 120, ellipsis: true },
  { title: '提问摘要', dataIndex: 'askContent', key: 'askContent', width: 200 },
  { title: '输入 Token', dataIndex: 'inputTokenCount', key: 'inputTokenCount', width: 100, align: 'right' },
  { title: '输出 Token', dataIndex: 'outputTokenCount', key: 'outputTokenCount', width: 100, align: 'right' },
  { title: '合计 Token', dataIndex: 'totalTokenCount', key: 'totalTokenCount', width: 110, align: 'right' },
  { title: '缓存命中', dataIndex: 'cachedInputTokenCount', key: 'cachedInputTokenCount', width: 100, align: 'right' },
  { title: '预估费用', dataIndex: 'estimatedCost', key: 'estimatedCost', width: 110, align: 'right' },
  { title: '操作', key: 'action', width: 100, fixed: 'right' },
];

const loadUsageList = async () => {
  usageLoading.value = true;
  try {
    const params = {
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      searchKey: searchKey.value || '',
      AppId: filterAppId.value && filterAppId.value !== '0' ? String(filterAppId.value) : 0,
      StartTime: dateRange.value && dateRange.value.length === 2 ? dateRange.value[0] : null,
      EndTime: dateRange.value && dateRange.value.length === 2 ? dateRange.value[1] : null,
    };
    const res = await getMyTokenUsagePage(params);
    const data = res?.data || {};
    usageList.value = (data.data || []).map((item) => ({
      ...item,
      inputTokenCount: toNumber(item.inputTokenCount),
      outputTokenCount: toNumber(item.outputTokenCount),
      totalTokenCount: toNumber(item.totalTokenCount),
      cachedInputTokenCount: toNumber(item.cachedInputTokenCount),
      cacheHitRate: toNumber(item.cacheHitRate),
      estimatedCost: toNumber(item.estimatedCost),
    }));
    pagination.total = toNumber(data.total);
  } catch (error) {
    console.error('获取我的Token消耗明细失败:', error);
  } finally {
    usageLoading.value = false;
  }
};

const onFilterChange = () => {
  pagination.current = 1;
  loadUsageList();
};

const onRangeChange = () => {
  dateRange.value = getRangeDateRange(range.value);
  pagination.current = 1;
  loadSummary();
  loadUsageList();
};

const resetFilter = () => {
  dateRange.value = getRangeDateRange(range.value);
  filterAppId.value = '0';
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
    const res = await getMyTokenUsageDetail(record.id);
    detailData.value = res?.data || null;
  } catch (error) {
    console.error('获取消耗明细详情失败:', error);
    detailVisible.value = false;
  } finally {
    detailLoading.value = false;
  }
};

// AI相关日志类型名称
const getLogTypeName = (logType) => {
  const types = {
    1: '知识库',
    2: '网络搜索',
    3: '系统提示词',
    4: '文件内容',
    5: '推荐问题',
    6: '工具调用',
    7: '思考过程',
  };
  return types[logType] || '其他日志';
};

onMounted(() => {
  loadQuota();
  loadSummary();
  loadUsageList();
});
</script>

<style scoped src="../../css/tokenUsage.css"></style>

<style scoped>
.quota-progress {
  margin-top: 6px;
}
</style>
