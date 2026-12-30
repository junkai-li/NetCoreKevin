<template>
  <div class="token-usage-page">
    <!-- 页面概览与筛选 -->
    <a-card class="overview-card" :bordered="false">
      <div class="overview-header">
        <div class="overview-title">
          <span class="title-badge"><ThunderboltOutlined /></span>
          <div class="title-text">
            <span class="title-main">技能调用日志</span>
            <span class="title-desc">统计每个技能被调用的次数、累计与平均响应耗时，并记录谁在什么智能体、什么对话中调用了该技能</span>
          </div>
        </div>
        <div class="overview-actions">
          <a-button @click="refreshAll">
            <template #icon><ReloadOutlined /></template>
            刷新
          </a-button>
        </div>
      </div>

      <div class="filter-bar">
        <a-range-picker
          v-model:value="filters.dateRange"
          value-format="YYYY-MM-DD"
          :allow-clear="false"
          :placeholder="['开始日期', '结束日期']"
          style="width: 250px"
          @change="onFilterChange"
        />
        <a-select
          v-model:value="filters.skillType"
          placeholder="技能类型"
          allow-clear
          :options="skillTypeOptions"
          style="width: 150px"
          @change="onFilterChange"
        />
        <a-select
          v-model:value="filters.isSuccess"
          placeholder="调用状态"
          allow-clear
          :options="statusOptions"
          style="width: 120px"
          @change="onFilterChange"
        />
        <a-input-search
          v-model:value="filters.searchKey"
          placeholder="搜索技能 / 工具 / 操作人 / 智能体 / 对话"
          allow-clear
          style="width: 300px"
          @search="onFilterChange"
        />
        <a-button @click="resetFilters">
          <template #icon><ReloadOutlined /></template>
          重置
        </a-button>
      </div>

      <a-row :gutter="[16, 16]" class="overview-stats">
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-primary">
            <div class="stat-top">
              <span class="stat-label">累计调用次数</span>
              <span class="stat-icon"><ThunderboltOutlined /></span>
            </div>
            <div class="stat-value">{{ formatCount(overview.totalCallCount) }}</div>
            <div class="stat-sub"><span class="stat-dot"></span>成功 {{ formatCount(overview.successCount) }} 次</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-blue">
            <div class="stat-top">
              <span class="stat-label">被调用技能种类</span>
              <span class="stat-icon"><AppstoreOutlined /></span>
            </div>
            <div class="stat-value">{{ formatCount(overview.skillKindCount) }}</div>
            <div class="stat-sub"><span class="stat-dot"></span>不同技能 / 工具</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-cyan">
            <div class="stat-top">
              <span class="stat-label">平均响应耗时</span>
              <span class="stat-icon"><ClockCircleOutlined /></span>
            </div>
            <div class="stat-value">{{ formatTaken(overview.avgDurationMs) }}</div>
            <div class="stat-sub"><span class="stat-dot"></span>累计耗时 {{ formatTaken(overview.totalDurationMs) }}</div>
          </div>
        </a-col>
        <a-col :xs="12" :sm="12" :md="6">
          <div class="stat-tile tone-amber">
            <div class="stat-top">
              <span class="stat-label">调用失败次数</span>
              <span class="stat-icon"><WarningOutlined /></span>
            </div>
            <div class="stat-value">{{ formatCount(overview.failCount) }}</div>
            <div class="stat-sub"><span class="stat-dot"></span>失败率 {{ failRate }}</div>
          </div>
        </a-col>
      </a-row>
    </a-card>

    <!-- 按技能统计 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">按技能统计</span>
        <span class="card-tip">每个技能被调用多少次、累计耗时与平均响应耗时（按调用次数降序）</span>
      </template>
      <a-table
        :columns="statColumns"
        :data-source="skillStats"
        :loading="summaryLoading"
        :pagination="false"
        row-key="rowKey"
        size="middle"
        :scroll="{ x: 1320 }"
      >
        <template #bodyCell="{ column, record, index }">
          <template v-if="column.key === 'rank'">
            <span class="rank-badge" :class="index < 3 ? `top-${index + 1}` : ''">{{ index + 1 }}</span>
          </template>
          <template v-else-if="column.key === 'skillName'">
            <span class="app-name">{{ record.skillName || '-' }}</span>
          </template>
          <template v-else-if="column.key === 'skillType'">
            <span class="skill-type-tag" :class="typeClass(record.skillType)">{{ skillTypeLabel(record.skillType) }}</span>
          </template>
          <template v-else-if="column.key === 'callCount'">
            <span class="num-strong">{{ formatCount(record.callCount) }}</span>
          </template>
          <template v-else-if="column.key === 'percent'">
            <div class="percent-cell">
              <a-progress
                :percent="Math.min(100, record.percent)"
                size="small"
                :show-info="false"
                :stroke-color="{ '0%': '#7cb8ff', '100%': '#1677ff' }"
              />
              <span class="percent-text">{{ record.percent.toFixed(2) }}%</span>
            </div>
          </template>
          <template v-else-if="column.key === 'totalDurationMs'">
            {{ formatMs(record.totalDurationMs) }}
          </template>
          <template v-else-if="column.key === 'avgDurationMs'">
            <span class="num-strong">{{ formatMs(record.avgDurationMs) }}</span>
          </template>
          <template v-else-if="column.key === 'maxDurationMs'">
            {{ formatMs(record.maxDurationMs) }}
          </template>
          <template v-else-if="column.key === 'failCount'">
            <span :class="record.failCount > 0 ? 'fail-text' : ''">{{ formatCount(record.failCount) }}</span>
          </template>
          <template v-else-if="column.key === 'lastCallTime'">
            {{ record.lastCallTime || '-' }}
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 调用明细 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">调用明细</span>
        <span class="card-tip">每次技能调用的操作人、智能体、对话与响应耗时</span>
      </template>
      <a-table
        :columns="logColumns"
        :data-source="logList"
        :loading="logLoading"
        :pagination="pagination"
        row-key="rowKey"
        size="middle"
        :scroll="{ x: 1480 }"
        @change="handleTableChange"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'createTime'">
            {{ record.createTime || '-' }}
          </template>
          <template v-else-if="column.key === 'userName'">
            {{ record.userName || '-' }}
          </template>
          <template v-else-if="column.key === 'appName'">
            {{ record.appName || '-' }}
          </template>
          <template v-else-if="column.key === 'chatName'">
            <a-tooltip :title="record.chatName">
              <span class="ellipsis-text">{{ record.chatName || '-' }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'skillName'">
            <span class="num-strong">{{ record.skillName || '-' }}</span>
          </template>
          <template v-else-if="column.key === 'toolName'">
            <a-tooltip :title="record.toolName">
              <span class="ellipsis-text">{{ record.toolName || '-' }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'skillType'">
            <span class="skill-type-tag" :class="typeClass(record.skillType)">{{ skillTypeLabel(record.skillType) }}</span>
          </template>
          <template v-else-if="column.key === 'durationMs'">
            {{ formatMs(record.durationMs) }}
          </template>
          <template v-else-if="column.key === 'isSuccess'">
            <span class="status-tag" :class="record.isSuccess ? 'status-success' : 'status-fail'">
              {{ record.isSuccess ? '成功' : '失败' }}
            </span>
          </template>
          <template v-else-if="column.key === 'action'">
            <a-button type="link" size="small" @click="openDetail(record)">
              <template #icon><EyeOutlined /></template>
              查看详情
            </a-button>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 调用详情弹窗 -->
    <a-modal v-model:open="detailVisible" title="技能调用详情" :footer="null" width="860px" destroy-on-close>
      <a-spin :spinning="detailLoading">
        <div v-if="detailData" class="detail-body">
          <a-descriptions :column="2" bordered size="small">
            <a-descriptions-item label="技能名称">{{ detailData.skillName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="技能类型">
              <span class="skill-type-tag" :class="typeClass(detailData.skillType)">{{ skillTypeLabel(detailData.skillType) }}</span>
            </a-descriptions-item>
            <a-descriptions-item label="调用工具">{{ detailData.toolName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="响应耗时">{{ formatTaken(detailData.durationMs) }}</a-descriptions-item>
            <a-descriptions-item label="操作人">{{ detailData.userName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="智能体">{{ detailData.appName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="会话名称">{{ detailData.chatName || '-' }}</a-descriptions-item>
            <a-descriptions-item label="调用时间">{{ formatTime(detailData.createTime) || '-' }}</a-descriptions-item>
            <a-descriptions-item label="调用结果">
              <span class="status-tag" :class="detailData.isSuccess ? 'status-success' : 'status-fail'">
                {{ detailData.isSuccess ? '成功' : '失败' }}
              </span>
            </a-descriptions-item>
            <a-descriptions-item v-if="!detailData.isSuccess" label="失败原因">
              {{ detailData.errorMessage || '-' }}
            </a-descriptions-item>
          </a-descriptions>

          <div v-if="detailData.askContent || detailData.answerContent || detailData.toolsContent" class="related-chat">
            <div class="related-chat-title">关联聊天记录</div>
            <div v-if="detailData.askContent" class="dialog-block">
              <div class="dialog-label ask-label">
                用户提问
                <span v-if="detailData.askTime" class="dialog-time">{{ formatTime(detailData.askTime) }}</span>
              </div>
              <div class="dialog-content">{{ detailData.askContent }}</div>
            </div>
            <div v-if="detailData.answerContent" class="dialog-block">
              <div class="dialog-label answer-label">AI 回复</div>
              <div class="dialog-content">{{ detailData.answerContent }}</div>
            </div>
            <div v-if="detailData.toolsContent" class="dialog-block">
              <div class="dialog-label tools-label">相关调用（工具调用过程）</div>
              <div class="dialog-content tools-content">{{ detailData.toolsContent }}</div>
            </div>
          </div>
        </div>
      </a-spin>
    </a-modal>
  </div>
</template>

<script setup>
import { ref, reactive, computed, onMounted } from 'vue';
import {
  AppstoreOutlined,
  ClockCircleOutlined,
  EyeOutlined,
  ReloadOutlined,
  ThunderboltOutlined,
  WarningOutlined,
} from '@ant-design/icons-vue';
import {
  getSkillCallLogSummary,
  getSkillCallLogPage,
  getSkillCallLogDetail,
} from '../../api/ai/aiskillcalllog';
import { toNumber } from '../../utils/tokenFormat';

// ===== 技能类型元数据 =====
const SKILL_TYPE_LABELS = {
  Skill: '技能',
  Tool: '工具',
  Mcp: 'MCP',
  Memory: '记忆',
  Knowledge: '知识库',
  ImageGen: '文生图',
  Preference: '偏好',
  Compaction: '压缩',
  Plan: '规划',
};

const skillTypeOptions = [
  { value: 'Skill', label: '技能（Agent Skill）' },
  { value: 'Tool', label: '工具' },
  { value: 'Mcp', label: 'MCP' },
  { value: 'Memory', label: '记忆' },
  { value: 'Knowledge', label: '知识库' },
  { value: 'ImageGen', label: '文生图' },
  { value: 'Preference', label: '偏好' },
  { value: 'Compaction', label: '压缩' },
  { value: 'Plan', label: '规划' },
];

const statusOptions = [
  { value: true, label: '成功' },
  { value: false, label: '失败' },
];

const skillTypeLabel = (type) => SKILL_TYPE_LABELS[type] || type || '工具';
const typeClass = (type) => `type-${String(type || 'Tool').toLowerCase()}`;

// ===== 格式化 =====
const formatCount = (value) => toNumber(value).toLocaleString('zh-CN');
const formatMs = (value) =>
  toNumber(value).toLocaleString('zh-CN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const formatTaken = (ms) => {
  const value = toNumber(ms);
  if (value >= 60000) return `${(value / 60000).toFixed(2)} 分钟`;
  if (value >= 1000) return `${(value / 1000).toFixed(2)} 秒`;
  return `${value.toLocaleString('zh-CN', { maximumFractionDigits: 2 })} ms`;
};
const formatTime = (value) => {
  if (!value) return '';
  return String(value).replace('T', ' ').slice(0, 19);
};

// ===== 筛选 =====
// 默认查询最近 7 天（含今天），避免全量扫描日志表
const DEFAULT_RANGE_DAYS = 7;
const formatDate = (date) => {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
};
const getDefaultDateRange = () => {
  const end = new Date();
  const start = new Date();
  start.setDate(end.getDate() - (DEFAULT_RANGE_DAYS - 1));
  return [formatDate(start), formatDate(end)];
};

const filters = reactive({
  dateRange: getDefaultDateRange(),
  skillType: undefined,
  isSuccess: undefined,
  searchKey: '',
});

const buildFilterParams = () => {
  const params = {
    SkillType: filters.skillType || '',
    IsSuccess:
      filters.isSuccess === undefined || filters.isSuccess === null || filters.isSuccess === ''
        ? null
        : filters.isSuccess,
    searchKey: filters.searchKey || '',
  };
  if (filters.dateRange && filters.dateRange.length === 2) {
    params.StartTime = filters.dateRange[0];
    params.EndTime = filters.dateRange[1];
  }
  return params;
};

const onFilterChange = () => {
  pagination.current = 1;
  loadSummary();
  loadLogs();
};

const resetFilters = () => {
  filters.dateRange = getDefaultDateRange();
  filters.skillType = undefined;
  filters.isSuccess = undefined;
  filters.searchKey = '';
  onFilterChange();
};

const refreshAll = () => {
  loadSummary();
  loadLogs();
};

// ===== 总览 + 按技能统计 =====
const summaryLoading = ref(false);
const overview = reactive({
  totalCallCount: 0,
  successCount: 0,
  failCount: 0,
  skillKindCount: 0,
  totalDurationMs: 0,
  avgDurationMs: 0,
});
const skillStats = ref([]);

const failRate = computed(() => {
  if (!overview.totalCallCount) return '0.00%';
  return `${((overview.failCount / overview.totalCallCount) * 100).toFixed(2)}%`;
});

const loadSummary = async () => {
  summaryLoading.value = true;
  try {
    const res = await getSkillCallLogSummary(buildFilterParams());
    const data = res?.data || {};
    const ov = data.overview || {};
    overview.totalCallCount = toNumber(ov.totalCallCount);
    overview.successCount = toNumber(ov.successCount);
    overview.failCount = toNumber(ov.failCount);
    overview.skillKindCount = toNumber(ov.skillKindCount);
    overview.totalDurationMs = toNumber(ov.totalDurationMs);
    overview.avgDurationMs = toNumber(ov.avgDurationMs);
    skillStats.value = (data.skillStats || []).map((item) => ({
      ...item,
      rowKey: `${item.skillType || 'Tool'}|${item.skillName || ''}`,
      callCount: toNumber(item.callCount),
      successCount: toNumber(item.successCount),
      failCount: toNumber(item.failCount),
      totalDurationMs: toNumber(item.totalDurationMs),
      avgDurationMs: toNumber(item.avgDurationMs),
      maxDurationMs: toNumber(item.maxDurationMs),
      percent: toNumber(item.percent),
      lastCallTime: formatTime(item.lastCallTime),
    }));
  } catch (error) {
    console.error('获取技能调用统计失败:', error);
  } finally {
    summaryLoading.value = false;
  }
};

const statColumns = [
  { title: '排名', key: 'rank', width: 70, align: 'center' },
  { title: '技能名称', dataIndex: 'skillName', key: 'skillName', width: 200, ellipsis: true },
  { title: '类型', dataIndex: 'skillType', key: 'skillType', width: 100, align: 'center' },
  { title: '调用次数', dataIndex: 'callCount', key: 'callCount', width: 100, align: 'right' },
  { title: '调用占比', dataIndex: 'percent', key: 'percent', width: 190 },
  { title: '累计耗时(ms)', dataIndex: 'totalDurationMs', key: 'totalDurationMs', width: 130, align: 'right' },
  { title: '平均响应耗时(ms)', dataIndex: 'avgDurationMs', key: 'avgDurationMs', width: 150, align: 'right' },
  { title: '最大耗时(ms)', dataIndex: 'maxDurationMs', key: 'maxDurationMs', width: 120, align: 'right' },
  { title: '失败次数', dataIndex: 'failCount', key: 'failCount', width: 90, align: 'right' },
  { title: '最后调用时间', dataIndex: 'lastCallTime', key: 'lastCallTime', width: 170 },
];

// ===== 调用明细 =====
const logLoading = ref(false);
const logList = ref([]);
const pagination = reactive({
  current: 1,
  pageSize: 10,
  total: 0,
  showSizeChanger: true,
  showQuickJumper: true,
  showTotal: (total) => `共 ${total} 条调用记录`,
});

const loadLogs = async () => {
  logLoading.value = true;
  try {
    const params = {
      ...buildFilterParams(),
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
    };
    const res = await getSkillCallLogPage(params);
    const data = res?.data || {};
    logList.value = (data.data || []).map((item) => ({
      ...item,
      rowKey: String(item.id),
      durationMs: toNumber(item.durationMs),
      createTime: formatTime(item.createTime),
    }));
    pagination.total = toNumber(data.total);
  } catch (error) {
    console.error('获取技能调用日志列表失败:', error);
  } finally {
    logLoading.value = false;
  }
};

const logColumns = [
  { title: '调用时间', dataIndex: 'createTime', key: 'createTime', width: 170 },
  { title: '操作人', dataIndex: 'userName', key: 'userName', width: 120, ellipsis: true },
  { title: '智能体', dataIndex: 'appName', key: 'appName', width: 150, ellipsis: true },
  { title: '对话', dataIndex: 'chatName', key: 'chatName', width: 180, ellipsis: true },
  { title: '技能名称', dataIndex: 'skillName', key: 'skillName', width: 170, ellipsis: true },
  { title: '调用工具', dataIndex: 'toolName', key: 'toolName', width: 160, ellipsis: true },
  { title: '类型', dataIndex: 'skillType', key: 'skillType', width: 90, align: 'center' },
  { title: '响应耗时(ms)', dataIndex: 'durationMs', key: 'durationMs', width: 120, align: 'right' },
  { title: '状态', dataIndex: 'isSuccess', key: 'isSuccess', width: 90, align: 'center' },
  { title: '操作', key: 'action', width: 110, fixed: 'right' },
];

const handleTableChange = (pager) => {
  pagination.current = pager.current;
  pagination.pageSize = pager.pageSize;
  loadLogs();
};

// ===== 调用详情 =====
const detailVisible = ref(false);
const detailLoading = ref(false);
const detailData = ref(null);

const openDetail = async (record) => {
  detailVisible.value = true;
  detailData.value = null;
  detailLoading.value = true;
  try {
    const res = await getSkillCallLogDetail(record.id);
    detailData.value = res?.data || null;
  } catch (error) {
    console.error('获取技能调用日志详情失败:', error);
    detailVisible.value = false;
  } finally {
    detailLoading.value = false;
  }
};

onMounted(() => {
  loadSummary();
  loadLogs();
});
</script>

<style scoped src="../../css/tokenUsage.css"></style>

<style scoped>
.related-chat {
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.related-chat-title {
  font-size: 13px;
  font-weight: 600;
  color: #1f2937;
}
.dialog-time {
  margin-left: auto;
  font-size: 12px;
  font-weight: 400;
  color: #9aa4b2;
}
.dialog-label.tools-label {
  background: #f6f0ff;
  color: #722ed1;
}
.tools-content {
  max-height: 320px;
  font-family: Consolas, Monaco, monospace;
  font-size: 12px;
  line-height: 1.6;
}
.fail-text {
  color: #cf1322;
  font-weight: 600;
}
.skill-type-tag {
  display: inline-block;
  padding: 0 10px;
  border-radius: 999px;
  font-size: 12px;
  line-height: 22px;
  white-space: nowrap;
  border: 1px solid #d6e8ff;
  background: #eef5ff;
  color: #1677ff;
}
.skill-type-tag.type-skill {
  border-color: #e6dcff;
  background: #f6f0ff;
  color: #722ed1;
}
.skill-type-tag.type-mcp {
  border-color: #c9f1ee;
  background: #eefbfa;
  color: #08979c;
}
.skill-type-tag.type-memory {
  border-color: #d8f0cf;
  background: #f3fcf1;
  color: #389e0d;
}
.skill-type-tag.type-knowledge {
  border-color: #d6e8ff;
  background: #eef5ff;
  color: #1d39c4;
}
.skill-type-tag.type-imagegen {
  border-color: #ffd8e8;
  background: #fff0f6;
  color: #c41d7f;
}
.skill-type-tag.type-preference {
  border-color: #ffe7c2;
  background: #fffaf0;
  color: #d46b08;
}
.skill-type-tag.type-compaction {
  border-color: #e9eef5;
  background: #f8fafc;
  color: #6b7280;
}
.skill-type-tag.type-plan {
  border-color: #ffdfc2;
  background: #fff7e6;
  color: #d46b08;
}
.status-tag {
  display: inline-block;
  padding: 0 10px;
  border-radius: 999px;
  font-size: 12px;
  line-height: 22px;
  white-space: nowrap;
}
.status-success {
  border: 1px solid #d8f0cf;
  background: #f3fcf1;
  color: #389e0d;
}
.status-fail {
  border: 1px solid #ffd5d5;
  background: #fff2f0;
  color: #cf1322;
}
</style>
