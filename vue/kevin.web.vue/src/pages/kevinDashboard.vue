<template>
  <div class="dashboard-container">
    <!-- 欢迎区 + 快捷入口 -->
    <div class="welcome-card">
      <div class="welcome-text">
        <h1>欢迎回来，<span class="welcome-user-name">{{ userName }}</span></h1>
        <p>欢迎来到 AI 智能体后台管理系统主页</p>
      </div>
      <div class="quick-entries">
        <a-button type="primary" @click="goTo('/home/my/ai-token-usage')">
          <template #icon><PieChartOutlined /></template>
          消耗统计
        </a-button>
        <a-button @click="goTo('/home/my/message')">
          <template #icon><MessageOutlined /></template>
          我的消息
        </a-button>
        <a-button @click="goTo('/home/my/ai-chat')">
          <template #icon><RobotOutlined /></template>
          我的AI对话
        </a-button>
      </div>
    </div>

    <!-- 数据概览 -->
    <a-row :gutter="[16, 16]">
      <!-- Token 消耗统计 -->
      <a-col :xs="24" :lg="10">
        <a-card class="dash-card" :bordered="false">
          <div class="dash-card-head">
            <div class="dash-card-title">
              <span class="dash-icon tone-blue"><ThunderboltOutlined /></span>
              <div>
                <div class="dash-title-main">Token 消耗统计</div>
                <div class="dash-title-desc">个人对话与自动任务的 Token 消耗</div>
              </div>
            </div>
            <a-button type="link" size="small" @click="goTo('/home/my/ai-token-usage')">
              查看详情<ArrowRightOutlined />
            </a-button>
          </div>
          <a-spin :spinning="usageLoading">
            <div class="usage-grid">
              <div class="usage-tile">
                <span class="usage-label">今日消耗</span>
                <a-tooltip :title="formatTokenFull(usage.todayTokens)">
                  <span class="usage-value">{{ formatTokenShort(usage.todayTokens) }}</span>
                </a-tooltip>
                <span class="usage-sub">{{ usage.todayCount }} 次调用</span>
              </div>
              <div class="usage-tile">
                <span class="usage-label">近 7 天消耗</span>
                <a-tooltip :title="formatTokenFull(usage.weekTokens)">
                  <span class="usage-value">{{ formatTokenShort(usage.weekTokens) }}</span>
                </a-tooltip>
                <span class="usage-sub">{{ usage.weekCount }} 次调用</span>
              </div>
              <div class="usage-tile">
                <span class="usage-label">近 30 天消耗</span>
                <a-tooltip :title="formatTokenFull(usage.monthTokens)">
                  <span class="usage-value">{{ formatTokenShort(usage.monthTokens) }}</span>
                </a-tooltip>
                <span class="usage-sub">{{ usage.monthCount }} 次调用</span>
              </div>
              <div class="usage-tile">
                <span class="usage-label">累计消耗</span>
                <a-tooltip :title="formatTokenFull(usage.totalTokens)">
                  <span class="usage-value">{{ formatTokenShort(usage.totalTokens) }}</span>
                </a-tooltip>
                <span class="usage-sub">{{ usage.totalCount }} 次调用</span>
              </div>
            </div>
          </a-spin>
        </a-card>
      </a-col>

      <!-- 当月使用额度 -->
      <a-col :xs="24" :lg="8">
        <a-card class="dash-card" :bordered="false">
          <div class="dash-card-head">
            <div class="dash-card-title">
              <span class="dash-icon tone-primary"><WalletOutlined /></span>
              <div>
                <div class="dash-title-main">当月使用额度</div>
                <div class="dash-title-desc">{{ quotaMonthLabel }} · 每月 1 日自动重置</div>
              </div>
            </div>
            <a-button type="link" size="small" @click="goTo('/home/my/ai-token-usage')">
              查看详情<ArrowRightOutlined />
            </a-button>
          </div>
          <a-spin :spinning="quotaLoading">
            <div class="quota-total-row">
              <span class="quota-total-label">当月总额度</span>
              <a-tooltip :title="formatTokenFull(quota.totalQuota)">
                <span class="quota-total-value">{{ formatTokenShort(quota.totalQuota) }}</span>
              </a-tooltip>
            </div>
            <a-progress
              :percent="quotaUsagePercent"
              :show-info="false"
              :stroke-color="quotaProgressStroke"
              class="quota-progress"
            />
            <div class="quota-meta-row">
              <div class="quota-meta-item">
                <span class="quota-meta-label">已用额度</span>
                <a-tooltip :title="formatTokenFull(quota.usedQuota)">
                  <span class="quota-meta-value used">{{ formatTokenShort(quota.usedQuota) }}</span>
                </a-tooltip>
              </div>
              <div class="quota-meta-item">
                <span class="quota-meta-label">剩余额度</span>
                <a-tooltip :title="formatTokenFull(quota.remainingQuota)">
                  <span class="quota-meta-value remaining">{{ formatTokenShort(quota.remainingQuota) }}</span>
                </a-tooltip>
              </div>
              <div class="quota-meta-item">
                <span class="quota-meta-label">使用进度</span>
                <span class="quota-meta-value">{{ quotaUsagePercent.toFixed(2) }}%</span>
              </div>
            </div>
          </a-spin>
        </a-card>
      </a-col>

      <!-- 我的消息 -->
      <a-col :xs="24" :lg="6">
        <a-card class="dash-card message-card" :bordered="false">
          <div class="dash-card-head">
            <div class="dash-card-title">
              <span class="dash-icon tone-green"><MessageOutlined /></span>
              <div>
                <div class="dash-title-main">我的消息</div>
                <div class="dash-title-desc">系统通知、公告与私信</div>
              </div>
            </div>
          </div>
          <a-spin :spinning="messageLoading">
            <div class="message-body">
              <div class="message-count-wrap">
                <a-tooltip :title="`${myNoReadCount} 条未读消息`">
                  <span class="message-count">{{ myNoReadCount }}</span>
                </a-tooltip>
                <span class="message-count-unit">条未读消息</span>
              </div>
              <a-button type="primary" ghost @click="goTo('/home/my/message')">
                <template #icon><MessageOutlined /></template>
                进入我的消息
              </a-button>
            </div>
          </a-spin>
        </a-card>
      </a-col>
    </a-row>

    <!-- 近一周消耗趋势与智能体占比 -->
    <a-row :gutter="[16, 16]" class="chart-row">
      <a-col :xs="24" :lg="15">
        <a-card class="dash-card" :bordered="false">
          <div class="dash-card-head">
            <div class="dash-card-title">
              <span class="dash-icon tone-blue"><LineChartOutlined /></span>
              <div>
                <div class="dash-title-main">每日消耗趋势</div>
                <div class="dash-title-desc">近一周 · 按天统计</div>
              </div>
            </div>
            <a-button type="link" size="small" @click="goTo('/home/my/ai-token-usage')">
              查看详情<ArrowRightOutlined />
            </a-button>
          </div>
          <a-spin :spinning="usageLoading">
            <TokenTrendChart :data="usageTrend" range="week" height="300px" />
          </a-spin>
        </a-card>
      </a-col>
      <a-col :xs="24" :lg="9">
        <a-card class="dash-card" :bordered="false">
          <div class="dash-card-head">
            <div class="dash-card-title">
              <span class="dash-icon tone-primary"><PieChartOutlined /></span>
              <div>
                <div class="dash-title-main">智能体消耗占比</div>
                <div class="dash-title-desc">近一周 · 按智能体统计</div>
              </div>
            </div>
            <a-button type="link" size="small" @click="goTo('/home/my/ai-token-usage')">
              查看详情<ArrowRightOutlined />
            </a-button>
          </div>
          <a-spin :spinning="usageLoading">
            <TokenAppPieChart :appStats="usageAppStats" height="300px" />
          </a-spin>
        </a-card>
      </a-col>
    </a-row>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue';
import { useRouter } from 'vue-router';
import {
  ArrowRightOutlined,
  LineChartOutlined,
  MessageOutlined,
  PieChartOutlined,
  RobotOutlined,
  ThunderboltOutlined,
  WalletOutlined,
} from '@ant-design/icons-vue';
import TokenTrendChart from '@/components/TokenTrendChart.vue';
import TokenAppPieChart from '@/components/TokenAppPieChart.vue';
import { GetMyNoReadCount } from '@/api/message.js';
import { getMyTokenUsageSummary } from '@/api/ai/aitokenusage';
import { getMyTokenQuota } from '@/api/ai/aiTokenQuota';
import { formatTokenFull, formatTokenShort, toNumber } from '@/utils/tokenFormat';

const router = useRouter();

// 当前登录用户名称（登录时由 /api/User/GetUser 写入 localStorage）
const userName = ref('管理员');
try {
  const raw = localStorage.getItem('user');
  const user = raw ? JSON.parse(raw) : null;
  if (user?.name) userName.value = user.name;
  else if (user?.nickName) userName.value = user.nickName;
} catch {
  /* ignore */
}

// 快捷跳转（单页面/标签页两种模式下 kevinHome 均会按路由切换或打开对应页签）
const goTo = (path) => {
  router.push(path);
};

// ===== Token 消耗统计 =====
const usageLoading = ref(false);
const usage = ref({
  todayTokens: 0,
  weekTokens: 0,
  monthTokens: 0,
  totalTokens: 0,
  todayCount: 0,
  weekCount: 0,
  monthCount: 0,
  totalCount: 0,
});

const usageTrend = ref([]);
const usageAppStats = ref([]);

const loadUsage = async () => {
  usageLoading.value = true;
  try {
    const res = await getMyTokenUsageSummary('week');
    const data = res?.data || {};
    const overview = data.overview || {};
    usage.value = {
      todayTokens: toNumber(overview.todayTokens),
      weekTokens: toNumber(overview.weekTokens),
      monthTokens: toNumber(overview.monthTokens),
      totalTokens: toNumber(overview.totalTokens),
      todayCount: toNumber(overview.todayCount),
      weekCount: toNumber(overview.weekCount),
      monthCount: toNumber(overview.monthCount),
      totalCount: toNumber(overview.totalCount),
    };
    usageTrend.value = (data.trend || []).map((t) => ({
      date: t.date,
      tokens: toNumber(t.tokens),
      inputTokens: toNumber(t.inputTokens),
      outputTokens: toNumber(t.outputTokens),
      cachedInputTokens: toNumber(t.cachedInputTokens),
      cacheHitRate: toNumber(t.cacheHitRate),
      estimatedCost: toNumber(t.estimatedCost),
      count: toNumber(t.count),
    }));
    usageAppStats.value = (data.appStats || []).map((t) => ({
      ...t,
      appName: t.appName || '未知智能体',
      callCount: toNumber(t.callCount),
      totalTokens: toNumber(t.totalTokens),
      percent: toNumber(t.percent),
    }));
  } catch (error) {
    console.error('获取Token消耗统计失败:', error);
  } finally {
    usageLoading.value = false;
  }
};

// ===== 当月使用额度 =====
const quotaLoading = ref(false);
const quota = ref({ quotaMonth: 0, totalQuota: 0, usedQuota: 0, remainingQuota: 0 });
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

// ===== 我的消息 =====
const messageLoading = ref(false);
const myNoReadCount = ref(0);

const loadMessageCount = async () => {
  messageLoading.value = true;
  try {
    const response = await GetMyNoReadCount();
    if (response.code === 200) {
      myNoReadCount.value = toNumber(response.data);
    }
  } catch (error) {
    console.error('获取未读消息数量失败:', error);
  } finally {
    messageLoading.value = false;
  }
};

onMounted(() => {
  loadUsage();
  loadQuota();
  loadMessageCount();
});
</script>

<style scoped>
.dashboard-container {
  color: rgba(0, 0, 0, 0.88);
}

.welcome-card {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 16px;
  background: #fff;
  border-radius: 14px;
  padding: 22px 24px;
  margin-bottom: 16px;
  border: 1px solid #eef2f7;
  box-shadow: 0 1px 2px rgba(15, 23, 42, 0.03), 0 10px 28px -22px rgba(15, 35, 95, 0.25);
}

.welcome-card h1 {
  color: rgba(0, 0, 0, 0.88);
  font-size: 20px;
  font-weight: 600;
  margin-bottom: 6px;
}

.welcome-user-name {
  font-size: 30px;
  font-weight: 700;
  color: var(--accent);
  margin-left: 2px;
}

.welcome-card p {
  color: rgba(0, 0, 0, 0.45);
  font-size: 13px;
  margin-bottom: 0;
}

.quick-entries {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
}

.dash-card {
  height: 100%;
  border-radius: 14px;
  border: 1px solid #eef2f7;
  box-shadow: 0 1px 2px rgba(15, 23, 42, 0.03), 0 10px 28px -22px rgba(15, 35, 95, 0.25);
}

.chart-row {
  margin-top: 16px;
}

.dash-card :deep(.ant-card-body) {
  padding: 18px 20px 20px;
}

.dash-card-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 14px;
}

.dash-card-title {
  display: flex;
  align-items: center;
  gap: 10px;
}

.dash-icon {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  font-size: 17px;
  color: #fff;
  flex-shrink: 0;
}

.dash-icon.tone-blue {
  background: linear-gradient(135deg, #1677ff 0%, #4096ff 100%);
  box-shadow: 0 6px 14px -6px rgba(22, 119, 255, 0.55);
}

.dash-icon.tone-primary {
  background: linear-gradient(135deg, #722ed1 0%, #9254de 100%);
  box-shadow: 0 6px 14px -6px rgba(114, 46, 209, 0.5);
}

.dash-icon.tone-green {
  background: linear-gradient(135deg, #389e0d 0%, #73d13d 100%);
  box-shadow: 0 6px 14px -6px rgba(56, 158, 13, 0.5);
}

.dash-title-main {
  font-size: 15px;
  font-weight: 600;
  color: #1f2937;
  line-height: 1.3;
}

.dash-title-desc {
  font-size: 12px;
  color: #9aa4b2;
  margin-top: 2px;
}

/* ===== Token 消耗统计 ===== */
.usage-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}

.usage-tile {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 12px 14px;
  border-radius: 12px;
  border: 1px solid #e9eef5;
  background: #f8fafc;
}

.usage-label {
  font-size: 12px;
  color: #6b7280;
}

.usage-value {
  font-size: 20px;
  font-weight: 700;
  color: #1677ff;
  line-height: 1.2;
  font-variant-numeric: tabular-nums;
}

.usage-sub {
  font-size: 12px;
  color: #9aa4b2;
}

/* ===== 当月使用额度 ===== */
.quota-total-row {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 4px;
}

.quota-total-label {
  font-size: 13px;
  color: #6b7280;
}

.quota-total-value {
  font-size: 26px;
  font-weight: 700;
  color: #722ed1;
  line-height: 1.2;
  font-variant-numeric: tabular-nums;
}

.quota-progress {
  margin: 6px 0 14px;
}

.quota-progress :deep(.ant-progress-bg) {
  border-radius: 999px;
}

.quota-meta-row {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
}

.quota-meta-item {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 10px 12px;
  border-radius: 10px;
  border: 1px solid #eef2f7;
  background: #f8fafc;
}

.quota-meta-label {
  font-size: 12px;
  color: #9aa4b2;
}

.quota-meta-value {
  font-size: 15px;
  font-weight: 600;
  color: #1f2937;
  font-variant-numeric: tabular-nums;
}

.quota-meta-value.used {
  color: #1677ff;
}

.quota-meta-value.remaining {
  color: #389e0d;
}

/* ===== 我的消息 ===== */
.message-body {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 16px;
  padding: 10px 0 6px;
}

.message-count-wrap {
  display: flex;
  align-items: baseline;
  gap: 6px;
}

.message-count {
  font-size: 40px;
  font-weight: 700;
  line-height: 1.1;
  color: #389e0d;
  font-variant-numeric: tabular-nums;
}

.message-count-unit {
  font-size: 13px;
  color: #6b7280;
}

/* ghost 主按钮：全局 buttons.css 用 !important 把背景刷成主题色，与 antd ghost 的主题色文字同色导致文字隐形，这里恢复透明背景+主题色文字 */
:deep(.ant-btn-background-ghost.ant-btn-primary) {
  background: transparent !important;
  border-color: var(--accent) !important;
  color: var(--accent) !important;
}

:deep(.ant-btn-background-ghost.ant-btn-primary:hover),
:deep(.ant-btn-background-ghost.ant-btn-primary:focus) {
  background: var(--accent) !important;
  color: #fff !important;
}
</style>
