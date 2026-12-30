<template>
  <a-table 
    :columns="filteredColumns" 
    :data-source="dataSource" 
    :pagination="pagination" 
    :loading="loading"
    :row-key="(record) => record.id"
    :row-class-name="(record) => (record.id === highlightId ? 'row-focus' : '')"
    @change="handleTableChange"
    class="my-table"
  >
    <template #bodyCell="{ column, record }">
      <template v-if="column.dataIndex === 'title'">
        <span :class="{ 'unread': !record.isRead }">{{ record.title }}</span>
      </template>
      
      <template v-else-if="column.dataIndex === 'sendUserName'">
        {{ record.sendUserName }}
      </template>

      <template v-else-if="column.dataIndex === 'appName'">
        {{ record.appName || '-' }}
      </template>
      
      <template v-else-if="column.dataIndex === 'createUser'">
        {{ record.createUser }}
      </template>

      <template v-else-if="column.dataIndex === 'isRead'">
        <a-tag :color="record.isRead ? 'green' : 'red'">{{ record.isRead ? '已读' : '未读' }}</a-tag>
      </template>
      
      <template v-else-if="column.dataIndex === 'createTime'">
        {{ record.createTime ? formatDate(record.createTime) : '' }}
      </template>
      
      <template v-else-if="column.dataIndex === 'action'">
        <div class="action-buttons">
          <a-button type="link" size="small" @click="showDetail(record)">
            <template #icon>
              <EyeOutlined />
            </template>
            查看
          </a-button>
          <!-- 关联了隐藏对话的消息（如 AI 任务执行结果）：跳"我的对话"只读展示全过程 -->
          <a-button
            v-if="record.associatedTable === 'TAIChats' && record.associatedId"
            type="link"
            size="small"
            @click="goChatDetail(record)"
          >
            <template #icon>
              <CommentOutlined />
            </template>
            查看对话
          </a-button>
        </div>
      </template>
    </template>
  </a-table>
</template>

<script setup>
import { defineProps, defineEmits, computed } from 'vue'
import { useRouter } from 'vue-router'
import { EyeOutlined, CommentOutlined } from '@ant-design/icons-vue'
import { readMessage } from '@/api/message'

const router = useRouter()

// 定义组件属性
const props = defineProps({
  dataSource: {
    type: Array,
    required: true
  },
  loading: {
    type: Boolean,
    default: false
  },
  pagination: {
    type: Object,
    required: true
  },
  messageType: {
    type: String,
    default: 'private-system' // private-system, private-user, announcement, system
  },
  // 从"查看对话"返回时需高亮定位的消息ID
  highlightId: {
    type: String,
    default: ''
  }
})

// 定义事件
const emit = defineEmits(['change', 'show-detail'])

// 所有可能的列定义
const allColumns = [
  {
    title: '标题',
    dataIndex: 'title',
    key: 'title'
  },
  {
    title: '发送人',
    dataIndex: 'sendUserName',
    key: 'sendUserName'
  },
  {
    title: '智能体',
    dataIndex: 'appName',
    key: 'appName'
  },
  {
    title: '发布人',
    dataIndex: 'createUser',
    key: 'createUser'
  },
  {
    title: '状态',
    dataIndex: 'isRead',
    key: 'isRead',
    width: '90px'
  },
  {
    title: '时间',
    dataIndex: 'createTime',
    key: 'createTime'
  },
  {
    title: '操作',
    dataIndex: 'action',
    key: 'action',
    width: '170px'
  }
]

// 根据消息类型过滤列
const filteredColumns = computed(() => {
  switch (props.messageType) {
    case 'private-system':
    case 'private-user':
      // 私信类型显示发送人
      return allColumns.filter(col => col.dataIndex !== 'createUser')
    case 'announcement':
    case 'system':
      // 公告和系统消息显示发布人
      return allColumns.filter(col => col.dataIndex !== 'sendUserName')
    case 'ai-user':
      // AI消息显示来源智能体
      return allColumns.filter(col => ['title', 'appName', 'isRead', 'createTime', 'action'].includes(col.dataIndex))
    default:
      return allColumns
  }
})

// 处理表格分页变化
const handleTableChange = (pager) => {
  emit('change', pager)
}

// 显示详情
const showDetail = (record) => {
  emit('show-detail', record)
}

// 消息类型对应"我的消息"页签 key，返回时用于恢复原页签
const messageTypeTabMap = {
  'private-system': '1',
  'private-user': '2',
  'announcement': '3',
  'system': '4',
  'ai-user': '6',
}

// 跳转到"我的对话"只读展示关联对话（AI 任务隐藏对话）
const goChatDetail = (record) => {
  // 查看对话同时将未读消息标记为已读
  if (!record.isRead) {
    readMessage(record.id).then((res) => {
      if (res?.code === 200) {
        record.isRead = true
      }
    })
  }
  // 携带来源页签、分页与消息ID，返回"我的消息"时恢复现场并定位该消息
  router.push({
    name: 'MyAIChat',
    query: {
      chatId: String(record.associatedId),
      readonly: '1',
      from: 'message',
      tab: messageTypeTabMap[props.messageType] || '1',
      page: String(props.pagination?.current || 1),
      pageSize: String(props.pagination?.pageSize || 10),
      focusId: String(record.id),
    },
  })
}

// 格式化日期
const formatDate = (dateString) => {
  if (!dateString) return "";
  const date = new Date(dateString);
  return date.toLocaleString("zh-CN");
}
</script>

<style scoped>
.action-buttons {
  display: flex;
  gap: 8px;
}

.unread {
  font-weight: bold;
}

.action-buttons :deep(.ant-btn-link) {
  color: var(--accent);
  padding: 0;
}

.action-buttons :deep(.ant-btn-link:hover) {
  color: var(--accent-hover);
}

/* 从"查看对话"返回时高亮定位的消息行（特异性需高于 enterprise-surface.css 的 .my-table td 白底 !important） */
:deep(.ant-table-tbody > tr.row-focus > td.ant-table-cell) {
  background: var(--fn-color-brand-light, #fde8ec) !important;
}
</style>