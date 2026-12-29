<template>
  <div class="management-container">
    <a-card class="management-card">
      <template #title>
        <div class="card-header">
          <div class="header-title">
            <RobotOutlined class="title-icon" />
            <span>智能体管理</span>
          </div>
          <div class="header-actions">
            <a-button type="primary" class="add-button" @click="showAddAgentModal">
              <template #icon>
                <PlusOutlined />
              </template>
              添加智能体
            </a-button>
          </div>
        </div>
      </template>

      <div class="cards-container">
        <div class="filter-bar">
          <a-input-search
            v-model:value="searchKeyword"
            class="filter-field filter-w-lg"
            placeholder="搜索智能体..."
            allow-clear
            @search="onSearch"
          />
          <a-input
            v-model:value="filterType"
            placeholder="类型"
            class="filter-field filter-w-xs"
            allow-clear
            @press-enter="onFilterChange"
          />
          <a-select
            v-model:value="filterModelId"
            placeholder="模型"
            allow-clear
            show-search
            option-filter-prop="label"
            :options="modelOptions"
            class="filter-field filter-w-md"
            @change="onFilterChange"
          />
          <a-input
            v-model:value="filterCreateUser"
            placeholder="创建人"
            class="filter-field filter-w-xs"
            allow-clear
            @press-enter="onFilterChange"
          />
          <a-range-picker
            v-model:value="filterCreateTime"
            value-format="YYYY-MM-DD"
            :placeholder="['开始日期', '结束日期']"
            class="filter-field filter-range"
            @change="onFilterChange"
          />
          <div class="filter-actions">
            <a-button type="primary" @click="onFilterChange">
              <template #icon>
                <SearchOutlined />
              </template>
              查询
            </a-button>
            <a-button @click="resetSearch">
              <template #icon>
                <ReloadOutlined />
              </template>
              重置
            </a-button>
          </div>
        </div>
        <div class="octop-card-grid">
          <div class="octop-card" v-for="agent in agentList" :key="agent.id">
            <div class="octop-card-accent"></div>
            <div class="octop-card-header">
              <div class="octop-card-icon">
                <RobotOutlined />
              </div>
              <div class="octop-card-title-block">
                <div class="octop-card-name">{{ agent.name }}</div>
                <div class="octop-card-meta">
                  <span class="octop-card-pill" v-if="agent.type">{{ agent.type }}</span>
                </div>
              </div>
              <div class="octop-card-tools">
                <a-dropdown>
                  <a class="ant-dropdown-link" @click.prevent>
                    <EllipsisOutlined />
                  </a>
                  <template #overlay>
                    <a-menu>
                      <a-menu-item @click="showEditAgentModal(agent)">
                        <edit-outlined /> 编辑
                      </a-menu-item>
                      <a-menu-item @click="showDeleteConfirm(agent)">
                        <delete-outlined /> 删除
                      </a-menu-item>
                    </a-menu>
                  </template>
                </a-dropdown>
              </div>
            </div>
            <div class="octop-card-body" @click="showEditAgentModal(agent)">
              <div class="octop-card-desc">{{ agent.describe }}</div>
              <div class="octop-card-rows">
                <div class="octop-card-row">
                  <span class="octop-card-row-label">温度</span>
                  <div class="progress-wrapper">
                    <a-progress
                      :percent="agent.temperature"
                      :format="percent => `${percent}°`"
                      size="small"
                      :stroke-color="getTemperatureColor(agent.temperature)"
                    />
                  </div>
                </div>
                <div class="octop-card-row">
                  <span class="octop-card-row-label">相似度</span>
                  <div class="progress-wrapper">
                    <a-progress
                      :percent="agent.relevance"
                      :format="percent => `${percent}%`"
                      size="small"
                      :stroke-color="getRelevanceColor(agent.relevance)"
                    />
                  </div>
                </div>
              </div>
            </div>
            <div class="octop-card-footer" v-if="agent.createUser || agent.updateUser">
              <span v-if="agent.createUser">创建人 {{ agent.createUser }}</span>
              <span v-if="agent.updateUser">更新人 {{ agent.updateUser }}</span>
            </div>
          </div>
        </div>
        
        <a-empty v-if="agentList.length === 0" description="暂无智能体数据" />
        
        <div class="pagination-container" v-if="agentList.length > 0">
          <a-pagination
            v-model:current="pagination.current"
            v-model:page-size="pagination.pageSize"
            :total="pagination.total"
            show-size-changer
            :page-size-options="['8', '10', '20', '50', '100']"
            show-quick-jumper
            :show-total="(total) => `共 ${total} 条记录`"
            @change="handlePageChange"
          />
        </div>
      </div>
    </a-card>

    <!-- 添加/编辑智能体模态框 -->
    <AgentAddEdit 
      :open="agentModalVisible"
      :modal-type="agentModalType"
      :agent-data="currentAgent"
      @ok="handleAgentModalOk"
      @cancel="handleAgentModalCancel"
      ref="agentAddEditRef"
    />
  </div>
</template>

<script setup> 
import '../../css/CardTable.css';
import '../../css/management.css';
import { ref, reactive, onMounted } from 'vue';
import { 
  RobotOutlined,
  PlusOutlined,
  EditOutlined,
  DeleteOutlined,
  EllipsisOutlined,
  SearchOutlined,
  ReloadOutlined
} from '@ant-design/icons-vue';
import { message, Modal } from 'ant-design-vue';
import {
  getAIAppsPageData,
  addEditAIApp,
  deleteAIApp,
  getAIAppsDetails,
  NewInitialization
} from '@/api/ai/aiapps';
import { getAIModelsALLList } from '@/api/ai/aiModels';
import AgentAddEdit from '@/components/ai/AgentAddEdit.vue';

// 智能体数据
const agentList = ref([]);

// 分页配置
const pagination = reactive({
  current: 1,
  pageSize: 8,
  total: 0
});

// 模态框状态
const agentModalVisible = ref(false);
const agentModalType = ref('add'); // 'add' 或 'edit'
const confirmLoading = ref(false);

// 当前编辑的智能体
const currentAgent = ref(null);

// 搜索关键字
const searchKeyword = ref('');

// 筛选条件
const filterType = ref('');
const filterModelId = ref(undefined);
const filterCreateUser = ref('');
const filterCreateTime = ref([]);
const modelOptions = ref([]);

// 加载会话模型下拉选项
const loadModelOptions = async () => {
  try {
    const response = await getAIModelsALLList(1);
    if (response && response.code === 200 && response.data) {
      modelOptions.value = response.data.map(model => ({
        value: model.id,
        label: model.modelDescription
      }));
    }
  } catch (error) {
    console.error('加载模型列表失败:', error);
  }
};

// 获取温度颜色
const getTemperatureColor = (temp) => {
  if (temp < 30) return '#667eea';
  if (temp < 70) return '#764ba2';
  return '#f5222d';
};
 
  
// 获取相似度颜色
const getRelevanceColor = (relevance) => {
  if (relevance < 30) return '#f5222d';
  if (relevance < 70) return '#764ba2';
  return '#52c41a';
};

// 搜索处理
const onSearch = (value) => {
  searchKeyword.value = value;
  pagination.current = 1;
  loadAgentData();
};

// 筛选条件变化
const onFilterChange = () => {
  pagination.current = 1;
  loadAgentData();
};

// 重置筛选
const resetSearch = () => {
  searchKeyword.value = '';
  filterType.value = '';
  filterModelId.value = undefined;
  filterCreateUser.value = '';
  filterCreateTime.value = [];
  pagination.current = 1;
  loadAgentData();
};

// 加载智能体数据
const loadAgentData = async () => {
  try {
    const params = {
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      searchKey: searchKeyword.value,
      Parameter: '',
      type: filterType.value || null,
      chatModelID: filterModelId.value || null,
      createUser: filterCreateUser.value || null,
      StartTime: filterCreateTime.value?.[0] || null,
      EndTime: filterCreateTime.value?.[1] || null
    };

    const response = await getAIAppsPageData(params);
    if (response && response.code === 200 && response.data.data) {
      agentList.value = response.data.data.map(item => ({
        ...item,
        key: item.id
      }));
      pagination.total = response.data.total;
    }
  } catch (error) {
    console.error('加载智能体数据失败:', error);
    message.error('加载智能体数据失败: ' + (error.message || '未知错误'));
  }
};

// 显示添加智能体模态框
const showAddAgentModal =async () => {
  agentModalType.value = 'add';
  currentAgent.value = {};
    try {
    const response =  await NewInitialization();
    if (response && response.code === 200) {
      currentAgent.value.id = response.data.id;
       currentAgent.value.skills = response.data.skills;
       currentAgent.value.tools = response.data.tools;
       currentAgent.value.isHttpLog = response.data.isHttpLog;
       currentAgent.value.maxRetries = response.data.maxRetries;
       currentAgent.value.networkTimeout = response.data.networkTimeout;
    }
  } catch (error) {
    console.error('获取智能体详情失败:', error);
    message.error('获取智能体详情失败');
  }
  agentModalVisible.value = true;
};

// 显示编辑智能体模态框
const showEditAgentModal = async (record) => {
  agentModalType.value = 'edit';
  try {
    const response = await getAIAppsDetails(record.id);
    if (response && response.code === 200) {
      currentAgent.value = response.data;
    }
  } catch (error) {
    console.error('获取智能体详情失败:', error);
    message.error('获取智能体详情失败');
  }
  agentModalVisible.value = true;
};

// 删除智能体确认
const showDeleteConfirm = (record) => {
  Modal.confirm({
    title: '确认删除',
    content: `确定要删除智能体"${record.name}"吗？`,
    okText: '确认',
    cancelText: '取消',
    onOk: () => handleDelete(record.id, record.name)
  });
};

// 删除智能体
const handleDelete = async (id, name) => {
  try {
    await deleteAIApp(id);
    message.success(`智能体"${name}"删除成功`);
    loadAgentData(); // 重新加载数据
  } catch (error) {
    console.error('删除智能体失败:', error);
    message.error('删除智能体失败: ' + (error.message || '未知错误'));
  }
};

// 分页变化处理
const handlePageChange = (page, pageSize) => {
  pagination.current = page;
  pagination.pageSize = pageSize;
  loadAgentData();
};
 
// 智能体模态框确认
const handleAgentModalOk = async (params) => {
  confirmLoading.value = true;
  try { 
    await addEditAIApp(params);
    
    message.success(agentModalType.value === 'edit' ? '智能体信息更新成功' : '智能体信息添加成功');
    
    agentModalVisible.value = false;
    loadAgentData(); // 重新加载数据
  } catch (error) {
    console.error('保存智能体失败:', error);
    message.error('保存智能体失败: ' + (error.message || '未知错误'));
  } finally {
    confirmLoading.value = false;
  }
};

// 智能体模态框取消
const handleAgentModalCancel = () => {
  agentModalVisible.value = false;
};

// 引用子组件实例
const agentAddEditRef = ref();

// 组件挂载时的初始化
onMounted(() => {
  console.log('智能体管理页面已加载');
  loadModelOptions();
  loadAgentData();
});
</script>

<style scoped>
:deep(.header-actions) {
  flex-wrap: wrap;
  gap: 8px;
}
</style>