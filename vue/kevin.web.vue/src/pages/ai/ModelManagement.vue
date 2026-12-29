<template>
  <div class="management-container">
    <a-card class="management-card">
      <template #title>
        <div class="card-header">
          <div class="header-title">
            <DatabaseOutlined class="title-icon" />
            <span>模型配置管理</span>
          </div>
          <div class="header-actions">
            <a-button type="primary" class="add-button" @click="showAddModelModal">
              <template #icon>
                <PlusOutlined />
              </template>
              添加模型
            </a-button>
          </div>
        </div>
      </template>

      <div class="cards-container">
        <div class="filter-bar">
          <a-input-search
            v-model:value="searchKeyword"
            class="filter-field filter-w-lg"
            placeholder="搜索模型..."
            allow-clear
            @search="onSearch"
          />
          <a-select
            v-model:value="filterModelType"
            :options="modelTypeOptions"
            placeholder="模型类型"
            allow-clear
            class="filter-field filter-w-sm"
            @change="onFilterChange"
          />
          <a-select
            v-model:value="filterAiType"
            :options="aiTypeOptions"
            placeholder="AI类型"
            allow-clear
            class="filter-field filter-w-sm"
            @change="onFilterChange"
          />
          <a-input
            v-model:value="filterCreateUser"
            placeholder="创建人"
            class="filter-field filter-w-xs"
            allow-clear
            @press-enter="onFilterChange"
          />
          <div class="filter-actions">
            <a-button type="primary" @click="onFilterChange">
              <template #icon>
                <SearchOutlined />
              </template>
              查询
            </a-button>
            <a-button @click="resetFilter">
              <template #icon>
                <ReloadOutlined />
              </template>
              重置
            </a-button>
          </div>
        </div>
        <div class="octop-card-grid">
          <div class="octop-card" v-for="model in modelList" :key="model.id">
            <div class="octop-card-accent"></div>
            <div class="octop-card-header">
              <div class="octop-card-icon">
                <DatabaseOutlined />
              </div>
              <div class="octop-card-title-block">
                <div class="octop-card-name">{{ model.modelName }}</div>
                <div class="octop-card-meta">
                  <span class="octop-card-pill">{{ getModelTypeName(model.aiModelType) }}</span>
                  <span class="octop-card-pill">{{ getAITypeName(model.aiType) }}</span>
                </div>
              </div>
              <div class="octop-card-tools">
                <a-dropdown>
                  <a class="ant-dropdown-link" @click.prevent>
                    <EllipsisOutlined />
                  </a>
                  <template #overlay>
                    <a-menu>
                      <a-menu-item @click="showEditModelModal(model)">
                        <edit-outlined /> 编辑
                      </a-menu-item>
                      <a-menu-item @click="showDeleteConfirm(model)">
                        <delete-outlined /> 删除
                      </a-menu-item>
                    </a-menu>
                  </template>
                </a-dropdown>
              </div>
            </div>
            <div class="octop-card-body" @click="showEditModelModal(model)">
              <div class="octop-card-desc">{{ model.modelDescription }}</div>
              <div class="octop-card-rows">
                <div class="octop-card-row">
                  <span class="octop-card-row-label">地址</span>
                  <span class="octop-card-code">{{ model.endPoint }}</span>
                </div>
                <div class="octop-card-row" v-if="model.aiModelType === 2">
                  <span class="octop-card-row-label">矢量精度</span>
                  <span class="octop-card-row-value">{{ model.embeddingValueSize }}</span>
                </div>
                <div class="octop-card-row" v-if="model.aiModelType === 1">
                  <span class="octop-card-row-label">单价(元/百万)</span>
                  <span class="octop-card-row-value">入 {{ formatPrice(model.inputPricePerMillion) }} / 出 {{ formatPrice(model.outputPricePerMillion) }}</span>
                </div>
              </div>
            </div>
            <div class="octop-card-footer" v-if="model.createUser || model.updateUser">
              <span v-if="model.createUser">创建人 {{ model.createUser }}</span>
              <span v-if="model.updateUser">更新人 {{ model.updateUser }}</span>
            </div>
          </div>
        </div>
        
        <a-empty v-if="modelList.length === 0" description="暂无模型配置数据" />
        
        <div class="pagination-container" v-if="modelList.length > 0">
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

    <!-- 添加/编辑模型配置模态框 -->
    <a-modal 
      v-model:open="modelModalVisible" 
      :title="modelModalTitle" 
      @ok="handleModelModalOk" 
      @cancel="handleModelModalCancel"
      :confirm-loading="confirmLoading"
      width="600px"
    >
      <a-form :model="modelForm" :label-col="{ span: 6 }" :wrapper-col="{ span: 18 }"> 
       <a-form-item label="模型类型" v-bind="validateInfos.aiModelType">
              <a-select v-model:value="modelForm.aiModelType" placeholder="请选择模型类型">
                <a-select-option :value="1">Chat</a-select-option>
                <a-select-option :value="2">Embedding</a-select-option>
                <a-select-option :value="4">Rerank</a-select-option>
                <a-select-option :value="8">ImageGeneration</a-select-option>
                <a-select-option :value="16">AudioUnderstanding</a-select-option>
              </a-select>
            </a-form-item>
              <a-form-item label="AI类型" v-bind="validateInfos.aiType">
              <a-select v-model:value="modelForm.aiType" placeholder="请选择AI类型">
                <a-select-option v-if="modelForm.aiModelType===1 || modelForm.aiModelType===8 || modelForm.aiModelType===16" :value="1">OpenAI</a-select-option>
                <a-select-option  v-if="modelForm.aiModelType===1 || modelForm.aiModelType===8 || modelForm.aiModelType===16" :value="2">Azure</a-select-option>
                <a-select-option  v-if="modelForm.aiModelType===1 || modelForm.aiModelType==2 || modelForm.aiModelType===8 || modelForm.aiModelType===16" :value="3">智谱AI</a-select-option>
                <a-select-option v-if="modelForm.aiModelType===2"  :value="7">Bge Embedding</a-select-option>
                <a-select-option v-if="modelForm.aiModelType===4"  :value="8">Bge Rerank</a-select-option>
                <a-select-option v-if="modelForm.aiModelType===1"  :value="10">Ollama</a-select-option>
                <a-select-option v-if="modelForm.aiModelType===2"  :value="11">OllamaEmbedding</a-select-option> 
                   <a-select-option v-if="modelForm.aiModelType===4"  :value="12">Ali Rerank</a-select-option> 
              </a-select>
            </a-form-item>
         <a-form-item label="模型地址" v-bind="validateInfos.aiType">
          <a-input v-model:value="modelForm.endPoint" placeholder="请输入模型地址" />
        </a-form-item> 
        <a-form-item label="模型名称" v-bind="validateInfos.modelName">
          <a-input v-model:value="modelForm.modelName" :maxlength="50" show-count placeholder="请输入模型名称" />
        </a-form-item>
        <a-form-item label="模型秘钥">
          <a-input-password v-model:value="modelForm.modelKey" placeholder="请输入模型秘钥" />
        </a-form-item>
        <a-form-item label="部署名" v-bind="validateInfos.modelDescription">
          <a-input v-model:value="modelForm.modelDescription" placeholder="请输入部署名" />
        </a-form-item>
        <a-form-item v-if="modelForm.aiModelType === 2" label="矢量精度" v-bind="validateInfos.embeddingValueSize">
          <a-input-number v-model:value="modelForm.embeddingValueSize" :min="1" :default-value="2048" placeholder="请输入矢量精度" style="width: 100%" />
        </a-form-item>
        <a-form-item v-if="modelForm.aiModelType === 1" label="提问Token" v-bind="validateInfos.maxAskPromptSize">
          <div style="display: flex; align-items: center; gap: 8px">
            <a-input-number v-model:value="modelForm.maxAskPromptSize" :min="0" style="flex: 1" placeholder="请输入提问最大Token数" />
            <a-tag
              v-for="opt in askTokenOptions"
              :key="opt.value"
              :color="modelForm.maxAskPromptSize === opt.value ? 'blue' : 'default'"
              style="cursor: pointer; margin: 0"
              @click="modelForm.maxAskPromptSize = opt.value"
            >{{ opt.label }}</a-tag>
          </div>
        </a-form-item>
        <a-form-item v-if="modelForm.aiModelType === 1" label="回答Token" v-bind="validateInfos.answerTokens">
          <div style="display: flex; align-items: center; gap: 8px">
            <a-input-number v-model:value="modelForm.answerTokens" :min="0" style="flex: 1" placeholder="请输入回答最大Token数" />
            <a-tag
              v-for="opt in answerTokenOptions"
              :key="opt.value"
              :color="modelForm.answerTokens === opt.value ? 'blue' : 'default'"
              style="cursor: pointer; margin: 0"
              @click="modelForm.answerTokens = opt.value"
            >{{ opt.label }}</a-tag>
          </div>
        </a-form-item>
        <a-form-item v-if="modelForm.aiModelType === 1" label="输入单价">
          <a-input-number
            v-model:value="modelForm.inputPricePerMillion"
            :min="0"
            :precision="4"
            :step="0.1"
            addon-after="元/百万Token"
            style="width: 100%"
            placeholder="用于统计预估费用"
          />
        </a-form-item>
        <a-form-item v-if="modelForm.aiModelType === 1" label="输出单价">
          <a-input-number
            v-model:value="modelForm.outputPricePerMillion"
            :min="0"
            :precision="4"
            :step="0.1"
            addon-after="元/百万Token"
            style="width: 100%"
            placeholder="用于统计预估费用"
          />
        </a-form-item>
        <a-form-item v-if="modelForm.aiModelType === 1" label="缓存命中单价">
          <a-input-number
            v-model:value="modelForm.cachedInputPricePerMillion"
            :min="0"
            :precision="4"
            :step="0.1"
            addon-after="元/百万Token"
            style="width: 100%"
            placeholder="缓存命中输入Token单价，为 0 时按输入单价计算"
          />
        </a-form-item>
      </a-form>
    </a-modal>
  </div>
</template>

<script setup>

import '../../css/CardTable.css';
import '../../css/management.css';
import { ref, reactive, onMounted } from 'vue';
import { 
  DatabaseOutlined,
  PlusOutlined,
  EditOutlined,
  DeleteOutlined,
  EllipsisOutlined,
  SearchOutlined,
  ReloadOutlined
} from '@ant-design/icons-vue';
import { message, Modal } from 'ant-design-vue';
import { Form } from 'ant-design-vue';
import { 
  getAIModelsPageData, 
  addEditAIModel, 
  deleteAIModel 
} from '@/api/ai/aiModels';

const useForm = Form.useForm;

// 模型数据
const modelList = ref([]);

// 分页配置
const pagination = reactive({
  current: 1,
  pageSize: 8,
  total: 0
});

// 模态框状态
const modelModalVisible = ref(false);
const confirmLoading = ref(false);
const modelModalTitle = ref('添加模型配置');

// 当前编辑的模型
const currentModel = ref(null);

// 模型表单
const modelForm = reactive({
  id: '',
  aiType: undefined,
  aiModelType: undefined,
  endPoint: '',
  modelName: '',
  modelKey: '',
  modelDescription: '',
  embeddingValueSize: 2048,
  maxAskPromptSize: 131072,
  answerTokens: 8192,
  inputPricePerMillion: 0,
  outputPricePerMillion: 0,
  cachedInputPricePerMillion: 0
});

// 单价展示（元/百万Token）
const formatPrice = (value) => {
  const num = Number(value);
  if (!Number.isFinite(num) || num <= 0) return '0';
  return String(Number(num.toFixed(4)));
};

// Token快捷赋值选项（1k = 1024 Token）
const askTokenOptions = [
  { label: '128k', value: 131072 },
  { label: '256k', value: 262144 },
  { label: '512k', value: 524288 },
  { label: '1M', value: 1048576 }
];
const answerTokenOptions = [
  { label: '4k', value: 4096 },
  { label: '16k', value: 16384 },
  { label: '32k', value: 32768 },
  { label: '128k', value: 131072 }
];

// 表单验证规则
const modelRules = reactive({
  aiType: [
    { required: true, message: '请选择AI类型' }
  ],
  aiModelType: [
    { required: true, message: '请选择模型类型' }
  ],
  endPoint: [
    { required: true, message: '请输入模型地址' }
  ],
  modelName: [
    { required: true, message: '请输入模型名称' },
    { max: 50, message: '模型名称不能超过50个字符' }
  ], 
  modelDescription: [
    { required: true, message: '请输入部署名' }
  ],
  embeddingValueSize: [
    { required: true, message: '请输入矢量精度' }
  ]
});

// 表单验证
const { validate: validateModelForm, validateInfos } = useForm(modelForm, modelRules);

// 搜索关键字
const searchKeyword = ref('');

// 筛选条件
const filterModelType = ref(undefined);
const filterAiType = ref(undefined);
const filterCreateUser = ref('');
const modelTypeOptions = [
  { value: 1, label: 'Chat' },
  { value: 2, label: 'Embedding' },
  { value: 4, label: 'Rerank' },
  { value: 8, label: 'ImageGeneration' },
  { value: 16, label: 'AudioUnderstanding' }
];
const aiTypeOptions = [
  { value: 1, label: 'OpenAI' },
  { value: 2, label: 'Azure' },
  { value: 3, label: '智谱AI' },
  { value: 7, label: 'Bge Embedding' },
  { value: 8, label: 'Bge Rerank' },
  { value: 10, label: 'Ollama' },
  { value: 11, label: 'OllamaEmbedding' },
  { value: 12, label: 'Ali Rerank' }
];

// 获取AI类型名称
const getAITypeName = (type) => {
  const types = {
    1: 'OpenAI',
    2: 'Azure',
    3: '智谱AI',
    7:'Bge Embedding',
    8:'Bge Rerank',
    10:'Ollama',
    11:'OllamaEmbedding',
    12:'Ali Rerank'
  };
  return types[type] || '未知';
};

// 获取模型类型名称
const getModelTypeName = (type) => {
  const types = {
    1: 'Chat',
    2: 'Embedding',
    4:'Rerank',
    8:'ImageGeneration',
    16:'AudioUnderstanding'
  };
  return types[type] || '未知';
};

// 搜索处理
const onSearch = (value) => {
  searchKeyword.value = value;
  pagination.current = 1;
  loadModelData();
};

// 筛选条件变化
const onFilterChange = () => {
  pagination.current = 1;
  loadModelData();
};

// 重置筛选
const resetFilter = () => {
  searchKeyword.value = '';
  filterModelType.value = undefined;
  filterAiType.value = undefined;
  filterCreateUser.value = '';
  pagination.current = 1;
  loadModelData();
};

// 加载模型数据
const loadModelData = async () => {
  try {
    const params = {
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      searchKey: searchKeyword.value,
      Parameter: '',
      aiModelType: filterModelType.value === undefined ? null : filterModelType.value,
      aiType: filterAiType.value === undefined ? null : filterAiType.value,
      createUser: filterCreateUser.value || ''
    };

    const response = await getAIModelsPageData(params);
    if (response && response.code === 200 && response.data.data) {
      modelList.value = response.data.data.map(item => ({
        ...item,
        key: item.id
      }));
      pagination.total = response.data.total;
    }
  } catch (error) {
    console.error('加载模型数据失败:', error);
    message.error('加载模型数据失败: ' + (error.message || '未知错误'));
  }
};

// 显示添加模型模态框
const showAddModelModal = () => {
  modelModalTitle.value = '添加模型配置';
  currentModel.value = null;
  Object.assign(modelForm, {
    id: '',
    aiType: undefined,
    aiModelType: undefined,
    endPoint: '',
    modelName: '',
    modelKey: '',
    modelDescription: '',
    embeddingValueSize: 2048,
    maxAskPromptSize: 131072,
    answerTokens: 8192,
    inputPricePerMillion: 0,
    outputPricePerMillion: 0,
    cachedInputPricePerMillion: 0
  }); 
  modelModalVisible.value = true;
};

// 显示编辑模型模态框
const showEditModelModal = (record) => {
  modelModalTitle.value = '编辑模型配置';
  currentModel.value = record;
  modelForm.id = record.id || '';
  modelForm.aiType = record.aiType !== undefined ? record.aiType : undefined;
  modelForm.aiModelType = record.aiModelType !== undefined ? record.aiModelType : undefined;
  modelForm.endPoint = record.endPoint || '';
  modelForm.modelName = record.modelName || '';
  modelForm.modelKey = record.modelKey || '';
  modelForm.modelDescription = record.modelDescription || '';
  modelForm.embeddingValueSize = record.embeddingValueSize || 2048;
  modelForm.maxAskPromptSize = record.maxAskPromptSize || 131072;
  modelForm.answerTokens = record.answerTokens || 8192;
  modelForm.inputPricePerMillion = Number(record.inputPricePerMillion) || 0;
  modelForm.outputPricePerMillion = Number(record.outputPricePerMillion) || 0;
  modelForm.cachedInputPricePerMillion = Number(record.cachedInputPricePerMillion) || 0;
  modelModalVisible.value = true;
};

// 删除模型确认
const showDeleteConfirm = (record) => {
  Modal.confirm({
    title: '确认删除',
    content: `确定要删除模型"${record.modelName}"吗？`,
    okText: '确认',
    cancelText: '取消',
    onOk: () => handleDelete(record.id, record.modelName)
  });
};

// 删除模型
const handleDelete = async (id, modelName) => {
  try {
    await deleteAIModel(id);
    message.success(`模型"${modelName}"删除成功`);
    loadModelData(); // 重新加载数据
  } catch (error) {
    console.error('删除模型失败:', error);
    message.error('删除模型失败: ' + (error.message || '未知错误'));
  }
};

// 分页变化处理
const handlePageChange = (page, pageSize) => {
  pagination.current = page;
  pagination.pageSize = pageSize;
  loadModelData();
};

// 模型模态框确认
const handleModelModalOk = () => {
  validateModelForm().then(async () => {
    confirmLoading.value = true;
    try { 
      await addEditAIModel(currentModel.value ? {
        id: modelForm.id,
        aiType: modelForm.aiType,
        aiModelType: modelForm.aiModelType,
        endPoint: modelForm.endPoint,
        modelName: modelForm.modelName,
        modelKey: modelForm.modelKey,
        modelDescription: modelForm.modelDescription,
        embeddingValueSize: modelForm.embeddingValueSize,
        maxAskPromptSize: modelForm.maxAskPromptSize,
        answerTokens: modelForm.answerTokens,
        inputPricePerMillion: modelForm.inputPricePerMillion || 0,
        outputPricePerMillion: modelForm.outputPricePerMillion || 0,
        cachedInputPricePerMillion: modelForm.cachedInputPricePerMillion || 0
      }:{ 
        aiType: modelForm.aiType,
        aiModelType: modelForm.aiModelType,
        endPoint: modelForm.endPoint,
        modelName: modelForm.modelName,
        modelKey: modelForm.modelKey,
        modelDescription: modelForm.modelDescription,
        embeddingValueSize: modelForm.embeddingValueSize,
        maxAskPromptSize: modelForm.maxAskPromptSize,
        answerTokens: modelForm.answerTokens,
        inputPricePerMillion: modelForm.inputPricePerMillion || 0,
        outputPricePerMillion: modelForm.outputPricePerMillion || 0,
        cachedInputPricePerMillion: modelForm.cachedInputPricePerMillion || 0
      });
      
      message.success(currentModel.value ? '模型信息更新成功' : '模型信息添加成功');
      
      modelModalVisible.value = false;
      loadModelData(); // 重新加载数据
    } catch (error) {
      console.error('保存模型失败:', error);
      message.error('保存模型失败: ' + (error.message || '未知错误'));
    } finally {
      confirmLoading.value = false;
    }
  }).catch(err => {
    console.log('表单验证失败:', err);
  });
};

// 模型模态框取消
const handleModelModalCancel = () => {
  modelModalVisible.value = false;
};

// 组件挂载时的初始化
onMounted(() => {
  console.log('模型配置管理页面已加载');
  loadModelData();
});
</script>