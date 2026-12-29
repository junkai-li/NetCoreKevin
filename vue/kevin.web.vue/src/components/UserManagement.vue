<template>
  <div class="user-management-container">
    <a-card class="user-management-card">
      <template #title>
        <div class="card-header">
          <div class="header-title">
            <UserOutlined class="title-icon" />
            <span>{{ title }}</span>
          </div>
          <div class="header-actions">
            <a-button v-if="showAddButton" type="primary" class="add-button" @click="showAddUserModal">
              <template #icon>
                <PlusOutlined />
              </template>
              添加用户
            </a-button>
          </div>
        </div>
      </template>

      <div class="toolbar">
        <div class="toolbar-left">
          <a-input-search
            v-model:value="searchKey"
            class="filter-field filter-w-lg"
            :placeholder="searchPlaceholder"
            allow-clear
            @search="onSearch"
          />
          <a-select
            v-model:value="filterStatus"
            placeholder="状态"
            allow-clear
            class="filter-field filter-w-xs"
            @change="onFilterChange"
          >
            <a-select-option :value="true">启用</a-select-option>
            <a-select-option :value="false">禁用</a-select-option>
          </a-select>
          <a-select
            v-model:value="filterRoleId"
            placeholder="角色"
            allow-clear
            class="filter-field filter-w-md"
            @change="onFilterChange"
          >
            <a-select-option v-for="role in roleOptions" :key="role.id" :value="role.value">
              {{ role.name }}
            </a-select-option>
          </a-select>
          <a-select
            v-model:value="filterIsSuperAdmin"
            placeholder="是否超管"
            allow-clear
            class="filter-field filter-w-xs"
            @change="onFilterChange"
          >
            <a-select-option :value="true">是</a-select-option>
            <a-select-option :value="false">否</a-select-option>
          </a-select>
          <a-select
            v-model:value="filterIsLocked"
            placeholder="锁定状态"
            allow-clear
            class="filter-field filter-w-xs"
            @change="onFilterChange"
          >
            <a-select-option :value="true">已锁定</a-select-option>
            <a-select-option :value="false">未锁定</a-select-option>
          </a-select>
          <a-range-picker
            v-model:value="createTimeRange"
            value-format="YYYY-MM-DD"
            :placeholder="['创建开始', '创建结束']"
            class="filter-field filter-range"
            @change="onFilterChange"
          />
          <a-range-picker
            v-model:value="loginTimeRange"
            value-format="YYYY-MM-DD"
            :placeholder="['登录开始', '登录结束']"
            class="filter-field filter-range"
            @change="onFilterChange"
          />
          <div class="filter-actions">
            <a-button type="primary" class="toolbar-button" @click="onFilterQuery">
              <template #icon>
                <SearchOutlined />
              </template>
              查询
            </a-button>
            <a-button class="toolbar-button" @click="resetFilter">
              <template #icon>
                <ReloadOutlined />
              </template>
              重置
            </a-button>
          </div>
        </div>
        <div class="toolbar-right">
          <a-button v-if="showExportButton" class="toolbar-button" @click="handleExport">
            <template #icon>
              <DownloadOutlined />
            </template>
            导出
          </a-button>
          <a-dropdown>
            <a-button class="toolbar-button">
              <BarsOutlined />
              列设置
            </a-button>
            <template #overlay>
              <a-menu>
                <a-menu-item v-for="column in columns" :key="column.key">
                  <a-checkbox
                    :checked="!hiddenColumns.includes(column.dataIndex)"
                    @change="(e) => toggleColumn(column.dataIndex, e.target.checked)"
                  >
                    {{ column.title }}
                  </a-checkbox>
                </a-menu-item>
              </a-menu>
            </template>
          </a-dropdown>
        </div>
      </div>

      <div class="table-container">
        <a-table
          :columns="visibleColumns"
          :data-source="dataSource"
          :pagination="pagination" 
          :scroll="{ x: 1200 }"
          :loading="loading"
          @change="handleTableChange"
          class="my-table"
        >
          <template #bodyCell="{ column, record }">
            <template v-if="column.dataIndex === 'avatar'">
              <a-avatar :src="record.avatar" :size="32" />
            </template>

            <template v-else-if="column.dataIndex === 'status'">
              <a-tag :color="record.status==true? 'success' : 'error'">
                {{ record.status==true? "启用" : "禁用" }}
              </a-tag>
            </template>

            <template v-else-if="column.dataIndex === 'role'">
              <a-tag v-for="role in record.roles" :key="role.id" color="processing">
                {{ role.name }}
              </a-tag>
            </template>
          <template v-else-if="column.dataIndex === 'position'">
              <a-tag v-for="role in record.positions" :key="role.id" color="processing">
                {{ role.name }}
              </a-tag>
            </template>
            <template v-else-if="column.dataIndex === 'departmentName'">
              <a-tag  color="processing">
                {{ record.dtoUserInfo.departmentName }}
              </a-tag>
            </template>
            <template v-else-if="column.dataIndex === 'lastLogin'">
              {{ record.lastLogin ? record.lastLogin : "从未登录" }}
            </template>

            <template v-else-if="column.dataIndex === 'createTime'">
              {{ formatDate(record.createTime) }}
            </template>
            
            <template v-else-if="column.dataIndex === 'recentLoginTime'">
              {{ formatDate(record.recentLoginTime) }}
            </template>

            <template v-else-if="column.dataIndex === 'lockoutEnd'">
              {{ formatLockoutEnd(record.lockoutEnd) }}
            </template>

            <template v-else-if="column.dataIndex === 'failedCount'">
              {{ record.failedCount ?? 0 }}
            </template>

            <template v-else-if="column.dataIndex === 'action'">
              <div class="action-buttons">
                <a-button
                  v-if="showEditButton"
                  type="link"
                  size="small"
                  class="action-button"
                  @click="showEditUserModal(record)"
                >
                  <template #icon>
                    <EditOutlined />
                  </template>
                  编辑
                </a-button>
                <a-button
                  v-if="showSwitchLoginButton && isCurrentUserSuperAdmin && !isSwitchLogin
                        && record.id !== currentUserId && record.isSuperAdmin !== true"
                  type="link"
                  size="small"
                  class="action-button"
                  @click="showSwitchLoginConfirm(record)"
                >
                  <template #icon>
                    <SwapOutlined />
                  </template>
                  切换登录
                </a-button>
                <a-popconfirm
                  v-if="showDeleteButton"
                  title="确定要删除这个用户吗?"
                  ok-text="确定"
                  cancel-text="取消"
                  @confirm="handleDelete(record.id)"
                >
                  <a-button type="link" size="small" class="action-button danger">
                    <template #icon>
                      <DeleteOutlined />
                    </template>
                    删除
                  </a-button>
                </a-popconfirm>
              </div>
            </template>
          </template>
        </a-table>
      </div>
    </a-card>

    <!-- 用户管理模态框 -->
    <UserAddEdit
      :visible="userModalVisible"
      :title="userModalTitle"
      :user="currentUser"
      @ok="handleUserModalOk"
      @cancel="handleUserModalCancel"
    />
  </div>
</template>

<script setup>
import { ref, computed, onMounted, watch, nextTick } from "vue";
import {
  UserOutlined,
  PlusOutlined,
  DeleteOutlined,
  DownloadOutlined,
  BarsOutlined,
  EditOutlined,
  SwapOutlined,
  SearchOutlined,
  ReloadOutlined,
} from "@ant-design/icons-vue";
import { message, Modal } from "ant-design-vue";
import { getUserList, DeleteUser, ExportGetSysUserList, switchLoginUser, getTokenUser, getUserRoleList } from "../api/userapi";
import { getUserPermissions } from "../api/baseapi";
import hedeImage from "../assets/hede.png"; // 导入图片
import UserAddEdit from "./UserAddEdit.vue";

// Props
// eslint-disable-next-line no-undef
const props = defineProps({
  // 组件标题
  title: {
    type: String,
    default: "用户管理"
  },
  // 搜索框占位符
  searchPlaceholder: {
    type: String,
    default: "搜索用户..."
  },
  // 是否显示添加按钮
  showAddButton: {
    type: Boolean,
    default: true
  },
  // 是否显示导出按钮
  showExportButton: {
    type: Boolean,
    default: true
  },
  // 是否显示编辑按钮
  showEditButton: {
    type: Boolean,
    default: true
  },
  // 是否显示删除按钮
  showDeleteButton: {
    type: Boolean,
    default: true
  },
  // 是否显示切换登录按钮（仅超管且非代登录态可见）
  showSwitchLoginButton: {
    type: Boolean,
    default: true
  },
  // 外部传入的查询参数
  queryParams: {
    type: Object,
    default: () => ({})
  },
  // 是否自动加载数据
  autoLoad: {
    type: Boolean,
    default: true
  }
});

// Emit事件
// eslint-disable-next-line no-undef
const emit = defineEmits(['user-added', 'user-updated', 'user-deleted', 'user-exported', 'load-success', 'load-error']);

// 切换登录（代登录）相关状态：初始化时从 localStorage 读取
let currentUserId = null;
let isCurrentUserSuperAdmin = false;
try {
  const localUser = JSON.parse(localStorage.getItem('user') || '{}');
  isCurrentUserSuperAdmin = localUser.isSuperAdmin === true;
  currentUserId = localUser.id;
} catch (e) {
  // user 数据解析失败时按非超管处理
}
// 是否处于代登录态（判定唯一依据：originToken 非空）
const isSwitchLogin = !!localStorage.getItem('originToken');

// 数据加载状态
const loading = ref(false);

// 用户数据
const dataSource = ref([]);

// 表格列定义
const columns = ref([
  {
    title: "用户",
    dataIndex: "avatar",
    key: "avatar",
    width: 80,
  },
  {
    title: "手机号",
    dataIndex: "phone",
    key: "phone", 
    width: 120,
  },
  {
    title: "用户名",
    dataIndex: "name",
    key: "name", 
    width: 120,
  },
  {
    title: "昵称",
    dataIndex: "nickName",
    key: "nickName",
    width: 120,
  },
  {
    title: "邮箱",
    dataIndex: "email",
    key: "email",
    width: 150,
  },
  {
    title: "角色",
    dataIndex: "role",
    key: "role",
    width: 200,
  },
    {
    title: "岗位",
    dataIndex: "position",
    key: "position",
    width: 200,
  },
    {
    title: "部门",
    dataIndex: "departmentName",
    key: "departmentName",
    width: 200,
  },
  {
    title: "状态",
    dataIndex: "status",
    key: "status",
    width: 100,
  },
  {
    title: "创建时间",
    dataIndex: "createTime",
    key: "createTime",
    sorter: true,
    width: 180,
  },
  {
    title: "最近登录时间",
    dataIndex: "recentLoginTime",
    key: "recentLoginTime",
    sorter: true,
    width: 180,
  },
  {
    title: "锁定时间",
    dataIndex: "lockoutEnd",
    key: "lockoutEnd",
    sorter: true,
    width: 180,
  },
  {
    title: "失败次数",
    dataIndex: "failedCount",
    key: "failedCount",
    sorter: true,
    width: 100,
  },
  {
    title: "操作",
    dataIndex: "action",
    key: "action",
    fixed: "right",
    width: 240,
  },
]);

// 隐藏的列
const hiddenColumns = ref([]);

// 计算可见列
const visibleColumns = computed(() => {
  return columns.value.filter(
    (column) => !hiddenColumns.value.includes(column.dataIndex)
  );
});

// 分页配置
const pagination = ref({
  current: 1,
  pageSize: 10,
  total: 0,
  showSizeChanger: true,
  pageSizeOptions: ['10', '20', '30', '50', '100'],
  showQuickJumper: true,
  showTotal: (total) => `共 ${total} 条记录`,
  layout: 'total, sizes, prev, pager, next, jumper',
});
 
// 搜索关键词
const searchKey = ref("");

// 筛选条件
const filterStatus = ref(undefined);
const filterRoleId = ref(undefined);
const filterIsSuperAdmin = ref(undefined);
const filterIsLocked = ref(undefined);
const createTimeRange = ref([]);
const loginTimeRange = ref([]);
const roleOptions = ref([]);
const sortState = ref({ field: "", order: "" });

// 加载角色下拉选项
const loadRoleOptions = async () => {
  try {
    const response = await getUserRoleList();
    if (response && response.code === 200 && response.data) {
      roleOptions.value = response.data.map((role) => ({
        id: role.key,
        name: role.value,
        value: role.key,
      }));
    }
  } catch (error) {
    console.error("获取角色列表失败:", error);
  }
};

// 构造查询参数
const buildParams = () => {
  const parameter = {
    ...(props.queryParams?.Parameter || {}),
    recentLoginStart: loginTimeRange.value?.[0] || null,
    recentLoginEnd: loginTimeRange.value?.[1] || null,
    sortField: sortState.value.field || null,
    sortOrder: sortState.value.order || null,
  };
  if (filterStatus.value !== undefined && filterStatus.value !== null) {
    parameter.status = filterStatus.value;
  }
  if (filterRoleId.value !== undefined && filterRoleId.value !== null && filterRoleId.value !== "") {
    parameter.roleId = filterRoleId.value;
  }
  if (filterIsSuperAdmin.value !== undefined && filterIsSuperAdmin.value !== null) {
    parameter.isSuperAdmin = filterIsSuperAdmin.value;
  }
  if (filterIsLocked.value !== undefined && filterIsLocked.value !== null) {
    parameter.isLocked = filterIsLocked.value;
  }
  return {
    searchKey: searchKey.value,
    ...props.queryParams,
    Parameter: parameter,
    StartTime: createTimeRange.value?.[0] || null,
    EndTime: createTimeRange.value?.[1] || null,
  };
};

// 筛选条件变化
const onFilterChange = () => {
  pagination.value.current = 1;
  fetchUserList();
};

// 点击查询
const onFilterQuery = () => {
  pagination.value.current = 1;
  fetchUserList();
};

// 重置筛选
const resetFilter = () => {
  filterStatus.value = undefined;
  filterRoleId.value = undefined;
  filterIsSuperAdmin.value = undefined;
  filterIsLocked.value = undefined;
  createTimeRange.value = [];
  loginTimeRange.value = [];
  searchKey.value = "";
  sortState.value = { field: "", order: "" };
  pagination.value.current = 1;
  fetchUserList();
};

// 模态框状态
const userModalVisible = ref(false);
const userModalTitle = ref("添加用户");

// 当前编辑的用户
const currentUser = ref(null);

// 组件挂载时加载数据
onMounted(() => {
  loadRoleOptions();
  if (props.autoLoad) {
    fetchUserList();
  }
});

// 监听查询参数变化
watch(() => props.queryParams, () => {
  // 重置到第一页
  pagination.value.current = 1;
  fetchUserList();
}, { deep: true });

// 切换列显示/隐藏
const toggleColumn = (dataIndex, visible) => {
  if (visible) {
    hiddenColumns.value = hiddenColumns.value.filter((col) => col !== dataIndex);
  } else {
    hiddenColumns.value.push(dataIndex);
  }
};

// 格式化日期
const formatDate = (dateString) => {
  if (!dateString) return "";
  const date = new Date(dateString);
  return date.toLocaleString("zh-CN");
};

// 锁定时间：LockoutEnd 为空或已过期均视为未锁定（与后端 LockoutEnd > now 判定一致）
const formatLockoutEnd = (lockoutEnd) => {
  if (!lockoutEnd) return "未锁定";
  const end = new Date(lockoutEnd);
  if (Number.isNaN(end.getTime()) || end <= new Date()) return "未锁定";
  return formatDate(lockoutEnd);
};

// 搜索处理
const onSearch = (value) => {
  searchKey.value = value;
  pagination.value.current = 1;
  fetchUserList();
};

// 获取用户列表
const fetchUserList = async () => {
  loading.value = true;
  try {
    // 构造查询参数，分页参数放在最后，确保不会被覆盖
    const params = {
      ...buildParams(),
      pageSize: pagination.value.pageSize,
      pageNum: pagination.value.current
    };
    
    const response = await getUserList(params);
    if (response && response.code == 200 && response.data) {
      // 处理返回的数据
      const listData = response.data.data || response.data.list || response.data;
      
      // 更新总数
      pagination.value.total = response.data.total || listData.length;
      
      // 使用 nextTick 确保响应式更新
      await nextTick();
      dataSource.value = [];
      await nextTick();
      dataSource.value = listData.map((user) => ({
        key: user.id,
        id: user.id,
        name: user.name,
        nickName: user.nickName,
        phone: user.phone,
        email: user.email,
        roles: user.roles,
        positions: user.positions,
        dtoUserInfo: user.dtoUserInfo??{},
        status: user.status, 
        createTime: user.createTime,
        recentLoginTime: user.recentLoginTime,
        lockoutEnd: user.lockoutEnd,
        failedCount: user.failedCount ?? 0,
        isSuperAdmin: user.isSuperAdmin,
        avatar: hedeImage,
      }));

      pagination.value.total = response.data.total || listData.length;
      
      // 触发加载成功事件
      emit('load-success', response.data);
    } else {
      throw new Error("数据格式不正确");
    }
  } catch (error) {
    console.error("获取用户列表失败:", error);
    message.error("获取用户列表失败: " + error.message);
    // 触发加载失败事件
    emit('load-error', error);
  } finally {
    loading.value = false;
  }
};

// 显示添加用户模态框
const showAddUserModal = () => {
  userModalTitle.value = "添加用户";   
  if(props.queryParams&&props.queryParams.Parameter&&props.queryParams.Parameter.positionId){  
      currentUser.value = { 
      positions:[{id:props.queryParams.Parameter.positionId}],
      dtoUserInfo:{ departmentId: ""}
    };  
  }
   if(props.queryParams&&props.queryParams.Parameter&&props.queryParams.Parameter.departmentId){  
      currentUser.value = {  
      dtoUserInfo:{ departmentId: props.queryParams.Parameter.departmentId}
    };  
  }
  console.log(currentUser.value);
  userModalVisible.value = true;
};

// 显示编辑用户模态框
const showEditUserModal = (record) => {
  userModalTitle.value = "编辑用户";
  currentUser.value = record;
  userModalVisible.value = true;
};

// 用户模态框确认
const handleUserModalOk = async (userData) => {
  userModalVisible.value = false;
  if (props.currentUser) {
    emit('user-updated', userData);
  } else {
    emit('user-added', userData);
  }
  fetchUserList(); // 重新加载数据
};

// 用户模态框取消
const handleUserModalCancel = () => {
  userModalVisible.value = false;
};

// 删除用户
const handleDelete = (key) => { 
  DeleteUser(key).then(() => {
    message.success("用户删除成功");
    emit('user-deleted', key);
    fetchUserList(); // 重新加载数据
  }).catch(error => {
    message.error("删除用户失败: " + error.message);
  });
};

// 切换登录：二次确认
const showSwitchLoginConfirm = (record) => {
  Modal.confirm({
    title: '切换登录确认',
    content: `确认切换登录到用户「${record.name}」？切换后将以该用户身份操作系统。`,
    okText: '确认切换',
    cancelText: '取消',
    onOk: () => handleSwitchLogin(record),
  });
};

// 执行切换登录：写 origin 快照 → 换目标 token → 重建 user/UserPermissions → 整页 reload
const handleSwitchLogin = async (record) => {
  try {
    const response = await switchLoginUser(record.id);
    if (response && response.code == 200 && response.isSuccess) {
      // 成功分支（同步块内，顺序不可变）：先原样复制当前凭证到 origin 快照，再写目标 token
      localStorage.setItem('originToken', localStorage.getItem('token') || '');
      localStorage.setItem('originUser', localStorage.getItem('user') || '');
      localStorage.setItem('originUserPermissions', localStorage.getItem('UserPermissions') || '');
      localStorage.setItem('token', response.data);
      // 拉取目标账号 user / UserPermissions（沿用 kevinLogin.vue 登录成功重建模式）
      const userRes = await getTokenUser();
      if (userRes && userRes.code == 200) {
        localStorage.setItem('user', JSON.stringify(userRes.data));
      }
      const permRes = await getUserPermissions();
      if (permRes && permRes.code == 200) {
        localStorage.setItem('UserPermissions', JSON.stringify(permRes.data));
      }
      message.success('已切换登录至 ' + record.name);
      // 整页 reload 重建权限菜单（菜单在 onMounted 读 localStorage，禁 router.push）
      window.location.href = '/home';
    } else {
      // 业务失败：后端 400 errMsg 已由 http.js 拦截器弹出，不重复提示，不动任何 localStorage
      console.error('切换登录失败:', response);
    }
  } catch (error) {
    // 请求异常（含后端 400 reject）：拦截器已弹 errMsg，仅记录日志，localStorage 零变更
    console.error('切换登录请求异常:', error);
  }
};

// 导出数据
const handleExport = async () => {
  loading.value = true;
  try {
    // 构造导出参数
    const params = {
      ...buildParams(),
      pageSize: pagination.value.pageSize,
      pageNum: pagination.value.current,
    };
    
    const response = await ExportGetSysUserList(params);
    if (response) {
      message.success("导出用户成功");
      emit('user-exported', response);
    }
  } catch (error) { 
    message.error("导出用户失败: " + error.message);
  } finally {
    loading.value = false;
  }
};

// 表格变化处理（分页、排序、筛选）
const handleTableChange = (pager, filters, sorter) => {
  // eslint-disable-next-line no-unused-vars
  const unusedFilters = filters;
  sortState.value = {
    field: sorter?.field || "",
    order: sorter?.order || "",
  };
  pagination.value.current = pager.current;
  pagination.value.pageSize = pager.pageSize;
  fetchUserList(); // 重新加载数据
};

// 公开方法：重新加载数据
// eslint-disable-next-line no-undef
defineExpose({
  reload: fetchUserList
});
</script>

<style scoped>
@import "../css/MyTable.css";
@import "../css/UserList.css";
@import "../css/management.css";

:deep(.my-table .ant-btn-link) {
  color: var(--accent) !important;
  padding: 0;
}

:deep(.my-table .ant-btn-link:hover) {
  color: var(--accent-hover) !important;
}

:deep(.my-table .ant-btn-dangerous),
:deep(.my-table .danger) {
  color: #ff4d4f !important;
}

:deep(.my-table .ant-btn-dangerous:hover),
:deep(.my-table .danger:hover) {
  color: #cf1322 !important;
}
</style>