<template>
  <div class="token-usage-page">
    <!-- 页面说明 -->
    <a-card class="overview-card" :bordered="false">
      <div class="overview-header">
        <div class="overview-title">
          <span class="title-badge"><CommentOutlined /></span>
          <div class="title-text">
            <span class="title-main">优化建议管理</span>
            <span class="title-desc">查看所有用户提交的优化建议，支持按类别、状态与关键字筛选并处理</span>
          </div>
        </div>
        <div class="overview-actions">
          <span class="update-tip"><ClockCircleOutlined /> 处理状态流转：提交成功 → 处理中 → 已处理</span>
          <a-button @click="loadList">
            <template #icon><ReloadOutlined /></template>
            刷新
          </a-button>
        </div>
      </div>
    </a-card>

    <!-- 全部优化建议 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">全部优化建议</span>
        <span class="card-tip">共 {{ pagination.total }} 条</span>
      </template>
      <div class="filter-bar">
        <a-input-search
          v-model:value="searchKey"
          placeholder="搜索标题 / 内容 / 提交人"
          allow-clear
          style="width: 260px"
          @search="onSearch"
        />
        <a-select
          v-model:value="filters.category"
          :options="FEEDBACK_CATEGORY_OPTIONS"
          placeholder="全部类别"
          allow-clear
          style="width: 160px"
          @change="onSearch"
        />
        <a-select
          v-model:value="filters.status"
          :options="FEEDBACK_STATUS_OPTIONS"
          placeholder="全部状态"
          allow-clear
          style="width: 160px"
          @change="onSearch"
        />
        <a-button @click="resetSearch">
          <template #icon><ReloadOutlined /></template>
          重置
        </a-button>
      </div>
      <a-table
        :columns="columns"
        :data-source="list"
        :loading="loading"
        :pagination="pagination"
        row-key="id"
        size="middle"
        :scroll="{ x: 1320 }"
        @change="handleTableChange"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'createUserName'">
            <span class="app-name">{{ record.createUserName || '-' }}</span>
          </template>
          <template v-else-if="column.key === 'category'">
            <a-tag :color="getFeedbackCategoryColor(record.category)">{{ getFeedbackCategoryLabel(record.category) }}</a-tag>
          </template>
          <template v-else-if="column.key === 'title'">
            <span class="app-name">{{ record.title }}</span>
          </template>
          <template v-else-if="column.key === 'content'">
            <a-tooltip :title="record.content" placement="topLeft">
              <span class="ellipsis-text">{{ record.content }}</span>
            </a-tooltip>
          </template>
          <template v-else-if="column.key === 'files'">
            <span>{{ record.files.length > 0 ? `${record.files.length} 个附件` : '-' }}</span>
          </template>
          <template v-else-if="column.key === 'status'">
            <a-tag :color="getFeedbackStatusColor(record.status)">{{ getFeedbackStatusLabel(record.status) }}</a-tag>
          </template>
          <template v-else-if="column.key === 'createTime'">
            {{ record.createTimeText || '-' }}
          </template>
          <template v-else-if="column.key === 'handleTime'">
            {{ record.handleTimeText || '-' }}
          </template>
          <template v-else-if="column.key === 'action'">
            <a-button type="link" size="small" @click="openHandle(record)">
              <template #icon><EditOutlined /></template>
              查看/处理
            </a-button>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 查看/处理优化建议 -->
    <a-modal
      v-model:open="handleVisible"
      title="优化建议处理"
      :confirm-loading="handleLoading"
      width="700px"
      ok-text="保存处理"
      destroy-on-close
      @ok="handleSave"
    >
      <div v-if="handleTarget" class="handle-body">
        <a-descriptions :column="1" bordered size="small">
          <a-descriptions-item label="提交人">
            {{ handleTarget.createUserName || '-' }}
            <span class="detail-extra">提交时间：{{ handleTarget.createTimeText || '-' }}</span>
          </a-descriptions-item>
          <a-descriptions-item label="反馈类别">
            <a-tag :color="getFeedbackCategoryColor(handleTarget.category)">{{ getFeedbackCategoryLabel(handleTarget.category) }}</a-tag>
          </a-descriptions-item>
          <a-descriptions-item label="标题">{{ handleTarget.title }}</a-descriptions-item>
          <a-descriptions-item label="内容">
            <div class="detail-content">{{ handleTarget.content }}</div>
          </a-descriptions-item>
          <a-descriptions-item v-if="handleTarget.files.length > 0" label="附件">
            <div class="attachment-list">
              <div v-for="file in handleTarget.files" :key="file.id" class="attachment-item">
                <a-image
                  v-if="isImageFile(file.name)"
                  :src="getFeedbackFileUrl(file)"
                  :alt="file.name"
                  :width="120"
                  :height="90"
                  class="attachment-image"
                />
                <video
                  v-else-if="isVideoFile(file.name)"
                  :src="getFeedbackFileUrl(file)"
                  controls
                  class="attachment-video"
                ></video>
                <a v-else :href="getFeedbackFileUrl(file)" target="_blank">{{ file.name }}</a>
                <a-button type="link" size="small" class="attachment-download" @click="downloadFeedbackFile(file)">
                  <template #icon><DownloadOutlined /></template>
                  下载
                </a-button>
              </div>
            </div>
          </a-descriptions-item>
        </a-descriptions>
        <div class="handle-field">
          <div class="handle-label">处理状态</div>
          <a-radio-group v-model:value="handleForm.status">
            <a-radio-button v-for="item in FEEDBACK_STATUS_OPTIONS" :key="item.value" :value="item.value">
              {{ item.label }}
            </a-radio-button>
          </a-radio-group>
        </div>
        <div class="handle-field">
          <div class="handle-label">处理说明</div>
          <a-textarea
            v-model:value="handleForm.handleRemark"
            :rows="4"
            :maxlength="1000"
            show-count
            placeholder="请填写处理说明，用户可在优化建议中查看"
          />
        </div>
      </div>
    </a-modal>
  </div>
</template>

<script setup>
import { ref, reactive, onMounted } from 'vue';
import { message } from 'ant-design-vue';
import {
  ClockCircleOutlined,
  CommentOutlined,
  DownloadOutlined,
  EditOutlined,
  ReloadOutlined,
} from '@ant-design/icons-vue';
import { getFeedbackPage, handleFeedback } from '../../api/feedback';
import {
  FEEDBACK_CATEGORY_OPTIONS,
  FEEDBACK_STATUS_OPTIONS,
  downloadFeedbackFile,
  formatFeedbackTime,
  getFeedbackCategoryColor,
  getFeedbackCategoryLabel,
  getFeedbackFileUrl,
  getFeedbackStatusColor,
  getFeedbackStatusLabel,
  isImageFile,
  isVideoFile,
} from '../../utils/feedback';

// ===== 全部优化建议列表 =====
const list = ref([]);
const loading = ref(false);
const searchKey = ref('');
const filters = reactive({ category: undefined, status: undefined });
const pagination = reactive({
  current: 1,
  pageSize: 10,
  total: 0,
  showSizeChanger: true,
  showQuickJumper: true,
  showTotal: (total) => `共 ${total} 条`,
});

const columns = [
  { title: '提交人', dataIndex: 'createUserName', key: 'createUserName', width: 120, ellipsis: true },
  { title: '类别', dataIndex: 'category', key: 'category', width: 110 },
  { title: '标题', dataIndex: 'title', key: 'title', width: 180, ellipsis: true },
  { title: '内容', dataIndex: 'content', key: 'content', width: 240 },
  { title: '附件', dataIndex: 'files', key: 'files', width: 100 },
  { title: '状态', dataIndex: 'status', key: 'status', width: 100 },
  { title: '提交时间', dataIndex: 'createTime', key: 'createTime', width: 165 },
  { title: '处理时间', dataIndex: 'handleTime', key: 'handleTime', width: 165 },
  { title: '操作', key: 'action', width: 130, fixed: 'right' },
];

const normalizeRecord = (item) => ({
  ...item,
  id: String(item.id),
  category: Number(item.category),
  status: Number(item.status),
  files: (item.files || []).map((f) => ({ ...f, id: String(f.id) })),
  createTimeText: formatFeedbackTime(item.createTime),
  handleTimeText: formatFeedbackTime(item.handleTime),
});

const loadList = async () => {
  loading.value = true;
  try {
    const res = await getFeedbackPage({
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      searchKey: searchKey.value || '',
      category: filters.category ?? null,
      status: filters.status ?? null,
    });
    const data = res?.data || {};
    list.value = (data.data || []).map(normalizeRecord);
    pagination.total = Number(data.total) || 0;
  } catch (error) {
    console.error('获取优化建议列表失败:', error);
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
  filters.category = undefined;
  filters.status = undefined;
  pagination.current = 1;
  loadList();
};

const handleTableChange = (pager) => {
  pagination.current = pager.current;
  pagination.pageSize = pager.pageSize;
  loadList();
};

// ===== 处理优化建议 =====
const handleVisible = ref(false);
const handleLoading = ref(false);
const handleTarget = ref(null);
const handleForm = reactive({ status: 1, handleRemark: '' });

const openHandle = (record) => {
  handleTarget.value = record;
  handleForm.status = record.status;
  handleForm.handleRemark = record.handleRemark || '';
  handleVisible.value = true;
};

const handleSave = async () => {
  if (!handleTarget.value) return;
  handleLoading.value = true;
  try {
    const res = await handleFeedback({
      id: handleTarget.value.id,
      status: handleForm.status,
      handleRemark: handleForm.handleRemark.trim(),
    });
    if (res && res.code !== 200) {
      message.error(res.msg || '保存失败');
      return;
    }
    message.success('处理成功');
    handleVisible.value = false;
    await loadList();
  } catch (error) {
    console.error('处理优化建议失败:', error);
  } finally {
    handleLoading.value = false;
  }
};

onMounted(() => {
  loadList();
});
</script>

<style scoped src="../../css/tokenUsage.css"></style>

<style scoped>
.ellipsis-text {
  display: block;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.detail-extra {
  margin-left: 12px;
  font-size: 12px;
  color: #9aa4b2;
}
.handle-body {
  display: flex;
  flex-direction: column;
  gap: 16px;
}
.handle-body :deep(.ant-descriptions-view) {
  border-radius: 10px;
  overflow: hidden;
  border-color: #eef2f7;
}
.handle-body :deep(.ant-descriptions-item-label) {
  background: #f7f9fc !important;
  color: #6b7280 !important;
  font-size: 12px;
  width: 110px;
}
.detail-content {
  white-space: pre-wrap;
  word-break: break-word;
}
.handle-field {
  display: flex;
  flex-direction: column;
  gap: 10px;
}
.handle-label {
  font-size: 13px;
  font-weight: 600;
  color: #1f2937;
}
.attachment-list {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
}
.attachment-item {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 4px;
}
.attachment-download {
  padding: 0;
  height: auto;
  font-size: 12px;
}
.attachment-image {
  border-radius: 8px;
  overflow: hidden;
  border: 1px solid #eef2f7;
}
.attachment-image :deep(img) {
  object-fit: cover;
}
.attachment-video {
  width: 240px;
  max-height: 180px;
  border-radius: 8px;
  background: #000;
}
</style>
