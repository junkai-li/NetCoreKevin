<template>
  <div class="token-usage-page">
    <!-- 页面说明 -->
    <a-card class="overview-card" :bordered="false">
      <div class="overview-header">
        <div class="overview-title">
          <span class="title-badge"><WalletOutlined /></span>
          <div class="title-text">
            <span class="title-main">当月用户 Token 额度管理</span>
            <span class="title-desc">{{ quotaMonthLabel }} · 每月 1 日自动按角色额度颁发，可在此调整单个用户的当月总额度</span>
          </div>
        </div>
        <div class="overview-actions">
          <span class="update-tip"><ClockCircleOutlined /> 调整后立即生效</span>
          <a-button @click="loadList">
            <template #icon><ReloadOutlined /></template>
            刷新
          </a-button>
        </div>
      </div>
    </a-card>

    <!-- 用户额度列表 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">用户当月额度列表</span>
        <span class="card-tip">{{ quotaMonthLabel }}（额度月份 {{ quotaMonth }}）</span>
      </template>
      <div class="filter-bar">
        <a-input-search
          v-model:value="searchKey"
          placeholder="搜索用户名 / 昵称 / 手机号"
          allow-clear
          style="width: 260px"
          @search="onSearch"
        />
        <a-button @click="resetSearch">
          <template #icon><ReloadOutlined /></template>
          重置
        </a-button>
      </div>
      <a-table
        :columns="columns"
        :data-source="quotaList"
        :loading="loading"
        :pagination="pagination"
        row-key="userId"
        size="middle"
        :scroll="{ x: 1180 }"
        @change="handleTableChange"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'userName'">
            <span class="app-name">{{ record.userName || '-' }}</span>
          </template>
          <template v-else-if="column.key === 'nickName'">
            {{ record.nickName || '-' }}
          </template>
          <template v-else-if="column.key === 'phone'">
            {{ record.phone || '-' }}
          </template>
          <template v-else-if="column.key === 'totalQuota'">
            <a-tooltip :title="formatTokenFull(record.totalQuota)">
              <span class="num-strong">{{ formatTokenShort(record.totalQuota) }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'usedQuota'">
            <a-tooltip :title="formatTokenFull(record.usedQuota)">
              <span>{{ formatTokenShort(record.usedQuota) }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'remainingQuota'">
            <a-tooltip :title="formatTokenFull(record.remainingQuota)">
              <span>{{ formatTokenShort(record.remainingQuota) }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'usageRate'">
            <div class="percent-cell">
              <a-progress
                :percent="record.usageRate"
                size="small"
                :show-info="false"
                :stroke-color="progressStroke(record.usageRate)"
              />
              <span class="percent-text">{{ record.usageRate.toFixed(2) }}%</span>
            </div>
          </template>
          <template v-else-if="column.key === 'isGranted'">
            <a-tag :class="record.isGranted ? '' : 'tag-muted'">{{ record.isGranted ? '已颁发' : '未颁发' }}</a-tag>
          </template>
          <template v-else-if="column.key === 'grantedTime'">
            {{ record.grantedTime || '-' }}
          </template>
          <template v-else-if="column.key === 'action'">
            <a-button type="link" size="small" @click="openAdjust(record)">
              <template #icon><EditOutlined /></template>
              调整额度
            </a-button>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 调整额度弹窗 -->
    <a-modal
      v-model:open="adjustVisible"
      title="调整当月额度"
      :confirm-loading="adjustLoading"
      width="520px"
      ok-text="保存"
      destroy-on-close
      @ok="handleAdjustOk"
    >
      <div v-if="adjustTarget" class="adjust-body">
        <a-descriptions :column="1" bordered size="small">
          <a-descriptions-item label="用户">
            {{ adjustTarget.userName || '-' }}
            <span v-if="adjustTarget.nickName" class="detail-extra">昵称：{{ adjustTarget.nickName }}</span>
          </a-descriptions-item>
          <a-descriptions-item label="额度月份">{{ quotaMonthLabel }}（{{ adjustTarget.quotaMonth }}）</a-descriptions-item>
          <a-descriptions-item label="当月已用">
            <span class="num-strong">{{ formatTokenFull(adjustTarget.usedQuota) }}</span>
          </a-descriptions-item>
          <a-descriptions-item label="当前总额度">
            <span class="num-strong">{{ formatTokenFull(adjustTarget.totalQuota) }}</span>
            <a-tag v-if="!adjustTarget.isGranted" class="detail-extra tag-muted">未颁发 · 按角色/默认额度预估</a-tag>
          </a-descriptions-item>
        </a-descriptions>
        <div class="adjust-field">
          <div class="adjust-label">调整后的当月总额度（Token）</div>
          <a-input-number
            v-model:value="adjustForm.totalQuota"
            :min="0"
            :step="10000000"
            :precision="0"
            style="width: 100%"
            placeholder="请输入当月总额度"
          />
          <div class="adjust-quick">
            <span class="adjust-quick-tip">快捷设置：</span>
            <a-button v-for="preset in quotaPresets" :key="preset" size="small" @click="adjustForm.totalQuota = preset">
              {{ formatTokenShort(preset) }}
            </a-button>
          </div>
          <div class="adjust-preview">
            调整后剩余：<span class="num-strong">{{ formatTokenFull(previewRemaining) }}</span>
            <span class="adjust-preview-sub">（约 {{ formatTokenShort(previewRemaining) }}）</span>
          </div>
        </div>
      </div>
    </a-modal>
  </div>
</template>

<script setup>
import { ref, reactive, computed, onMounted } from 'vue';
import { message } from 'ant-design-vue';
import {
  ClockCircleOutlined,
  EditOutlined,
  ReloadOutlined,
  WalletOutlined,
} from '@ant-design/icons-vue';
import { getCurrentMonthTokenQuotaPage, adjustUserMonthlyTokenQuota } from '../../api/ai/aiTokenQuota';
import { formatTokenFull, formatTokenShort, toNumber } from '../../utils/tokenFormat';

// 当月额度月份（yyyyMM）
const today = new Date();
const quotaMonth = ref(today.getFullYear() * 100 + today.getMonth() + 1);
const quotaMonthLabel = computed(() => {
  const month = String(quotaMonth.value % 100).padStart(2, '0');
  return `${Math.floor(quotaMonth.value / 100)} 年 ${month} 月`;
});

// ===== 用户额度列表 =====
const quotaList = ref([]);
const loading = ref(false);
const searchKey = ref('');
const sortState = ref({ field: '', order: '' });
const pagination = reactive({
  current: 1,
  pageSize: 10,
  total: 0,
  showSizeChanger: true,
  showQuickJumper: true,
  showTotal: (total) => `共 ${total} 位用户`,
});

const columns = computed(() => [
  { title: '用户名', dataIndex: 'userName', key: 'userName', width: 150, ellipsis: true },
  { title: '昵称', dataIndex: 'nickName', key: 'nickName', width: 120, ellipsis: true },
  { title: '手机号', dataIndex: 'phone', key: 'phone', width: 130 },
  {
    title: '当月总额度',
    dataIndex: 'totalQuota',
    key: 'totalQuota',
    width: 130,
    align: 'right',
    sorter: true,
    sortOrder: sortState.value.field === 'totalQuota' ? sortState.value.order || null : null,
  },
  {
    title: '已用额度',
    dataIndex: 'usedQuota',
    key: 'usedQuota',
    width: 130,
    align: 'right',
    sorter: true,
    sortOrder: sortState.value.field === 'usedQuota' ? sortState.value.order || null : null,
  },
  { title: '剩余额度', dataIndex: 'remainingQuota', key: 'remainingQuota', width: 130, align: 'right' },
  { title: '使用进度', dataIndex: 'usageRate', key: 'usageRate', width: 190 },
  { title: '颁发状态', dataIndex: 'isGranted', key: 'isGranted', width: 100, align: 'center' },
  { title: '颁发时间', dataIndex: 'grantedTime', key: 'grantedTime', width: 165 },
  { title: '操作', key: 'action', width: 110, fixed: 'right' },
]);

const progressStroke = (rate) => {
  if (rate >= 90) return { '0%': '#ffb3b3', '100%': '#f5222d' };
  if (rate >= 70) return { '0%': '#ffe0a3', '100%': '#faad14' };
  return { '0%': '#7cb8ff', '100%': '#1677ff' };
};

const loadList = async () => {
  loading.value = true;
  try {
    const res = await getCurrentMonthTokenQuotaPage({
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      searchKey: searchKey.value || '',
      sortField: sortState.value.field || null,
      sortOrder: sortState.value.order || null,
    });
    const data = res?.data || {};
    quotaList.value = (data.data || []).map((item) => {
      const total = toNumber(item.totalQuota);
      const used = toNumber(item.usedQuota);
      const usageRate = total > 0 ? Math.min(100, (used / total) * 100) : (used > 0 ? 100 : 0);
      return {
        ...item,
        userId: String(item.userId),
        quotaMonth: toNumber(item.quotaMonth) || quotaMonth.value,
        totalQuota: total,
        usedQuota: used,
        remainingQuota: Math.max(0, toNumber(item.remainingQuota)),
        usageRate,
        isGranted: !!item.isGranted,
        grantedTime: item.grantedTime ? String(item.grantedTime).replace('T', ' ').slice(0, 19) : '',
      };
    });
    pagination.total = toNumber(data.total);
    if (quotaList.value.length > 0) {
      quotaMonth.value = quotaList.value[0].quotaMonth;
    }
  } catch (error) {
    console.error('获取当月用户Token额度列表失败:', error);
  } finally {
    loading.value = false;
  }
};

const onSearch = () => {
  pagination.current = 1;
  loadList();
};

const resetSearch = () => {
  searchKey.value = '';
  sortState.value = { field: '', order: '' };
  pagination.current = 1;
  loadList();
};

const handleTableChange = (pager, filters, sorter) => {
  sortState.value = {
    field: sorter?.order ? sorter.field : '',
    order: sorter?.order || '',
  };
  pagination.current = pager.current;
  pagination.pageSize = pager.pageSize;
  loadList();
};

// ===== 调整额度 =====
const adjustVisible = ref(false);
const adjustLoading = ref(false);
const adjustTarget = ref(null);
const adjustForm = reactive({ totalQuota: 0 });
const quotaPresets = [100000000, 200000000, 500000000, 1000000000];

const previewRemaining = computed(() => {
  const used = toNumber(adjustTarget.value?.usedQuota);
  return Math.max(0, toNumber(adjustForm.totalQuota) - used);
});

const openAdjust = (record) => {
  adjustTarget.value = record;
  adjustForm.totalQuota = record.totalQuota;
  adjustVisible.value = true;
};

const handleAdjustOk = async () => {
  if (!adjustTarget.value) return;
  if (adjustForm.totalQuota === null || adjustForm.totalQuota === undefined || adjustForm.totalQuota === '') {
    message.error('请输入调整后的当月总额度');
    return;
  }
  const totalQuota = toNumber(adjustForm.totalQuota);
  if (totalQuota < adjustTarget.value.usedQuota) {
    message.error(`调整后的额度不能小于当月已用额度（${formatTokenFull(adjustTarget.value.usedQuota)}）`);
    return;
  }
  adjustLoading.value = true;
  try {
    // userId 保持字符串传输，避免雪花 Id 超出 JS 安全整数范围丢精度（后端 LongConverter 支持字符串转 long）
    const res = await adjustUserMonthlyTokenQuota({
      userId: adjustTarget.value.userId,
      totalQuota,
    });
    if (res && res.code === 200) {
      message.success('额度调整成功');
      adjustVisible.value = false;
      await loadList();
    } else {
      message.error(res?.msg || '额度调整失败');
    }
  } catch (error) {
    console.error('调整用户额度失败:', error);
  } finally {
    adjustLoading.value = false;
  }
};

onMounted(() => {
  loadList();
});
</script>

<style scoped src="../../css/tokenUsage.css"></style>

<style scoped>
.tag-muted {
  border-color: #e5e7eb !important;
  background: #f3f4f6 !important;
  color: #6b7280 !important;
}
.adjust-body {
  display: flex;
  flex-direction: column;
  gap: 16px;
}
.adjust-body :deep(.ant-descriptions-view) {
  border-radius: 10px;
  overflow: hidden;
  border-color: #eef2f7;
}
.adjust-body :deep(.ant-descriptions-item-label) {
  background: #f7f9fc !important;
  color: #6b7280 !important;
  font-size: 12px;
  width: 110px;
}
.adjust-field {
  display: flex;
  flex-direction: column;
  gap: 10px;
}
.adjust-label {
  font-size: 13px;
  font-weight: 600;
  color: #1f2937;
}
.adjust-quick {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
}
.adjust-quick-tip {
  font-size: 12px;
  color: #9aa4b2;
}
.adjust-preview {
  font-size: 13px;
  color: #374151;
}
.adjust-preview-sub {
  color: #9aa4b2;
  font-size: 12px;
  margin-left: 4px;
}
</style>
