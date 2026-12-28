<template>
  <a-modal
    v-model:open="visible"
    :title="modalTitle"
    @ok="handleOk"
    @cancel="handleCancel"
    :confirm-loading="confirmLoading"
    width="1100px"
    :footer="isViewMode ? null : undefined"
  >
    <a-tabs v-model:activeKey="mainTabKey">
      <a-tab-pane key="info" tab="智能体信息">
        <a-form :model="form" :label-col="{ span: 6 }" :wrapper-col="{ span: 18 }">
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="名称" v-bind="validateInfos.name">
            <a-input v-model:value="form.name" placeholder="请输入名称" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item label="类型" v-bind="validateInfos.type">
            <a-input v-model:value="form.type" placeholder="请输入类型" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
      </a-row> 
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="描述" v-bind="validateInfos.describe">
        <a-textarea v-model:value="form.describe" :rows="2" placeholder="请输入描述" :disabled="isViewMode" />
      </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item label="提示词" v-bind="validateInfos.aiPromptID">
            <a-select
              v-model:value="form.aiPromptID"
              placeholder="请选择提示词"
              :options="promptOptions"
              allow-clear
              show-search
              optionFilterProp="label"
              :disabled="isViewMode"
            >
              <a-select-option 
                v-for="prompt in promptList" 
                :key="prompt.id" 
                :value="prompt.id"
              >
                {{ prompt.name }}
              </a-select-option>
            </a-select>
          </a-form-item>
        </a-col>
      </a-row>
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="模型" v-bind="validateInfos.chatModelID">
            <a-select
              v-model:value="form.chatModelID"
              placeholder="请选择会话模型"
              allow-clear
              show-search
              optionFilterProp="label"
              :disabled="isViewMode"
            >
              <a-select-option :value="'auto'">
                🤖 Auto (自动切换)
              </a-select-option>
              <a-select-option :value="CUSTOM_AUTO_MODEL_VALUE">
                🎯 Auto (自选模型)
              </a-select-option>
              <a-select-option 
                v-for="model in modelList" 
                :key="model.id" 
                :value="model.id"
              >
                {{ model.modelDescription }}
              </a-select-option>
            </a-select>
          </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item label="知识库" v-bind="validateInfos.kmsId">
            <a-select
              v-model:value="form.kmsId"
              placeholder="请选择知识库"
              :options="kmsOptions"
              allow-clear
              show-search
              optionFilterProp="label"
              :disabled="isViewMode"
            >
              <a-select-option 
                v-for="kms in kmsList" 
                :key="kms.id" 
                :value="kms.id"
              >
                {{ kms.name }}
              </a-select-option>
            </a-select>
          </a-form-item>
        </a-col>
      </a-row> 
      <a-row :gutter="16" v-if="isCustomAutoModel">
        <a-col :span="12">
          <a-form-item label="Auto 模型范围" v-bind="validateInfos.autoChatModelIDs">
            <a-select
              v-model:value="form.autoChatModelIDs"
              mode="multiple"
              placeholder="请选择参与 Auto 的模型（可多选）"
              allow-clear
              show-search
              option-filter-prop="label"
              :disabled="isViewMode"
            >
              <a-select-option
                v-for="model in modelList"
                :key="String(model.id)"
                :value="String(model.id)"
              >
                {{ model.modelDescription }}
              </a-select-option>
            </a-select>
          </a-form-item>
        </a-col>
      </a-row>
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="温度" v-bind="validateInfos.temperature">
            <div class="slider-container">
              <a-slider
                v-model:value="form.temperature"
                :min="0"
                :max="100"
                :step="1"
                :disabled="isViewMode"
              />
              <div class="slider-value">{{ form.temperature }}°</div>
            </div>
          </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item label="相似度" v-bind="validateInfos.relevance">
            <div class="slider-container">
              <a-slider
                v-model:value="form.relevance"
                :min="0"
                :max="100"
                :step="1"
                :disabled="isViewMode"
              />
              <div class="slider-value">{{ form.relevance }}%</div>
            </div>
          </a-form-item>
        </a-col>
      </a-row>
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="向量匹配数" v-bind="validateInfos.maxMatchesCount">
            <a-input-number
              v-model:value="form.maxMatchesCount"
              :min="0"
              style="width: 100%"
              placeholder="请输入匹配数量"
              :disabled="isViewMode"
            />
          </a-form-item>
        </a-col> 
          <a-col :span="12">
          <a-form-item label="消息输出类型" v-bind="validateInfos.msgType">
            <a-select v-model:value="form.msgType" placeholder="消息输出类型" :disabled="isViewMode">
                <a-select-option   :value="1">非流式文本</a-select-option>
                <a-select-option  :value="2">流式文本</a-select-option>
              </a-select>
          </a-form-item>
        </a-col>
      </a-row>

      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="AI请求日志">
            <a-switch v-model:checked="form.isHttpLog" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item label="最大重试次数">
            <a-input-number v-model:value="form.maxRetries" :min="0" style="width: 100%" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
      </a-row>
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="对话消息限制">
            <a-input-number v-model:value="form.chatMessageLimit" :min="1" style="width: 100%" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item
            label="内容长度限制"
            extra="超过限制后会进行截断（知识库、互联网搜索、AI工具内容、文件内容等）"
          >
            <a-input-number v-model:value="form.contentLengthLimit" :min="1" style="width: 100%" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
      </a-row>
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="流式AI思考过程">
            <a-switch v-model:checked="form.isThinkingLog" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item label="流式AI工具调用">
            <a-switch v-model:checked="form.isToolLog" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
      </a-row>
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="安全拦截" extra="开启后会对python脚本和命令进行安全拦截">
            <a-switch v-model:checked="form.isSecurityIntercept" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
         <a-col :span="12">
          <a-form-item label="返回格式">
            <a-select v-model:value="form.responseFormat" placeholder="默认不配置" :disabled="isViewMode" allow-clear>
              <a-select-option :value="''">不配置</a-select-option>
              <a-select-option value="Json">Json</a-select-option>
              <a-select-option value="Text">Text</a-select-option>
            </a-select>
          </a-form-item>
        </a-col>
      </a-row>
       <a-row :gutter="16"> 
        <a-col :span="12">
          <a-form-item label="思考能力">
            <a-select v-model:value="form.reasoningEffort" placeholder="默认不配置" :disabled="isViewMode" allow-clear>
              <a-select-option :value="undefined">不配置</a-select-option>
              <a-select-option :value="0">0.None</a-select-option>
              <a-select-option :value="1">1.Low</a-select-option>
              <a-select-option :value="2">2.Medium</a-select-option>
              <a-select-option :value="3">3.High</a-select-option>
              <a-select-option :value="4">4.ExtraHigh</a-select-option>
            </a-select>
          </a-form-item>
        </a-col>
        <a-col :span="12">
          <a-form-item label="思考输出">
            <a-select v-model:value="form.reasoningOutput" placeholder="默认不配置" :disabled="isViewMode" allow-clear>
              <a-select-option :value="undefined">不配置</a-select-option>
              <a-select-option :value="0">0.None</a-select-option>
              <a-select-option :value="1">1.Summary</a-select-option>
              <a-select-option :value="2">2.Full</a-select-option>
            </a-select>
          </a-form-item>
        </a-col>
      </a-row> 
      <a-row :gutter="16">
        <a-col :span="12">
          <a-form-item label="请求超时(分钟)">
            <a-input-number v-model:value="form.networkTimeout" :min="1" style="width: 100%" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
            <a-col :span="12">
          <a-form-item label="请求白名单">
             <a-textarea v-model:value="form.authorizedDomains" placeholder="*为所有，逗号分隔多个域名前缀" :rows="3" :maxlength="300" :disabled="isViewMode" />
          </a-form-item>
        </a-col>
      </a-row>
 
        </a-form>
      </a-tab-pane>
      <a-tab-pane key="skillTool" tab="技能工具">
        <a-row :gutter="16">
          <a-col :span="6">
            <a-form-item label="AI工具">
              <a-switch v-model:checked="form.isAITools" :disabled="isViewMode" />
            </a-form-item>
          </a-col>
          <a-col :span="6">
            <a-form-item label="Skill技能">
              <a-switch v-model:checked="form.isSkill" :disabled="isViewMode" />
            </a-form-item>
          </a-col>
          <a-col :span="6">
            <a-form-item label="Mcp工具">
              <a-switch v-model:checked="form.isMcp" :disabled="isViewMode" />
            </a-form-item>
          </a-col>
          <a-col :span="6">
            <a-form-item label="智能体记忆">
              <a-tooltip title="开启后注入记忆管理协议提示词和 SaveMemory/SearchMemory/UpdateMemory/DeleteMemory 四个记忆工具，默认关闭">
                <a-switch v-model:checked="form.isMemory" :disabled="isViewMode" />
              </a-tooltip>
            </a-form-item>
          </a-col>
        </a-row>
        <a-row :gutter="16">
          <a-col :span="6">
            <a-form-item label="文生图">
              <a-tooltip title="开启后挂载 GenerateImage 工具，模型可自主决定何时生成图片，默认关闭">
                <a-switch v-model:checked="form.isImageGeneration" :disabled="isViewMode" />
              </a-tooltip>
            </a-form-item>
          </a-col>
          <a-col :span="12" v-if="form.isImageGeneration">
            <a-form-item label="文生图模型">
              <a-select
                v-model:value="form.imageGenModelID"
                placeholder="请选择文生图模型"
                allow-clear
                show-search
                optionFilterProp="label"
                :disabled="isViewMode"
              >
                <a-select-option 
                  v-for="model in imageGenModelList" 
                  :key="model.id" 
                  :value="model.id"
                >
                  {{ model.modelDescription }}
                </a-select-option>
              </a-select>
            </a-form-item>
          </a-col>
        </a-row>
        <a-tabs v-model:activeKey="skillToolTabKey">
          <a-tab-pane key="tools" tab="Tools工具" :disabled="!form.isAITools">
            <a-table
              :columns="skillToolColumns"
              :data-source="toolsList"
              :row-selection="toolsRowSelection"
              :pagination="false"
              :scroll="{ y: 400 }"
              row-key="id"
              size="small"
            >
              <template #bodyCell="{ column, record }">
                <template v-if="column.key === 'description'">
                  <a-tooltip
                    :title="record.description"
                    placement="topLeft"
                    :overlay-style="{ maxWidth: '600px' }"
                  >
                    <span class="skill-tool-desc">{{ record.description }}</span>
                  </a-tooltip>
                </template>
              </template>
            </a-table>
          </a-tab-pane>
          <a-tab-pane key="skills" tab="Skills技能" :disabled="!form.isSkill">
            <a-table
              :columns="skillToolColumns"
              :data-source="skillsList"
              :row-selection="skillsRowSelection"
              :pagination="false"
              :scroll="{ y: 400 }"
              row-key="id"
              size="small"
            >
              <template #bodyCell="{ column, record }">
                <template v-if="column.key === 'description'">
                  <a-tooltip
                    :title="record.description"
                    placement="topLeft"
                    :overlay-style="{ maxWidth: '600px' }"
                  >
                    <span class="skill-tool-desc">{{ record.description }}</span>
                  </a-tooltip>
                </template>
              </template>
            </a-table>
          </a-tab-pane>
          <a-tab-pane key="mcps" tab="Mcp工具" :disabled="!form.isMcp">
            <a-table
              :columns="skillToolColumns"
              :data-source="mcpList"
              :row-selection="mcpsRowSelection"
              :pagination="false"
              :scroll="{ y: 400 }"
              row-key="id"
              size="small"
            >
              <template #bodyCell="{ column, record }">
                <template v-if="column.key === 'description'">
                  <a-tooltip
                    :title="record.description"
                    placement="topLeft"
                    :overlay-style="{ maxWidth: '600px' }"
                  >
                    <span class="skill-tool-desc">{{ record.description }}</span>
                  </a-tooltip>
                </template>
              </template>
            </a-table>
          </a-tab-pane>
        </a-tabs>
      </a-tab-pane>
      <a-tab-pane key="bind" tab="用户/角色/智能体绑定" v-if="!props.hideBindTab">
        <a-tabs v-model:activeKey="bindTabKey">
          <a-tab-pane key="users" tab="绑定用户">
            <div style="margin-bottom: 8px;">
              <a-input-search
                v-model:value="userSearchValue"
                placeholder="搜索用户名或账号"
                style="width: 250px;"
                @search="handleUserSearch"
                allowClear
              />
            </div>
          <a-table
            :columns="userColumns"
            :data-source="userList"
            :pagination="userPagination"
            :row-selection="userRowSelection"
            :loading="userLoading"
            :scroll="{ y: 300 }"
            row-key="id"
            size="small"
            @change="handleUserTableChange"
          />
        </a-tab-pane>
        <a-tab-pane key="roles" tab="绑定角色">
          <div style="margin-bottom: 8px;">
            <a-input-search
              v-model:value="roleSearchValue"
              placeholder="搜索角色名称"
              style="width: 250px;"
              @search="handleRoleSearch"
              allowClear
            />
          </div>
          <a-table
            :columns="roleColumns"
            :data-source="roleList"
            :pagination="rolePagination"
            :row-selection="roleRowSelection"
            :loading="roleLoading"
            :scroll="{ y: 300 }"
            row-key="id"
            size="small"
            @change="handleRoleTableChange"
          />
        </a-tab-pane>
        <a-tab-pane key="agents" tab="绑定智能体">
          <div style="margin-bottom: 8px;">
            <a-input-search
              v-model:value="agentSearchValue"
              placeholder="搜索智能体名称"
              style="width: 250px;"
              @search="handleAgentSearch"
              allowClear
            />
          </div>
          <a-table
            :columns="agentColumns"
            :data-source="agentList"
            :pagination="agentPagination"
            :row-selection="agentRowSelection"
            :loading="agentLoading"
            :scroll="{ y: 300 }"
            row-key="id"
            size="small"
            @change="handleAgentTableChange"
          />
        </a-tab-pane>
      </a-tabs>
      <div class="selected-summary" v-if="selectedBindCount > 0">
        已选择 {{ selectedBindCount }} 个用户/角色/智能体
      </div>
      </a-tab-pane>
      <a-tab-pane key="compaction" tab="压缩策略">
        <a-form :model="form" :label-col="{ span: 8 }" :wrapper-col="{ span: 16 }">
          <a-row :gutter="16">
            <a-col :span="12">
              <a-form-item label="对话自动压缩">
                <a-switch v-model:checked="form.isAIMessageCompaction" :disabled="isViewMode" />
              </a-form-item>
            </a-col>
          </a-row>
          <template v-if="form.isAIMessageCompaction">
            <a-row :gutter="16"> 
              <a-col :span="12">
                <a-form-item label="自动获取压缩记录">
                  <a-tooltip title="开启后自动获取压缩对话，不开启则使用智能体工具方式获取对话历史记录">
                    <a-switch v-model:checked="form.isAutoGetAIMessageCompaction" :disabled="isViewMode" />
                  </a-tooltip>
                </a-form-item>
              </a-col>
              <a-col :span="12"> 
                <a-form-item>
                  <template #label>
                    <a-tooltip title="最近 N 轮完整对话会被保底保留，不会因 Token 裁剪被丢弃；实际是否压缩由可用提问预算与压缩触发比例决定">
                      保底保留轮数
                    </a-tooltip>
                  </template>
                  <a-input-number
                    v-model:value="form.conversationTurnsExceed"
                    :min="1"
                    style="width: 100%"
                    placeholder="默认10：最近N轮对话不参与压缩"
                    :disabled="isViewMode"
                  />
                </a-form-item>
              </a-col>
            </a-row>
            <a-row :gutter="16">
              <a-col :span="12">
                <a-form-item>
                  <template #label>
                    <a-tooltip title="未压缩历史估算 Token 达到可用提问预算（模型提问上限 − 回答预留）的该比例时自动压缩历史，后端取值范围 10-95">
                      压缩触发比例（%）
                    </a-tooltip>
                  </template>
                  <a-input-number
                    v-model:value="form.compactionTriggerRatio"
                    :min="10"
                    :max="95"
                    style="width: 100%"
                    placeholder="默认70"
                    :disabled="isViewMode"
                  />
                </a-form-item>
              </a-col>
            </a-row>
            <a-row :gutter="16">
              <a-col :span="4">
              压缩策略提示词：
              </a-col>
              <a-col :span="18">
                <a-textarea
                    v-model:value="form.aiMessageCompactionPrompt"
                    :rows="16"
                    placeholder="请输入压缩策略提示词"
                    :disabled="isViewMode"
                    style="text-align: left;"
                  />
              </a-col>
            </a-row>
          </template>
        </a-form>
      </a-tab-pane>
    </a-tabs>
  </a-modal>
</template>

<script setup>
/* eslint-disable no-undef */
import { ref, reactive, computed, watch, onMounted } from 'vue';
import { Form } from 'ant-design-vue';
import { getAIModelsALLList } from '@/api/ai/aiModels';
import { getAIPromptsALLList } from '@/api/ai/aiPrompts';
import { getAIKmssList } from '@/api/ai/aikmss';
import { getUserList } from '@/api/userapi';
import { getRolePage } from '@/api/roleapi';
import { GetAllTools, GetAllSkills, GetAllMcps } from '@/api/ai/aiskilltoolManagement';
import { getAIAppsALLList } from '@/api/ai/aiapps';
const emit = defineEmits(['ok', 'cancel']);

const props = defineProps({
  open: {
    type: Boolean,
    default: false
  },
  agentData: {
    type: Object,
    default: () => ({})
  },
  modalType: {
    type: String,
    default: 'add'
  },
  hideBindTab: {
    type: Boolean,
    default: false
  }
});

const useForm = Form.useForm;

const visible = ref(false);
const confirmLoading = ref(false);

// 表单数据
const form = reactive({
  id: '',
  name: '',
  describe: '',
  icon: 'windows',
  type: '',
  chatModelID: undefined,
  autoChatModelIDs: [],
  kmsId: undefined,
  embeddingModelID: undefined,
  rerankModelID: '',
  imageModelID: '',
  temperature: 50,
  relevance: 50,
  maxMatchesCount: 3,
  rerankCount: 20,
  aiPromptID: undefined,
  msgType: 1,
  isAITools: true,
  isSkill: true,
  isMcp: true,
  isMemory: false,
  isImageGeneration: false,
  imageGenModelID: undefined,
  tools: [],
  skills: [],
  mcps: [],
  isHttpLog: false,
  maxRetries: 2,
  networkTimeout: 30,
  authorizedDomains: '*',
  bindIds: [],
  chatMessageLimit: 100,
  contentLengthLimit: 50000,
  isThinkingLog: true,
  isToolLog: true,
  isSecurityIntercept: true,
  responseFormat: '',
  reasoningEffort: undefined,
  reasoningOutput: undefined,
  conversationTurnsExceed: 10,
  compactionTriggerRatio: 70,
  isAIMessageCompaction: false,
  isAutoGetAIMessageCompaction: false,
  aiMessageCompactionPrompt: '任务：信息精炼与结构化提取\n请将下方【原始内容】压缩至原文篇幅的20%以内，并**严格按以下四个字段**输出摘要。\n每个字段都必须出现，若原文无对应信息，请标注“无”。\n\n## 必输字段（顺序固定）\n1. **用户对话核心任务**：用户在此次交互中最主要的目标或诉求是什么？（一句话概括）\n2. **核心结论**：从整体内容中提炼出的最终判断、结果或关键事实。\n3. **核心思考过程**：推导出结论所依据的推理链条或关键分析步骤（简要逻辑流）。\n4. **工具返回关键信息**：需要输出工具名称，外部工具、系统或数据源返回的重要信息（如路径、数值、状态等）。\n\n## 输出格式要求\n- 每项内容尽量精简，去除所有修饰性描述、举例和过渡句。\n- 如某字段信息完全缺失，直接写“无”。\n\n## 示例输出（供参考）\n- **用户对话核心任务**：查询文件保存位置。\n- **核心结论**：文件已成功保存至桌面。\n- **核心思考过程**：根据系统反馈，路径存在且写入权限正常。\n- **工具返回关键信息**：调用“查询文件保存位置”工具，结果： `C:\\Users\\XXX\\Desktop`。\n\n---\n\n【原始内容】：'
});

// 自选模型 Auto：前端占位值，提交时转换为后端约定的 auto:模型ID1,模型ID2
const CUSTOM_AUTO_MODEL_VALUE = '__auto_custom__';
const isCustomAutoModel = computed(() => form.chatModelID === CUSTOM_AUTO_MODEL_VALUE);

// 表单验证规则
const rules = reactive({
  name: [
    { required: true, message: '请输入名称' }
  ],
  describe: [
    { required: true, message: '请输入描述' }
  ],
  icon: [
    { required: true, message: '请输入图标' }
  ],
  type: [
    { required: true, message: '请输入类型' }
  ],
  aiPromptID: [
    { required: true, message: '请选择提示词' }
  ],
  chatModelID: [
    { required: true, message: '请选择会话模型' }
  ],
  autoChatModelIDs: [
    {
      validator: () => {
        if (isCustomAutoModel.value && (!form.autoChatModelIDs || form.autoChatModelIDs.length === 0)) {
          return Promise.reject(new Error('请至少选择一个参与 Auto 的模型'));
        }
        return Promise.resolve();
      }
    }
  ], msgType: [
    { required: true, message: '请选择消息输出类型' }
  ]
});

// 表单验证
const { validate, validateInfos, resetFields } = useForm(form, rules);

// 模型列表
const modelList = ref([]);
const imageGenModelList = ref([]); // 文生图模型列表（AIModelType 含 ImageGeneration=8）
const promptList = ref([]);
const kmsList = ref([]); // 知识库列表
const userList = ref([]);
const roleList = ref([]);
const agentList = ref([]);

// 绑定Tab
const bindTabKey = ref('users');
const mainTabKey = ref('info');
const skillToolTabKey = ref('tools');

// 技能工具表格列
const skillToolColumns = [
  { title: '名称', dataIndex: 'name', key: 'name', width: 220 },
  { title: '描述', dataIndex: 'description', key: 'description', ellipsis: { showTitle: false } }
];

// 工具列表
const toolsList = ref([]);
// 技能列表
const skillsList = ref([]);
// Mcp列表
const mcpList = ref([]);

// Tools行选择
const toolsRowSelection = computed(() => {
  return {
    selectedRowKeys: form.tools,
    onChange: isViewMode.value ? () => {} : (selectedRowKeys) => {
      form.tools = [...selectedRowKeys];
    },
    preserveSelectedRows: true
  };
});

// Skills行选择
const skillsRowSelection = computed(() => {
  return {
    selectedRowKeys: form.skills,
    onChange: isViewMode.value ? () => {} : (selectedRowKeys) => {
      form.skills = [...selectedRowKeys];
    },
    preserveSelectedRows: true
  };
});

// Mcps行选择
const mcpsRowSelection = computed(() => {
  return {
    selectedRowKeys: form.mcps,
    onChange: isViewMode.value ? () => {} : (selectedRowKeys) => {
      form.mcps = [...selectedRowKeys];
    },
    preserveSelectedRows: true
  };
});

// 用户搜索状态
const userSearchValue = ref('');

// 角色搜索状态
const roleSearchValue = ref('');

// 智能体搜索状态
const agentSearchValue = ref('');

// 用户表格列
const userColumns = [
  { title: '用户名', dataIndex: 'name', key: 'name' },
  { title: '账号', dataIndex: 'phone', key: 'phone' }
];

// 角色表格列
const roleColumns = [
  { title: '角色名称', dataIndex: 'name', key: 'name' }
];

// 智能体表格列
const agentColumns = [
  { title: '智能体名称', dataIndex: 'name', key: 'name' },
  { title: '类型', dataIndex: 'type', key: 'type' },
  { title: '描述', dataIndex: 'describe', key: 'describe' }
];

// 用户分页
const userPagination = reactive({
  current: 1,
  pageSize: 100,
  total: 0,
  showSizeChanger: true,
  pageSizeOptions: ['100', '500', '1000', '2000'],
  showTotal: (total) => `共 ${total} 条`
});

// 角色分页
const rolePagination = reactive({
  current: 1,
  pageSize: 100,
  total: 0,
  showSizeChanger: true,
  pageSizeOptions: ['100', '500', '1000', '2000'],
  showTotal: (total) => `共 ${total} 条`
});

// 智能体分页
const agentPagination = reactive({
  current: 1,
  pageSize: 100,
  total: 0,
  showSizeChanger: true,
  pageSizeOptions: ['100', '500', '1000', '2000'],
  showTotal: (total) => `共 ${total} 条`
});

const userLoading = ref(false);
const roleLoading = ref(false);
const agentLoading = ref(false);

// 用户行选择
const userRowSelection = computed(() => ({
  selectedRowKeys: form.bindIds
    .filter(id => String(id).startsWith('user_'))
    .map(id => String(id).replace('user_', '')),
  onChange: (selectedRowKeys) => {
    const roleIds = form.bindIds.filter(id => String(id).startsWith('role_'));
    const agentIds = form.bindIds.filter(id => String(id).startsWith('agent_'));
    form.bindIds = [...roleIds, ...agentIds, ...selectedRowKeys.map(id => `user_${id}`)];
  },
  preserveSelectedRows: true
}));

// 角色行选择
const roleRowSelection = computed(() => ({
  selectedRowKeys: form.bindIds
    .filter(id => String(id).startsWith('role_'))
    .map(id => String(id).replace('role_', '')),
  onChange: (selectedRowKeys) => {
    const userIds = form.bindIds.filter(id => String(id).startsWith('user_'));
    const agentIds = form.bindIds.filter(id => String(id).startsWith('agent_'));
    form.bindIds = [...userIds, ...agentIds, ...selectedRowKeys.map(id => `role_${id}`)];
  },
  preserveSelectedRows: true
}));

// 智能体行选择
const agentRowSelection = computed(() => ({
  selectedRowKeys: form.bindIds
    .filter(id => String(id).startsWith('agent_'))
    .map(id => String(id).replace('agent_', '')),
  onChange: (selectedRowKeys) => {
    const userIds = form.bindIds.filter(id => String(id).startsWith('user_'));
    const roleIds = form.bindIds.filter(id => String(id).startsWith('role_'));
    form.bindIds = [...userIds, ...roleIds, ...selectedRowKeys.map(id => `agent_${id}`)];
  },
  preserveSelectedRows: true,
  getCheckboxProps: (record) => ({
    disabled: isViewMode.value || record.id === form.id
  })
}));

// 已选择数量
const selectedBindCount = computed(() => form.bindIds?.length || 0);

// 用户搜索
const handleUserSearch = () => {
  userPagination.current = 1;
  loadUserList();
};

// 角色搜索
const handleRoleSearch = () => {
  rolePagination.current = 1;
  loadRoleList();
};

// 用户表格变化
const handleUserTableChange = (pagination) => {
  userPagination.current = pagination.current;
  userPagination.pageSize = pagination.pageSize;
  loadUserList();
};

// 角色表格变化
const handleRoleTableChange = (pagination) => {
  rolePagination.current = pagination.current;
  rolePagination.pageSize = pagination.pageSize;
  loadRoleList();
};

// 智能体搜索
const handleAgentSearch = () => {
  agentPagination.current = 1;
  loadAgentList();
};

// 智能体表格变化
const handleAgentTableChange = (pagination) => {
  agentPagination.current = pagination.current;
  agentPagination.pageSize = pagination.pageSize;
  loadAgentList();
};

// 模型选项（已通过插槽直接渲染，无需计算属性）

// 知识库选项
const kmsOptions = computed(() => {
  if(!kmsList.value || !Array.isArray(kmsList.value)) {
    return [];
  }
  return kmsList.value.map(kms => ({
    label: kms.name,
    value: kms.id
  }));
});

// 提示词选项
const promptOptions = computed(() => {
  return promptList.value.map(prompt => ({
    label: prompt.name,
    value: prompt.id
  }));
});


// 加载用户列表
const loadUserList = async () => {
  try {
    userLoading.value = true;
    const response = await getUserList({
      pageNum: userPagination.current,
      pageSize: userPagination.pageSize,
      searchKey: userSearchValue.value || undefined
    });
    if (response && response.code === 200 && response.data) {
      userList.value = response.data.data || response.data.list || [];
      userPagination.total = response.data.total || 0;
    }
  } catch (error) {
    console.error('加载用户列表失败:', error);
  } finally {
    userLoading.value = false;
  }
};

// 加载角色列表
const loadRoleList = async () => {
  try {
    roleLoading.value = true;
    const response = await getRolePage({
      pageNum: rolePagination.current,
      pageSize: rolePagination.pageSize,
      searchKey: roleSearchValue.value || undefined
    });
    if (response && response.code === 200) {
      roleList.value = response.data.data || response.data.list || response.data || [];
      rolePagination.total = response.data.total || 0;
    }
  } catch (error) {
    console.error('加载角色列表失败:', error);
  } finally {
    roleLoading.value = false;
  }
};

// 加载智能体列表
const loadAgentList = async () => {
  try {
    agentLoading.value = true;
    const response = await getAIAppsALLList();
    if (response && response.code === 200 && response.data) {
      let filteredData = response.data;
      if (agentSearchValue.value) {
        filteredData = filteredData.filter(agent => 
          agent.name && agent.name.includes(agentSearchValue.value)
        );
      }
      filteredData = filteredData.filter(agent => agent.id !== form.id);
      agentList.value = filteredData;
      agentPagination.total = filteredData.length;
    }
  } catch (error) {
    console.error('加载智能体列表失败:', error);
  } finally {
    agentLoading.value = false;
  }
};
 
 
// 模态框标题
const modalTitle = computed(() => {
  if (props.modalType === 'view') return '智能体详情';
  return props.modalType === 'edit' ? '编辑智能体' : '添加智能体';
});

const isViewMode = computed(() => props.modalType === 'view');

// 监听open属性变化
watch(() => props.open, (newVal) => {
  visible.value = newVal;
  if (newVal) {
    // 重置表单
    resetFields();

    // 如果是编辑或预览模式，填充表单数据
    if ((props.modalType === 'edit' || props.modalType === 'view') && props.agentData) {
      Object.keys(form).forEach(key => {
        if (props.agentData[key] !== undefined) {
          if (key === 'bindIds') {
            // 跳过 bindIds，单独处理
          } else {
            form[key] = props.agentData[key];
          }
        }
      });

      // 自选模型 Auto（auto:模型ID1,模型ID2）回显为「Auto (自选模型)」+ 多选模型
      const rawChatModelId = String(form.chatModelID || '');
      if (rawChatModelId.toLowerCase().startsWith('auto:')) {
        form.chatModelID = CUSTOM_AUTO_MODEL_VALUE;
        form.autoChatModelIDs = rawChatModelId
          .substring(5)
          .split(',')
          .map(id => id.trim())
          .filter(id => id);
      } else {
        form.autoChatModelIDs = [];
      }

      // 从 AISkillsToolsBindIds 中提取工具和技能的 ID
      const skillsToolsBindIds = props.agentData.aiSkillsToolsBindIds || [];
      const toolIds = toolsList.value.map(t => t.id);
      const skillIds = skillsList.value.map(s => s.id);
      const mcpIds = mcpList.value.map(m => m.id);

      form.tools = skillsToolsBindIds.filter(id => toolIds.includes(id));
      form.skills = skillsToolsBindIds.filter(id => skillIds.includes(id));
      form.mcps = skillsToolsBindIds.filter(id => mcpIds.includes(id));

      // bindIds 包含用户、角色和智能体
      form.bindIds = props.agentData.bindIds || [];

      // 老数据该字段可能为 0（后端按 70 兜底），表单里归一成默认值避免显示 0
      if (!form.compactionTriggerRatio || form.compactionTriggerRatio < 10 || form.compactionTriggerRatio > 95) {
        form.compactionTriggerRatio = 70;
      }
    } else {
      // 添加模式，设置默认值
      Object.assign(form, {
        id: props.agentData?.id || '',
        name: '',
        describe: '',
        icon: 'windows',
        type: '',
        chatModelID: undefined,
        autoChatModelIDs: [],
        embeddingModelID: undefined,
        kmsId: undefined,
        rerankModelID: '',
        imageModelID: '',
        temperature: 50,
        relevance: 50,
        maxMatchesCount: 3,
        rerankCount: 20,
        aiPromptID: undefined,
        msgType: 1,
        isAITools: true,
        isSkill: true,
        isMcp: true,
        isMemory: false,
        isImageGeneration: false,
        imageGenModelID: undefined,
        tools: [],
        skills: [],
        mcps: [],
        isHttpLog: false,
        maxRetries: 2,
        networkTimeout: 30,
        authorizedDomains: '*',
        bindIds: [],
        chatMessageLimit: 100,
        contentLengthLimit: 50000,
        isThinkingLog: true,
        isToolLog: true,
        responseFormat: '',
        reasoningEffort: undefined,
        reasoningOutput: undefined,
        conversationTurnsExceed: 10,
        compactionTriggerRatio: 70,
        isAIMessageCompaction: false,
        isAutoGetAIMessageCompaction: false,
        aiMessageCompactionPrompt: '任务：信息精炼与结构化提取\n请将下方【原始内容】压缩至原文篇幅的20%以内，并**严格按以下四个字段**输出摘要。\n每个字段都必须出现，若原文无对应信息，请标注“无”。\n\n## 必输字段（顺序固定）\n1. **用户对话核心任务**：用户在此次交互中最主要的目标或诉求是什么？（一句话概括）\n2. **核心结论**：从整体内容中提炼出的最终判断、结果或关键事实。\n3. **核心思考过程**：推导出结论所依据的推理链条或关键分析步骤（简要逻辑流）。\n4. **工具返回关键信息**：需要输出工具名称，外部工具、系统或数据源返回的重要信息（如路径、数值、状态等）。\n\n## 输出格式要求\n- 每项内容尽量精简，去除所有修饰性描述、举例和过渡句。\n- 如某字段信息完全缺失，直接写“无”。\n\n## 示例输出（供参考）\n- **用户对话核心任务**：查询文件保存位置。\n- **核心结论**：文件已成功保存至桌面。\n- **核心思考过程**：根据系统反馈，路径存在且写入权限正常。\n- **工具返回关键信息**：调用“查询文件保存位置”工具，结果： `C:\\Users\\XXX\\Desktop`。\n\n---\n\n【原始内容】：'
      });
    }
    loadAgentList();
  }
});

// 监听visible变化
watch(visible, (newVal) => {
  if (!newVal) {
    emit('cancel');
  }
});

// 处理确认
const handleOk = () => {
  validate().then(async () => {
    confirmLoading.value = true;
    try {
      const buildSelectedData = (selectedIds, originalData) => {
        return originalData.map(item => ({
          aiSkillToolManagementId: item.id,
          aiSkillToolManagementName: item.name,
          aiSkillToolManagementDescription: item.description,
          isSelect: selectedIds.includes(item.id)
        }));
      };

      // 构建 bindIds，只包含用户和角色（不包含工具和技能）
      const userRoleBindIds = (form.bindIds || []).filter(id => !String(id).startsWith('tool_') && !String(id).startsWith('skill_'));

      const params = {
        id: form.id,
        name: form.name,
        describe: form.describe,
        icon: form.icon,
        type: form.type,
        chatModelID: form.chatModelID === CUSTOM_AUTO_MODEL_VALUE
          ? `auto:${(form.autoChatModelIDs || []).join(',')}`
          : form.chatModelID,
        kmsId: form.kmsId,
        embeddingModelID: form.embeddingModelID,
        rerankModelID: form.rerankModelID,
        imageModelID: form.imageModelID,
        temperature: form.temperature,
        relevance: form.relevance,
        maxMatchesCount: form.maxMatchesCount,
        rerankCount: form.rerankCount,
        aiPromptID: form.aiPromptID,
        msgType: form.msgType,
        isAITools: form.isAITools,
        isSkill: form.isSkill,
        isMcp: form.isMcp,
        isMemory: form.isMemory,
        isImageGeneration: form.isImageGeneration,
        imageGenModelID: form.isImageGeneration ? form.imageGenModelID : undefined,
        tools: form.isAITools ? buildSelectedData(form.tools || [], toolsList.value) : [],
        skills: form.isSkill ? buildSelectedData(form.skills || [], skillsList.value) : [],
        mcps: form.isMcp ? buildSelectedData(form.mcps || [], mcpList.value) : [],
        isHttpLog: form.isHttpLog,
        maxRetries: form.maxRetries,
        networkTimeout: form.networkTimeout,
        authorizedDomains: form.authorizedDomains,
        bindIds: userRoleBindIds,
        chatMessageLimit: form.chatMessageLimit,
        contentLengthLimit: form.contentLengthLimit,
        isThinkingLog: form.isThinkingLog,
        isToolLog: form.isToolLog,
        isSecurityIntercept: form.isSecurityIntercept,
        responseFormat: form.responseFormat,
        reasoningEffort: form.reasoningEffort,
        reasoningOutput: form.reasoningOutput,
        conversationTurnsExceed: form.conversationTurnsExceed,
        compactionTriggerRatio: form.compactionTriggerRatio,
        isAIMessageCompaction: form.isAIMessageCompaction,
        isAutoGetAIMessageCompaction: form.isAutoGetAIMessageCompaction,
        aiMessageCompactionPrompt: form.aiMessageCompactionPrompt
      };
      
      emit('ok', params);
    } catch (error) {
      console.error('保存智能体失败:', error);
    } finally {
      confirmLoading.value = false;
    }
  }).catch(err => {
    console.log('表单验证失败:', err);
  });
};

// 处理取消
const handleCancel = () => {
  visible.value = false;
};

// 加载模型列表
const loadModelList = async () => {
  try {
    const response = await getAIModelsALLList(1);
    if (response && response.code === 200 && response.data) {
      modelList.value = response.data;
    }
  } catch (error) {
    console.error('加载模型列表失败:', error);
  }
};

// 加载文生图模型列表（AIModelType=8 ImageGeneration）
const loadImageGenModelList = async () => {
  try {
    const response = await getAIModelsALLList(8);
    if (response && response.code === 200 && response.data) {
      imageGenModelList.value = response.data;
    }
  } catch (error) {
    console.error('加载文生图模型列表失败:', error);
  }
};

// 加载提示词列表
const loadPromptList = async () => {
  try {
    const response = await getAIPromptsALLList();
    if (response && response.code === 200 && response.data) {
      promptList.value = response.data;
    }
  } catch (error) {
    console.error('加载提示词列表失败:', error);
  }
};

// 加载知识库列表
const loadKmsList = async () => {
  try {
    const response = await getAIKmssList({});
    if (response && response.code === 200) {
      if(response.data && Array.isArray(response.data)) {
        kmsList.value = response.data;
      } else if(response.data && response.data.list && Array.isArray(response.data.list)) {
        kmsList.value = response.data.list;
      } else if(Array.isArray(response)) {
        kmsList.value = response;
      } else {
        console.warn('Unexpected response format for getAIKmssList:', response);
        kmsList.value = [];
      }
    } else {
      console.error('Failed to load knowledge base list:', response?.message || 'Unknown error');
      kmsList.value = [];
    }
  } catch (error) {
    console.error('加载知识库列表失败:', error);
    kmsList.value = [];
  }
};

// 加载工具列表
const loadToolsList = async () => {
  try {
    const response = await GetAllTools();
    if (response && response.code === 200 && response.data) {
      toolsList.value = response.data;
    }
  } catch (error) {
    console.error('加载工具列表失败:', error);
  }
};

// 加载技能列表
const loadSkillsList = async () => {
  try {
    const response = await GetAllSkills();
    if (response && response.code === 200 && response.data) {
      skillsList.value = response.data;
    }
  } catch (error) {
    console.error('加载技能列表失败:', error);
  }
};

// 加载Mcp列表
const loadMcpsList = async () => {
  try {
    const response = await GetAllMcps();
    if (response && response.code === 200 && response.data) {
      mcpList.value = response.data;
    }
  } catch (error) {
    console.error('加载Mcp列表失败:', error);
  }
};

// 组件挂载时加载数据
onMounted(() => {
  loadModelList();
  loadImageGenModelList();
  loadPromptList();
  loadKmsList();
  loadUserList();
  loadRoleList();
  loadAgentList();
  loadToolsList();
  loadSkillsList();
  loadMcpsList();
});

// 暴露方法给父组件
defineExpose({
  resetFields
});
</script>

<style scoped>
.checkbox-grid {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  max-height: 250px;
  overflow-y: auto;
  padding: 4px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  border-radius: 4px;
}

.checkbox-grid :deep(.ant-checkbox-wrapper) {
  background: rgba(255, 255, 255, 0.05);
  border: 1px solid rgba(255, 255, 255, 0.12);
  border-radius: 4px;
  padding: 6px 12px;
  margin: 0;
  transition: all 0.3s;
}

.checkbox-grid :deep(.ant-checkbox-wrapper:hover) {
  background: rgba(255, 255, 255, 0.1);
  border-color: var(--accent);
}

.checkbox-grid :deep(.ant-checkbox-wrapper-checked) {
  background: var(--fn-color-brand-light);
  border-color: var(--accent);
}

.slider-container {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.slider-value {
  text-align: center;
  font-size: 12px;
  color: rgba(255, 255, 255, 0.75);
}
.selected-summary {
  margin-top: 8px;
  padding: 8px;
  background: #f0f0f0;
  border-radius: 4px;
  font-size: 12px;
  color: var(--accent);
}

.skill-tool-desc {
  display: block;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
</style>