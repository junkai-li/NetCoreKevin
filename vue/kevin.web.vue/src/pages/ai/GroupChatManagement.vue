<template>
  <div class="management-container">
    <a-card class="management-card">
      <template #title>
        <div class="card-header">
          <div class="header-title">
            <TeamOutlined class="title-icon" />
            <span>智能体群聊管理</span>
          </div>
          <div class="header-actions">
            <a-button type="primary" class="add-button" @click="showAddModal">
              <template #icon>
                <PlusOutlined />
              </template>
              新建群聊
            </a-button>
          </div>
        </div>
      </template>

      <div class="cards-container">
        <div class="filter-bar">
          <a-input-search
            v-model:value="searchKeyword"
            class="filter-field filter-w-lg"
            placeholder="搜索群聊..."
            allow-clear
            @search="onSearch"
          />
          <a-select
            v-model:value="filterIsSystem"
            placeholder="是否系统预置"
            allow-clear
            class="filter-field filter-w-sm"
            @change="onFilterChange"
          >
            <a-select-option :value="true">系统预置</a-select-option>
            <a-select-option :value="false">用户创建</a-select-option>
          </a-select>
          <a-select
            v-model:value="filterMemberAppId"
            placeholder="群聊成员"
            allow-clear
            show-search
            option-filter-prop="label"
            :options="appOptions"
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
          <div class="octop-card" v-for="group in groupChatList" :key="group.id">
            <div class="octop-card-accent"></div>
            <div class="octop-card-header">
              <div class="octop-card-icon">{{ group.icon || '👥' }}</div>
              <div class="octop-card-title-block">
                <div class="octop-card-name">
                  {{ group.name }}
                  <a-tag v-if="group.isSystem" color="blue" class="gc-sys-tag">系统预置</a-tag>
                </div>
                <div class="octop-card-meta">
                  <span class="octop-card-pill">{{ (group.members || []).length }} 位成员</span>
                  <span class="octop-card-pill">最多 {{ group.maxRounds }} 轮</span>
                </div>
              </div>
              <div class="octop-card-tools">
                <a-dropdown>
                  <a class="ant-dropdown-link" @click.prevent>
                    <EllipsisOutlined />
                  </a>
                  <template #overlay>
                    <a-menu>
                      <a-menu-item @click="showEditModal(group)">
                        <edit-outlined /> 编辑
                      </a-menu-item>
                      <a-menu-item v-if="!group.isSystem" @click="showDeleteConfirm(group)">
                        <delete-outlined /> 删除
                      </a-menu-item>
                    </a-menu>
                  </template>
                </a-dropdown>
              </div>
            </div>
            <div class="octop-card-body" @click="showEditModal(group)">
              <div class="octop-card-desc">{{ group.describe || '暂无描述' }}</div>
              <div class="gc-member-list" v-if="(group.members || []).length">
                <div class="gc-member" v-for="m in group.members" :key="m.id">
                  <span class="gc-member-order">{{ m.priority }}</span>
                  <span class="gc-member-name">{{ m.appName }}</span>
                  <a-tag v-if="m.isTerminator" color="orange" class="gc-member-tag">主持人</a-tag>
                </div>
              </div>
            </div>
            <div class="octop-card-footer" v-if="group.createUser || group.updateUser">
              <span v-if="group.createUser">创建人 {{ group.createUser }}</span>
              <span v-if="group.updateUser">更新人 {{ group.updateUser }}</span>
            </div>
          </div>
        </div>

        <a-empty v-if="groupChatList.length === 0" description="暂无群聊，点击右上角新建" />

        <div class="pagination-container" v-if="groupChatList.length > 0">
          <a-pagination
            v-model:current="pagination.current"
            v-model:page-size="pagination.pageSize"
            :total="pagination.total"
            show-size-changer
            :page-size-options="['8', '10', '20', '50']"
            :show-total="(total) => `共 ${total} 条记录`"
            @change="loadGroupChatData"
          />
        </div>
      </div>
    </a-card>

    <!-- 添加/编辑群聊模态框 -->
    <a-modal
      v-model:open="modalVisible"
      :title="modalType === 'add' ? '新建群聊' : '编辑群聊'"
      :confirm-loading="confirmLoading"
      width="1040px"
      @ok="handleSubmit"
      @cancel="modalVisible = false"
    >
      <a-tabs v-model:activeKey="modalTabKey">
        <a-tab-pane key="base" tab="群聊配置">
          <a-form :label-col="{ span: 4 }" :wrapper-col="{ span: 20 }" class="gc-form">
            <a-form-item label="群聊名称" required>
              <a-input v-model:value="formData.name" placeholder="如：方案评审小组" :maxlength="200" />
            </a-form-item>
            <a-form-item label="图标">
              <a-input v-model:value="formData.icon" placeholder="emoji 或图片地址，如 👥" :maxlength="500" />
            </a-form-item>
            <a-form-item label="描述">
              <a-textarea v-model:value="formData.describe" placeholder="这个群聊用来做什么？" :rows="2" :maxlength="500" />
            </a-form-item>
            <a-form-item label="最大轮数" extra="每轮：所有非主持人成员按优先级从小到大依次发言一遍；每轮结束后由主持人判断讨论是否已充分，充分则提前总结收尾，否则最多跑满设定轮数。建议 1~2 轮，避免重复发言">
              <a-input-number v-model:value="formData.maxRounds" :min="1" :max="20" style="width: 160px" />
            </a-form-item>
            <a-form-item label="群聊成员" required>
              <div class="gc-member-editor">
                <div class="gc-member-row" v-for="(m, i) in formData.members" :key="m._key">
                  <a-select
                    class="gc-member-app"
                    v-model:value="m.appId"
                    placeholder="选择智能体"
                    show-search
                    option-filter-prop="label"
                    :options="appOptions"
                  />
                  <a-tooltip title="发言顺序：数字越小越先发言，每轮按 0 → 1 → 2… 轮流；建议间隔 10 留插入余地">
                    <span class="gc-member-label">优先级(越小越先)</span>
                  </a-tooltip>
                  <a-input-number v-model:value="m.priority" :min="0" :max="99" style="width: 100px" />
                  <a-tooltip title="最多勾选一位：不参与轮次循环，在所有成员讨论结束后做最终总结发言；设大优先级(如 99)使其显示在列表末尾">
                    <span class="gc-member-label">主持人</span>
                  </a-tooltip>
                  <a-switch v-model:checked="m.isTerminator" size="small" />
                  <a-input class="gc-member-role" v-model:value="m.rolePrompt" placeholder="角色提示词（可选）" :maxlength="2000" />
                  <a-button type="text" danger @click="removeMember(i)">
                    <delete-outlined />
                  </a-button>
                </div>
                <a-button type="dashed" block @click="addMember">
                  <template #icon><PlusOutlined /></template>
                  添加成员
                </a-button>
                <div class="gc-member-tip">
                  发言顺序：优先级数字越小越先发言（0 最先），每轮所有非主持人成员按此顺序依次发言一遍，共发言 MaxRounds 轮；
                  勾选"主持人"的成员不参与轮次循环，每轮结束后由它判断讨论是否已充分——充分则提前做最终总结，否则继续下一轮（最多 MaxRounds 轮）；
                  无主持人时，跑满轮次后最后一位发言的成员即为最终回答。
                </div>
              </div>
            </a-form-item>
          </a-form>
        </a-tab-pane>
        <a-tab-pane key="bind" tab="用户/角色绑定">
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
          </a-tabs>
          <div class="gc-selected-summary" v-if="selectedBindCount > 0">
            已选择 {{ selectedBindCount }} 个用户/角色
          </div>
        </a-tab-pane>
      </a-tabs>
    </a-modal>
  </div>
</template>

<script setup>
import '../../css/CardTable.css';
import '../../css/management.css';
import { ref, reactive, computed, onMounted } from 'vue';
import {
  TeamOutlined,
  PlusOutlined,
  EditOutlined,
  DeleteOutlined,
  EllipsisOutlined,
  SearchOutlined,
  ReloadOutlined
} from '@ant-design/icons-vue';
import { message, Modal } from 'ant-design-vue';
import {
  getAIGroupChatsPageData,
  getAIGroupChatsDetails,
  addEditAIGroupChat,
  deleteAIGroupChat
} from '@/api/ai/aigroupchats';
import { getMyAIAppsALLList } from '@/api/ai/aiapps';
import { getUserList } from '@/api/userapi';
import { getRolePage } from '@/api/roleapi';

const groupChatList = ref([]);
const appOptions = ref([]);

const pagination = reactive({
  current: 1,
  pageSize: 8,
  total: 0
});

const modalVisible = ref(false);
const modalType = ref('add');
const confirmLoading = ref(false);
const modalTabKey = ref('base');
const bindTabKey = ref('users');
const searchKeyword = ref('');
// 筛选条件
const filterIsSystem = ref(null);
const filterMemberAppId = ref(undefined);
const filterCreateUser = ref('');
const filterCreateTime = ref([]);
const formData = reactive({
  id: 0,
  name: '',
  icon: '',
  describe: '',
  maxRounds: 1,
  members: [],
  bindIds: []
});

let memberKeySeed = 0;

const emptyForm = () => {
  formData.id = 0;
  formData.name = '';
  formData.icon = '';
  formData.describe = '';
  formData.maxRounds = 1;
  formData.members = [];
  formData.bindIds = [];
};

const addMember = (m = {}) => {
  formData.members.push({
    _key: ++memberKeySeed,
    appId: m.appId || null,
    priority: m.priority !== undefined ? m.priority : formData.members.length,
    isTerminator: !!m.isTerminator,
    rolePrompt: m.rolePrompt || ''
  });
};

const removeMember = (i) => {
  formData.members.splice(i, 1);
};

const loadAppOptions = async () => {
  try {
    const response = await getMyAIAppsALLList();
    if (response && response.code === 200 && response.data) {
      appOptions.value = response.data.map((t) => ({ value: t.id, label: t.name }));
    }
  } catch (error) {
    console.error('加载智能体列表失败:', error);
  }
};

// 绑定用户/角色列表状态
const userList = ref([]);
const roleList = ref([]);
const userSearchValue = ref('');
const roleSearchValue = ref('');
const userLoading = ref(false);
const roleLoading = ref(false);
const userPagination = reactive({
  current: 1,
  pageSize: 100,
  total: 0,
  showSizeChanger: true,
  pageSizeOptions: ['100', '500', '1000', '2000'],
  showTotal: (total) => `共 ${total} 条`
});
const rolePagination = reactive({
  current: 1,
  pageSize: 100,
  total: 0,
  showSizeChanger: true,
  pageSizeOptions: ['100', '500', '1000', '2000'],
  showTotal: (total) => `共 ${total} 条`
});
const userColumns = [
  { title: '用户名', dataIndex: 'name', key: 'name' },
  { title: '账号', dataIndex: 'phone', key: 'phone' }
];
const roleColumns = [
  { title: '角色名称', dataIndex: 'name', key: 'name' }
];
const userRowSelection = computed(() => ({
  selectedRowKeys: formData.bindIds
    .filter((id) => String(id).startsWith('user_'))
    .map((id) => String(id).replace('user_', '')),
  onChange: (selectedRowKeys) => {
    const roleIds = formData.bindIds.filter((id) => String(id).startsWith('role_'));
    formData.bindIds = [...roleIds, ...selectedRowKeys.map((id) => `user_${id}`)];
  },
  preserveSelectedRows: true
}));
const roleRowSelection = computed(() => ({
  selectedRowKeys: formData.bindIds
    .filter((id) => String(id).startsWith('role_'))
    .map((id) => String(id).replace('role_', '')),
  onChange: (selectedRowKeys) => {
    const userIds = formData.bindIds.filter((id) => String(id).startsWith('user_'));
    formData.bindIds = [...userIds, ...selectedRowKeys.map((id) => `role_${id}`)];
  },
  preserveSelectedRows: true
}));
const selectedBindCount = computed(() => formData.bindIds?.length || 0);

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

const handleUserSearch = () => {
  userPagination.current = 1;
  loadUserList();
};

const handleRoleSearch = () => {
  rolePagination.current = 1;
  loadRoleList();
};

const handleUserTableChange = (pagination) => {
  userPagination.current = pagination.current;
  userPagination.pageSize = pagination.pageSize;
  loadUserList();
};

const handleRoleTableChange = (pagination) => {
  rolePagination.current = pagination.current;
  rolePagination.pageSize = pagination.pageSize;
  loadRoleList();
};

const onSearch = (value) => {
  searchKeyword.value = value;
  pagination.current = 1;
  loadGroupChatData();
};

// 筛选条件变化
const onFilterChange = () => {
  pagination.current = 1;
  loadGroupChatData();
};

// 重置筛选
const resetSearch = () => {
  searchKeyword.value = '';
  filterIsSystem.value = null;
  filterMemberAppId.value = undefined;
  filterCreateUser.value = '';
  filterCreateTime.value = [];
  pagination.current = 1;
  loadGroupChatData();
};

const loadGroupChatData = async () => {
  try {
    const params = {
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
      searchKey: searchKeyword.value,
      Parameter: '',
      isSystem: filterIsSystem.value ?? null,
      memberAppId: filterMemberAppId.value || null,
      createUser: filterCreateUser.value || null,
      StartTime: filterCreateTime.value?.[0] || null,
      EndTime: filterCreateTime.value?.[1] || null
    };
    const response = await getAIGroupChatsPageData(params);
    if (response && response.code === 200 && response.data && response.data.data) {
      groupChatList.value = response.data.data.map((item) => ({ ...item, key: item.id }));
      pagination.total = response.data.total;
    } else {
      groupChatList.value = [];
      pagination.total = 0;
    }
  } catch (error) {
    console.error('加载群聊数据失败:', error);
    message.error('加载群聊数据失败: ' + (error.message || '未知错误'));
  }
};

const showAddModal = () => {
  modalType.value = 'add';
  modalTabKey.value = 'base';
  emptyForm();
  addMember();
  modalVisible.value = true;
};

const showEditModal = async (record) => {
  modalType.value = 'edit';
  try {
    const response = await getAIGroupChatsDetails(record.id);
    if (response && response.code === 200) {
      const d = response.data;
      emptyForm();
      modalTabKey.value = 'base';
      formData.id = d.id;
      formData.name = d.name || '';
      formData.icon = d.icon || '';
      formData.describe = d.describe || '';
      formData.maxRounds = d.maxRounds || 1;
      formData.bindIds = d.bindIds || [];
      (d.members || []).forEach((m) => addMember(m));
      modalVisible.value = true;
    }
  } catch (error) {
    console.error('获取群聊详情失败:', error);
    message.error('获取群聊详情失败');
  }
};

const showDeleteConfirm = (record) => {
  Modal.confirm({
    title: '确认删除',
    content: `确定要删除群聊"${record.name}"吗？已有会话不受影响，但后续发言将提示群聊已删除。`,
    okText: '确认',
    cancelText: '取消',
    onOk: () => handleDelete(record.id, record.name)
  });
};

const handleDelete = async (id, name) => {
  try {
    await deleteAIGroupChat(id);
    message.success(`群聊"${name}"删除成功`);
    loadGroupChatData();
  } catch (error) {
    console.error('删除群聊失败:', error);
    message.error('删除群聊失败: ' + (error.message || '未知错误'));
  }
};

const handleSubmit = async () => {
  if (!formData.name || !formData.name.trim()) {
    message.warning('请输入群聊名称');
    return;
  }
  const members = formData.members.filter((m) => m.appId);
  if (members.length === 0) {
    message.warning('群聊至少需要一个成员');
    return;
  }
  const ids = members.map((m) => m.appId);
  if (new Set(ids).size !== ids.length) {
    message.warning('群聊成员不能重复');
    return;
  }
  const terminators = members.filter((m) => m.isTerminator);
  if (terminators.length > 1) {
    message.warning('主持人最多只能有一个');
    return;
  }
  confirmLoading.value = true;
  try {
    const payload = {
      id: formData.id,
      name: formData.name.trim(),
      icon: formData.icon || '',
      describe: formData.describe || '',
      maxRounds: formData.maxRounds,
      bindIds: formData.bindIds || [],
      members: members.map((m) => ({
        appId: m.appId,
        priority: m.priority,
        isTerminator: m.isTerminator,
        rolePrompt: m.rolePrompt || ''
      }))
    };
    const response = await addEditAIGroupChat(payload);
    if (response && response.code === 200) {
      message.success(modalType.value === 'add' ? '群聊创建成功' : '群聊保存成功');
      modalVisible.value = false;
      loadGroupChatData();
    }
  } catch (error) {
    console.error('保存群聊失败:', error);
    message.error('保存群聊失败: ' + (error.message || '未知错误'));
  } finally {
    confirmLoading.value = false;
  }
};

onMounted(() => {
  loadGroupChatData();
  loadAppOptions();
  loadUserList();
  loadRoleList();
});
</script>

<style scoped>
:deep(.header-actions) {
  flex-wrap: wrap;
  gap: 8px;
}
.title-icon {
  margin-right: 8px;
  color: #667eea;
}
.gc-sys-tag {
  margin-left: 6px;
}
.gc-member-list {
  margin-top: 10px;
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}
.gc-member {
  display: inline-flex;
  align-items: center;
  background: rgba(102, 126, 234, 0.08);
  border-radius: 4px;
  padding: 2px 8px 2px 2px;
  font-size: 12px;
}
.gc-member-order {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 18px;
  height: 18px;
  margin-right: 6px;
  border-radius: 4px;
  background: #667eea;
  color: #fff;
  font-weight: 600;
}
.gc-member-name {
  color: #333;
}
.gc-member-tag {
  margin-left: 6px;
  font-size: 10px;
  line-height: 16px;
}
.gc-form {
  padding-top: 12px;
}
.gc-member-editor {
  width: 100%;
}
.gc-member-row {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 8px;
}
.gc-member-app {
  flex: 1 1 180px;
  min-width: 180px;
}
.gc-member-role {
  flex: 1 1 200px;
  min-width: 160px;
}
.gc-member-label {
  font-size: 12px;
  color: #888;
  white-space: nowrap;
}
.gc-member-tip {
  margin-top: 8px;
  font-size: 12px;
  color: #999;
  line-height: 1.6;
}
.gc-selected-summary {
  margin-top: 8px;
  padding: 8px;
  background: #f0f0f0;
  border-radius: 4px;
  font-size: 12px;
  color: var(--accent);
}
</style>
