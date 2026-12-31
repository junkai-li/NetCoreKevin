<template>
  <div class="token-usage-page">
    <!-- 页面说明 -->
    <a-card class="overview-card" :bordered="false">
      <div class="overview-header">
        <div class="overview-title">
          <span class="title-badge"><CommentOutlined /></span>
          <div class="title-text">
            <span class="title-main">优化建议</span>
            <span class="title-desc">提交功能建议、优化意见或投诉，支持上传截图和视频，处理进展可在此查看</span>
          </div>
        </div>
        <div class="overview-actions">
          <a-button type="primary" @click="openCreate">
            <template #icon><PlusOutlined /></template>
            提交优化建议
          </a-button>
          <a-button @click="loadList">
            <template #icon><ReloadOutlined /></template>
            刷新
          </a-button>
        </div>
      </div>
    </a-card>

    <!-- 我的提交记录 -->
    <a-card class="section-card" :bordered="false">
      <template #title>
        <span class="card-title">我的提交记录</span>
        <span class="card-tip">共 {{ pagination.total }} 条</span>
      </template>
      <div class="filter-bar">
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
        :scroll="{ x: 1100 }"
        @change="handleTableChange"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'category'">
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
          <template v-else-if="column.key === 'handleRemark'">
            <a-tooltip v-if="record.handleRemark" :title="record.handleRemark" placement="topLeft">
              <span class="ellipsis-text">{{ record.handleRemark }}</span>
            </a-tooltip>
            <span v-else>-</span>
          </template>
          <template v-else-if="column.key === 'action'">
            <a-button type="link" size="small" @click="openDetail(record)">查看</a-button>
            <a-popconfirm
              v-if="record.status === 1"
              title="确定删除这条优化建议吗？"
              ok-text="删除"
              cancel-text="取消"
              @confirm="handleDelete(record)"
            >
              <a-button type="link" size="small" danger>删除</a-button>
            </a-popconfirm>
          </template>
        </template>
      </a-table>
    </a-card>

    <!-- 提交优化建议 -->
    <a-modal
      v-model:open="createVisible"
      title="提交优化建议"
      :confirm-loading="createLoading"
      width="640px"
      ok-text="提交"
      destroy-on-close
      @ok="handleCreateOk"
    >
      <a-form layout="vertical">
        <a-form-item label="反馈类别" required>
          <a-select
            v-model:value="createForm.category"
            :options="FEEDBACK_CATEGORY_OPTIONS"
            placeholder="请选择反馈类别"
          />
        </a-form-item>
        <a-form-item label="标题" required>
          <a-input
            v-model:value="createForm.title"
            :maxlength="100"
            placeholder="请简要概括问题或建议"
          />
        </a-form-item>
        <a-form-item label="内容" required>
          <a-textarea
            v-model:value="createForm.content"
            :rows="5"
            :maxlength="2000"
            show-count
            placeholder="请详细描述您的建议、问题或投诉内容"
          />
        </a-form-item>
        <a-form-item label="截图/视频">
          <FileUpload
            v-if="createVisible && createForm.id"
            :key="createForm.id"
            business="Feedback"
            :key-value="createForm.id"
            sign="FeedbackFiles"
            :multiple="true"
            :max-count="3"
            :accept="'.jpg,.jpeg,.png,.gif,.bmp,.webp,.mp4,.webm,.ogg,.mov,.m4v'"
            :enable-preview="false"
            upload-button-text="上传截图或视频"
            @upload-success="onFileUploadSuccess"
          />
          <div class="upload-tip">支持图片（jpg/png/gif/webp 等）与视频（mp4/webm/mov 等），最多 3 个附件</div>
        </a-form-item>
      </a-form>
    </a-modal>

    <!-- 优化建议详情 -->
    <a-modal
      v-model:open="detailVisible"
      title="优化建议详情"
      width="680px"
      :footer="null"
    >
      <div v-if="detailRecord" class="detail-body">
        <a-descriptions :column="1" bordered size="small">
          <a-descriptions-item label="反馈类别">
            <a-tag :color="getFeedbackCategoryColor(detailRecord.category)">{{ getFeedbackCategoryLabel(detailRecord.category) }}</a-tag>
          </a-descriptions-item>
          <a-descriptions-item label="标题">{{ detailRecord.title }}</a-descriptions-item>
          <a-descriptions-item label="处理状态">
            <a-tag :color="getFeedbackStatusColor(detailRecord.status)">{{ getFeedbackStatusLabel(detailRecord.status) }}</a-tag>
          </a-descriptions-item>
          <a-descriptions-item label="提交时间">{{ detailRecord.createTimeText || '-' }}</a-descriptions-item>
          <a-descriptions-item label="内容">
            <div class="detail-content">{{ detailRecord.content }}</div>
          </a-descriptions-item>
          <a-descriptions-item label="管理员处理">
            <template v-if="detailRecord.handleRemark || detailRecord.handleTimeText">
              <div class="detail-content">{{ detailRecord.handleRemark || '无处理说明' }}</div>
              <div v-if="detailRecord.handleTimeText" class="detail-handle-time">处理时间：{{ detailRecord.handleTimeText }}</div>
            </template>
            <span v-else class="detail-empty">暂未处理</span>
          </a-descriptions-item>
          <a-descriptions-item v-if="detailRecord.files.length > 0" label="附件">
            <div class="attachment-list">
              <div v-for="file in detailRecord.files" :key="file.id" class="attachment-item">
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
      </div>
    </a-modal>
  </div>
</template>

<script setup>
import { ref, reactive, onMounted } from 'vue';
import { message } from 'ant-design-vue';
import {
  CommentOutlined,
  DownloadOutlined,
  PlusOutlined,
  ReloadOutlined,
} from '@ant-design/icons-vue';
import FileUpload from '../../components/FileUpload.vue';
import { GetSnowflakeId } from '../../api/baseapi';
import { addFeedback, deleteFeedback, getMyFeedbackPage } from '../../api/feedback';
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

// ===== 优化建议列表 =====
const list = ref([]);
const loading = ref(false);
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
  { title: '类别', dataIndex: 'category', key: 'category', width: 110 },
  { title: '标题', dataIndex: 'title', key: 'title', width: 180, ellipsis: true },
  { title: '内容', dataIndex: 'content', key: 'content', width: 260 },
  { title: '附件', dataIndex: 'files', key: 'files', width: 100 },
  { title: '状态', dataIndex: 'status', key: 'status', width: 100 },
  { title: '提交时间', dataIndex: 'createTime', key: 'createTime', width: 165 },
  { title: '处理反馈', dataIndex: 'handleRemark', key: 'handleRemark', width: 220 },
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
    const res = await getMyFeedbackPage({
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      category: filters.category ?? null,
      status: filters.status ?? null,
    });
    const data = res?.data || {};
    list.value = (data.data || []).map(normalizeRecord);
    pagination.total = Number(data.total) || 0;
  } catch (error) {
    console.error('获取优化建议失败:', error);
  } finally {
    loading.value = false;
  }
};

const onSearch = () => {
  pagination.current = 1;
  loadList();
};

const resetSearch = () => {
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

// ===== 提交优化建议 =====
const createVisible = ref(false);
const createLoading = ref(false);
const createForm = reactive({ id: '', category: undefined, title: '', content: '' });

const openCreate = async () => {
  createForm.id = '';
  createForm.category = undefined;
  createForm.title = '';
  createForm.content = '';
  createVisible.value = true;
  try {
    // 预生成雪花Id，用于附件上传时绑定业务记录
    const res = await GetSnowflakeId();
    createForm.id = String(res?.data ?? '');
  } catch (error) {
    console.error('获取雪花Id失败:', error);
    message.error('附件上传准备失败，请关闭后重试');
  }
};

const onFileUploadSuccess = () => {
  message.success('附件上传成功');
};

const handleCreateOk = async () => {
  if (!createForm.category) {
    message.warning('请选择反馈类别');
    return;
  }
  if (!createForm.title.trim()) {
    message.warning('请填写标题');
    return;
  }
  if (!createForm.content.trim()) {
    message.warning('请填写内容');
    return;
  }
  createLoading.value = true;
  try {
    const res = await addFeedback({
      id: createForm.id || '0',
      category: createForm.category,
      title: createForm.title.trim(),
      content: createForm.content.trim(),
    });
    if (res && res.code !== 200) {
      message.error(res.msg || '提交失败');
      return;
    }
    message.success('提交成功');
    createVisible.value = false;
    pagination.current = 1;
    await loadList();
  } catch (error) {
    console.error('提交优化建议失败:', error);
  } finally {
    createLoading.value = false;
  }
};

// ===== 删除优化建议 =====
const handleDelete = async (record) => {
  try {
    const res = await deleteFeedback(record.id);
    if (res && res.code !== 200) {
      message.error(res.msg || '删除失败');
      return;
    }
    message.success('删除成功');
    if (list.value.length === 1 && pagination.current > 1) {
      pagination.current -= 1;
    }
    await loadList();
  } catch (error) {
    console.error('删除优化建议失败:', error);
  }
};

// ===== 详情 =====
const detailVisible = ref(false);
const detailRecord = ref(null);

const openDetail = (record) => {
  detailRecord.value = record;
  detailVisible.value = true;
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
.upload-tip {
  margin-top: 6px;
  font-size: 12px;
  color: #9aa4b2;
}
.detail-body :deep(.ant-descriptions-view) {
  border-radius: 10px;
  overflow: hidden;
  border-color: #eef2f7;
}
.detail-body :deep(.ant-descriptions-item-label) {
  background: #f7f9fc !important;
  color: #6b7280 !important;
  font-size: 12px;
  width: 110px;
}
.detail-content {
  white-space: pre-wrap;
  word-break: break-word;
}
.detail-handle-time {
  margin-top: 6px;
  font-size: 12px;
  color: #9aa4b2;
}
.detail-empty {
  color: #9aa4b2;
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
