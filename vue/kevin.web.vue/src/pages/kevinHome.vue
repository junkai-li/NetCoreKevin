<template>
  <a-layout class="layout-container" :class="currentTheme">
    <!-- 左侧导航栏 -->
    <a-layout-sider
      v-model:collapsed="collapsed"
      :trigger="null"
      collapsible
      class="sider"
      width="220"
      :collapsed-width="56"
      :style="{ position: 'fixed', height: '100vh', left: 0, top: 0, bottom: 0 }"
    >
      <div class="logo">
        <div class="logo-wrapper">
          <img :src="logoImage" alt="Logo" class="logo-image" />
        </div>
        <span v-if="!collapsed" class="logo-text">Agents</span>
      </div>

      <div class="menu-wrapper">
        <a-menu
          v-model:selectedKeys="selectedKeys"
          v-model:openKeys="openKeys"
          :theme="menuTheme"
          mode="inline"
          @click="handleMenuClick"
        >
          <template v-for="menu in menuList" :key="menu.key">
            <a-sub-menu :key="menu.key" v-if="hasPermission(menu.permission) && menu.children">
              <template #icon>
                <component :is="menu.icon" />
              </template>
              <template #title>{{ menu.title }}</template>
              <template v-for="child in menu.children" :key="child.key">
                <a-menu-item :key="child.key" v-if="hasPermission(child.permission)">
                  <template #icon>
                    <component :is="child.icon" />
                  </template>
                  {{ child.title }}
                </a-menu-item>
              </template>
            </a-sub-menu>
          </template>
        </a-menu>
      </div>

      <!-- 侧栏底部：工具行 + 用户区（Octop 布局：无桌面顶栏，控件收进侧栏） -->
      <div class="sider-bottom">
        <div class="sider-tools">
          <menu-unfold-outlined
            v-if="collapsed"
            class="trigger"
            @click="() => (collapsed = !collapsed)"
          />
          <menu-fold-outlined
            v-else
            class="trigger"
            @click="() => (collapsed = !collapsed)"
          />

          <a-dropdown placement="topRight">
            <a-button type="text" class="tool-btn">
              <BgColorsOutlined />
            </a-button>
            <template #overlay>
              <a-menu class="theme-menu">
                <a-menu-item key="enterprise" @click="switchTheme('enterprise')">
                  <div class="theme-option">
                    <div class="theme-preview theme-enterprise"></div>
                    <span>企业蓝</span>
                  </div>
                </a-menu-item>
                <a-menu-item key="blackblue" @click="switchTheme('blackblue')">
                  <div class="theme-option">
                    <div class="theme-preview theme-blackblue"></div>
                    <span>墨黑</span>
                  </div>
                </a-menu-item>
                <a-menu-item key="default" @click="switchTheme('default')">
                  <div class="theme-option">
                    <div class="theme-preview theme-default"></div>
                    <span>灰蓝</span>
                  </div>
                </a-menu-item>
                <a-menu-item key="green" @click="switchTheme('green')">
                  <div class="theme-option">
                    <div class="theme-preview theme-green"></div>
                    <span>绿色</span>
                  </div>
                </a-menu-item>
                <a-menu-item key="purple" @click="switchTheme('purple')">
                  <div class="theme-option">
                    <div class="theme-preview theme-purple"></div>
                    <span>紫色</span>
                  </div>
                </a-menu-item>
                <a-menu-item key="darkblue" @click="switchTheme('darkblue')">
                  <div class="theme-option">
                    <div class="theme-preview theme-darkblue"></div>
                    <span>深海蓝</span>
                  </div>
                </a-menu-item>
                <a-menu-item key="simple-white" @click="switchTheme('simple-white')">
                  <div class="theme-option">
                    <div class="theme-preview theme-simple-white"></div>
                    <span>企业简约白</span>
                  </div>
                </a-menu-item>
              </a-menu>
            </template>
          </a-dropdown>

          <a-dropdown placement="topRight">
            <a-button type="text" class="tool-btn">
              <AppstoreOutlined />
            </a-button>
            <template #overlay>
              <a-menu class="theme-menu">
                <a-menu-item key="single" @click="switchPageMode('single')">
                  <div class="page-mode-option">
                    <span>单页面模式</span>
                    <CheckOutlined v-if="pageMode === 'single'" class="page-mode-check" />
                  </div>
                </a-menu-item>
                <a-menu-item key="tab" @click="switchPageMode('tab')">
                  <div class="page-mode-option">
                    <span>标签页模式</span>
                    <CheckOutlined v-if="pageMode === 'tab'" class="page-mode-check" />
                  </div>
                </a-menu-item>
              </a-menu>
            </template>
          </a-dropdown>

          <a-button type="text" class="tool-btn" @click="toggleFullScreen">
            <FullscreenOutlined v-if="!isFullScreen" />
            <FullscreenExitOutlined v-else />
          </a-button>

          <a-dropdown placement="topRight">
            <a-badge :dot="noReadCount > 0">
              <BellOutlined class="tool-btn bell-btn" />
            </a-badge>
            <template #overlay>
              <a-menu class="notification-menu">
                <a-menu-item key="my-message" @click="handleMenuClick({ key: 'my-message' })">{{ noReadCount > 0 ? `您有${noReadCount}条未读消息` : '暂无未读消息' }}</a-menu-item>
              </a-menu>
            </template>
          </a-dropdown>
        </div>

        <a-dropdown placement="topLeft">
          <div class="user-info">
            <a-avatar :size="28" :src="userInfo.avatar" />
            <span v-if="!collapsed" class="user-name">{{ userInfo.name }}</span>
            <a-tag v-if="isSwitchLogin" color="orange">代登录</a-tag>
          </div>
          <template #overlay>
            <a-menu class="user-menu">
              <a-menu-item @click="handleUserInfo" key="profile">
                <UserOutlined />
                个人中心
              </a-menu-item>
              <a-menu-item key="settings">
                <SettingOutlined />
                设置
              </a-menu-item>
              <a-menu-item v-if="isSwitchLogin" key="backToOrigin" @click="handleBackToOrigin">
                <RollbackOutlined />
                返回我的账号
              </a-menu-item>
              <a-menu-divider />
              <a-menu-item key="logout" @click="handleLogout">
                <LogoutOutlined />
                退出登录
              </a-menu-item>
            </a-menu>
          </template>
        </a-dropdown>
      </div>
    </a-layout-sider>

    <!-- 右侧内容区域 -->
    <a-layout
      class="main-layout"
      :style="{
        marginLeft: collapsed ? '56px' : '220px',
        transition: 'margin-left 0.25s cubic-bezier(0.4, 0, 0.2, 1)',
      }"
    >
      <!-- 标签页导航 -->
      <div class="tab-navigation" v-if="openTabs.length > 0">
        <div class="tab-list">
          <div
            v-for="tab in openTabs"
            :key="tab.key"
            class="tab-item"
            :class="{ active: activeTabKey === tab.key }"
            @click="handleTabClick(tab.key)"
          >
            <span class="tab-title">{{ tab.title }}</span>
            <span
              v-if="tab.closable"
              class="tab-close"
              @click.stop="closeTab(tab.key)"
            >
              <CloseOutlined />
            </span>
            <a-dropdown class="tab-action" :trigger="['hover']" @click.stop>
              <MoreOutlined />
              <template #overlay>
                <a-menu>
                  <a-menu-item key="refresh" @click="refreshTab(tab.key)">
                    <ReloadOutlined /> 刷新当前页
                  </a-menu-item>
                  <a-menu-item key="closeOther" @click="closeOtherTabs(tab.key)" v-if="openTabs.length > 1">
                    <CloseSquareOutlined /> 关闭其他
                  </a-menu-item>
                  <a-menu-item key="closeAll" @click="closeAllTabs" v-if="openTabs.length > 1">
                    <MinusSquareOutlined /> 关闭所有
                  </a-menu-item>
                </a-menu>
              </template>
            </a-dropdown>
          </div>
        </div>
      </div>

      <!-- 主要内容 -->
      <a-layout-content class="content">
        <div class="content-wrapper">
          <!-- 标签页内容区域 - 只渲染当前活跃的标签页 -->
          <div v-if="openTabs.length > 0 && activeTabKey" class="tab-content">
            <component
              v-if="activeTab"
              :is="getComponentByKey(activeTab.key)"
              v-bind="getComponentProps(activeTab.key)"
            />
          </div>
          <!-- 无标签页时显示默认内容 -->
          <router-view v-else />
        </div>
      </a-layout-content>
    </a-layout>

    <!-- 消息通知弹窗：固定右侧弹出，不阻塞主页面操作；倒计时在子组件内部 tick，父列表不重渲染 -->
    <div class="msg-notify-container">
      <msg-notify-card
        v-for="notify in msgNotifies"
        :key="notify.id"
        :notify="notify"
        @expired="removeMsgNotify(notify)"
        @read="onReadNotify(notify)"
        @close="removeMsgNotify(notify)"
      />
    </div>
  </a-layout>
</template>

<script setup>
import { ref, reactive, computed, onMounted, onBeforeUnmount, watch } from "vue";
import {
  MenuUnfoldOutlined,
  MenuFoldOutlined,
  DashboardOutlined,
  UserOutlined,
  SettingOutlined,
  BellOutlined,
  LogoutOutlined,
  BgColorsOutlined,
  GitlabOutlined,
  RobotOutlined,
  MessageOutlined,
  ScheduleOutlined,
  AppstoreOutlined,
  FileTextOutlined,
  BookOutlined,
  ToolOutlined,
  AuditOutlined,
  TeamOutlined,
  SafetyOutlined,
  KeyOutlined,
  NotificationOutlined,
  BankOutlined,
  CodeOutlined,
  HistoryOutlined,
  PieChartOutlined,
  WalletOutlined,
  FullscreenOutlined,
  FullscreenExitOutlined,
  CloseOutlined,
  ReloadOutlined,
  MoreOutlined,
  CloseSquareOutlined,
  MinusSquareOutlined,
  CheckOutlined,
  RollbackOutlined,
  CommentOutlined,
  SolutionOutlined,
} from "@ant-design/icons-vue";
import { message } from "ant-design-vue";
import { GetMyNoReadCount } from "@/api/message";
import { logout } from "@/api/userapi";
//import { Button } from 'ant-design-vue';
import { useRouter } from "vue-router";
import * as signalR from "@microsoft/signalr";
import "../css/kevinHome.css";
import hedeImage from "../assets/hede.png"; // 导入用户头像图片
import logoImage from "../assets/logo.png"; // 导入logo图片

// 导入页面组件
import MsgNotifyCard from "../components/MsgNotifyCard.vue";
import UserList from "./UserList.vue";
import UserRole from "./UserRole.vue";
import PermissionMg from "./PermissionMg.vue";
import DicConfig from "./DicMg.vue";
import SystemAnnouncement from "./SystemAnnouncement.vue";
import HttpLogMg from "./HttpLog.vue";
import OSLogMG from "./OSLog.vue";
import AiAppsMg from "./ai/AgentManagement.vue";
import AiPromptsMg from "./ai/PromptManagement.vue";
import AiKmssMg from "./ai/KnowledgeBaseManagement.vue";
import AiModelMg from "./ai/ModelManagement.vue";
import AiSkillToolMg from "./ai/SkillToolManagement.vue";
import AiGroupChatMg from "./ai/GroupChatManagement.vue";
import MyMessages from "./MyMessages.vue";
import MyAIChat from "./ai/MyAIChat.vue";
import MyGroupChat from "./ai/MyGroupChat.vue";
import MyAITasks from "./ai/MyAITasks.vue";
import MyAgentList from "./ai/MyAgentList.vue";
import MyAgentMemories from "./ai/MyAgentMemories.vue";
import OpenAICompatibleKey from "./ai/OpenAICompatibleKey.vue";
import MyTokenUsage from "./ai/MyTokenUsage.vue";
import TokenUsageManagement from "./ai/TokenUsageManagement.vue";
import TokenQuotaManagement from "./ai/TokenQuotaManagement.vue";
import SkillCallLog from "./ai/SkillCallLog.vue";
import PositionManagement from "./organizational/PositionManagement.vue";
import DepartmentManagement from "./organizational/DepartmentManagement.vue";
import TenantManagement from "./TenantManagement.vue";
import CodeGenerator from "./CodeGenerator.vue";
import MyFeedback from "./feedback/MyFeedback.vue";
import FeedbackManagement from "./system/FeedbackManagement.vue";
import KevinDashboard from "./kevinDashboard.vue";
import UserProfile from "./UserProfile.vue";
import ChatRoom from "./ai/ChatRoom.vue";
const router = useRouter();

const collapsed = ref(false);
const selectedKeys = ref(["dashboard"]);
const openKeys = ref(["user-management"]);

// 标签页相关
const openTabs = ref([]);
const activeTabKey = ref('');

// 页面浏览模式：single=单页面模式（SPA内部标签页），tab=标签页模式（新浏览器标签页打开）
const pageMode = ref('tab');

// 路由key到组件的映射
const routeComponentMap = {
  'dashboard': KevinDashboard,
  'user-list': UserList,
  'user-role': UserRole,
  'user-permission': PermissionMg,
  'system-dic': DicConfig,
  'system-announcement': SystemAnnouncement,
  'log-management': HttpLogMg,
  'oslog': OSLogMG,
  'ai-appsmg': AiAppsMg,
  'ai-promptsmg': AiPromptsMg,
  'ai-kmssmg': AiKmssMg,
  'ai-modelmg': AiModelMg,
  'ai-skilltoolmg': AiSkillToolMg,
  'ai-groupchatmg': AiGroupChatMg,
  'ai-tokenusage': TokenUsageManagement,
  'ai-tokenquota': TokenQuotaManagement,
  'ai-skillcalllog': SkillCallLog,
  'my-message': MyMessages,
  'my-ai-chat': MyAIChat,
  'my-group-chat': MyGroupChat,
  'my-ai-chat-room': ChatRoom,
  'my-ai-tasks': MyAITasks,
  'my-ai-agents': MyAgentList,
  'my-ai-memories': MyAgentMemories,
    'my-openai-compatible-key': OpenAICompatibleKey,
  'my-ai-token-usage': MyTokenUsage,
    'my-feedback': MyFeedback,
    'system-feedback': FeedbackManagement,
  'organizational-position': PositionManagement,
  'organizational-department': DepartmentManagement,
  'system-tenant': TenantManagement,
  'system-code-generator': CodeGenerator,
  'handleUserInfo': UserProfile,
};

// 计算当前活动的标签页
const activeTab = computed(() => {
  return openTabs.value.find(tab => tab.key === activeTabKey.value);
});

// 根据key获取组件
const getComponentByKey = (key) => {
  return routeComponentMap[key] || null;
};

// 获取组件props：key 取标签页 refreshKey（刷新按钮生效且父组件无关重渲染不重挂子组件）
const getComponentProps = (key) => {
  const tab = openTabs.value.find((t) => t.key === key);
  return {
    key: `tab_${key}_${tab ? tab.refreshKey : Date.now()}`,
  };
};

// 页面标题映射
const pageTitleMap = {
  'user-list': '用户列表',
  'user-role': '角色管理',
  'user-permission': '权限管理',
  'system-dic': '系统配置',
  'system-announcement': '系统公告',
  'log-management': '日志管理',
  'oslog': '关键数据变动日志',
  'ai-appsmg': '智能体管理',
  'ai-promptsmg': '提示词管理',
  'ai-kmssmg': '知识库管理',
  'ai-modelmg': '模型配置管理',
  'ai-skilltoolmg': 'AI技能工具管理',
  'ai-groupchatmg': '智能体群聊管理',
  'ai-tokenusage': 'Token消耗统计',
  'ai-tokenquota': '用户额度管理',
  'ai-skillcalllog': '技能调用日志',
  'my-message': '我的消息',
  'my-ai-chat': '我的AI对话',
  'my-group-chat': '我的群聊',
  'my-ai-tasks': '我的AI自动任务',
  'my-ai-chat-room': '智能体聊天室',
  'my-ai-agents': '我的可用智能体',
  'my-ai-memories': '我的智能体记忆',
    'my-openai-compatible-key': 'OpenAI 对接密钥',
  'my-ai-token-usage': '我的Token消耗',
  'my-feedback': '优化建议',
  'system-feedback': '优化建议管理',
  'organizational-position': '岗位管理',
  'organizational-department': '部门管理',
  'system-tenant': '租户管理',
  'system-code-generator': '代码生成器',
  'dashboard': '首页',
  'handleUserInfo': '个人中心',
};

// 打开标签页
const openTab = (key, title) => {
  // 如果页面已经打开，则激活并刷新
  const existingTab = openTabs.value.find(tab => tab.key === key);
  if (existingTab) {
    activeTabKey.value = key;
    // 刷新页面
    refreshTab(key);
    return;
  }

  // 添加新标签页
  const newTab = {
    key: key,
    title: title,
    closable: true,
    cacheKey: routeComponentMap[key] || key,
    refreshKey: Date.now()
  };
  openTabs.value.push(newTab);
  activeTabKey.value = key;
};

// 关闭标签页
const closeTab = (key) => {
  const index = openTabs.value.findIndex(tab => tab.key === key);
  if (index === -1) return;

  // 如果关闭的是当前激活的标签，切换到上一个或下一个
  if (activeTabKey.value === key) {
    const nextTab = openTabs.value[index + 1] || openTabs.value[index - 1];
    if (nextTab) {
      activeTabKey.value = nextTab.key;
      // 路由到下一个页面
      router.push(getRoutePath(nextTab.key));
    } else {
      activeTabKey.value = '';
    }
  }

  // 移除标签页
  openTabs.value.splice(index, 1);
};

// 路由key到路径的映射
const routePathMap = {
  'user-list': '/home/user/list',
  'user-role': '/home/user/role',
  'user-permission': '/home/user/permission',
  'system-dic': '/home/system/dic',
  'system-announcement': '/home/system/announcement',
  'log-management': '/home/system/log',
  'oslog': '/home/system/oslog',
  'ai-appsmg': '/home/aimanagement/aiappsmg',
  'ai-promptsmg': '/home/aimanagement/aipromptsmg',
  'ai-kmssmg': '/home/aimanagement/aikmssmg',
  'ai-modelmg': '/home/aimanagement/aimodelmg',
  'ai-skilltoolmg': '/home/aimanagement/aiskilltoolmg',
  'ai-groupchatmg': '/home/aimanagement/aigroupchatmg',
  'ai-tokenusage': '/home/aimanagement/aitokenusage',
  'ai-tokenquota': '/home/aimanagement/aitokenquota',
  'ai-skillcalllog': '/home/aimanagement/aiskillcalllog',
  'my-message': '/home/my/message',
  'my-ai-chat': '/home/my/ai-chat',
  'my-group-chat': '/home/my/group-chat',
  'my-ai-tasks': '/home/my/ai-tasks',
  'my-ai-agents': '/home/my/ai-agents',
  'my-ai-memories': '/home/my/ai-memories',
    'my-openai-compatible-key': '/home/my/openai-compatible-key',
  'my-ai-token-usage': '/home/my/ai-token-usage',
  'my-feedback': '/home/my/feedback',
  'system-feedback': '/home/system/feedback',
  'my-ai-chat-room': '/home/my/ai-chat-room',
  'organizational-position': '/home/position/management',
  'organizational-department': '/home/department/management',
  'system-tenant': '/home/system/tenant',
  'system-code-generator': '/home/system/code-generator',
  'handleUserInfo': '/home/user/profile',
};

// 根据key获取路由路径
const getRoutePath = (key) => {
  return routePathMap[key] || '/home';
};

// 根据路由路径获取菜单key（反向映射，用于新标签页加载时同步菜单选中状态）
const getRouteKey = (path) => {
  if (path === '/home' || path === '/home/') return 'dashboard';
  for (const [key, value] of Object.entries(routePathMap)) {
    if (value === path) return key;
  }
  return 'dashboard';
};

// 刷新单个标签页
const refreshTab = (key) => {
  const tab = openTabs.value.find(t => t.key === key);
  if (tab) {
    // 更新refreshKey来触发组件重新渲染
    tab.refreshKey = Date.now();
    activeTabKey.value = key;
  }
};

// 关闭其他标签页
const closeOtherTabs = (key) => {
  openTabs.value = openTabs.value.filter(tab => tab.key === key || !tab.closable);
  activeTabKey.value = key;
};

// 关闭所有标签页
const closeAllTabs = () => {
  openTabs.value = openTabs.value.filter(tab => !tab.closable);
  activeTabKey.value = '';
};

// Tab点击事件
const handleTabClick = (key) => {
  activeTabKey.value = key;
  router.push(getRoutePath(key));
};

// 监听路由变化：单页面（内部标签页）模式下，子组件内 router.push 跳转时同步激活对应内部标签页
watch(
  () => router.currentRoute.value.fullPath,
  () => {
    if (pageMode.value !== 'single') return;
    const routeKey = getRouteKey(router.currentRoute.value.path);
    if (routeKey && routeKey !== activeTabKey.value) {
      const title = pageTitleMap[routeKey] || routeKey;
      openTab(routeKey, title);
    }
  }
);

const currentTheme = ref("theme-simple-white");

const menuTheme = computed(() => {
  return currentTheme.value === "theme-simple-white" ? "light" : "dark";
});

// 用户信息
const userInfo = reactive({
  name: "管理员",
  avatar: hedeImage,
});

const noReadCount = ref(0);
const isFullScreen = ref(false);
// 是否处于代登录态（判定唯一依据：originToken 非空），onMounted 中初始化
const isSwitchLogin = ref(false);

const toggleFullScreen = () => {
  if (!document.fullscreenElement) {
    document.documentElement.requestFullscreen();
    isFullScreen.value = true;
  } else {
    if (document.exitFullscreen) {
      document.exitFullscreen();
      isFullScreen.value = false;
    }
  }
};

const fetchNoReadCount = async () => {
  try {
    const response = await GetMyNoReadCount();
    if (response.code === 200) {
      noReadCount.value = response.data || 0;
    }
  } catch (error) {
    console.error("获取未读消息数量失败:", error);
  }
};

// ==== 消息通知弹窗：SignalR 推送后右侧弹出，倒计时由子组件内部 tick，可点已读 ====
const msgNotifies = ref([]);
let msgSignalR = null;
const MSG_NOTIFY_MAX = 3;

// 移除弹窗（子组件卸载时自行清理内部定时器）
const removeMsgNotify = (notify) => {
  const index = msgNotifies.value.indexOf(notify);
  if (index !== -1) {
    msgNotifies.value.splice(index, 1);
  }
};

// 收到推送：入列，倒计时由子组件内部维护
const onMsgNotify = (msg) => {
  let data = null;
  try {
    data = typeof msg === "string" ? JSON.parse(msg) : msg;
  } catch (e) {
    console.warn("消息通知解析失败", msg);
    return;
  }
  if (!data || !data.id) return;
  if (msgNotifies.value.length >= MSG_NOTIFY_MAX) {
    msgNotifies.value.shift();
  }
  noReadCount.value += 1;
  msgNotifies.value.push(data);
};

// 子组件已读成功后：只减未读数（查看场景弹窗保留，由子组件决定关闭时机）
const onReadNotify = () => {
  noReadCount.value = Math.max(0, noReadCount.value - 1);
};

// 常驻消息通知连接：组名=当前用户Id，后端只推给在线连接
const openMsgConnection = () => {
  if (msgSignalR) {
    try { msgSignalR.stop(); } catch (e) { /* ignore */ }
    msgSignalR = null;
  }
  const token = localStorage.getItem("token");
  if (!token) return;
  const apiBase = process.env.VUE_APP_API_BASE_URL || "";
  msgSignalR = new signalR.HubConnectionBuilder()
    .withUrl(`${apiBase}/api/MySignalRHub?Authorization=${encodeURIComponent(token)}`, {
      headers: { Authorization: `Bearer ${token}` },
    })
    .withAutomaticReconnect()
    .build();
  msgSignalR.keepAliveIntervalInMilliseconds = 12e4;
  msgSignalR.serverTimeoutInMilliseconds = 24e4;
  msgSignalR.on("msgNotify", onMsgNotify);
  msgSignalR.start().catch((err) => {
    console.warn("消息通知 SignalR 连接失败", err);
  });
};

// 用户权限列表
const userPermissions = ref([]);

// 权限检查函数
const hasPermission = (permission) => {
  if (!permission) return true;
  // 安全默认：没有权限数据时不显示任何菜单，需要重新登录获取权限
  if (!userPermissions.value || userPermissions.value.length === 0) return false;
  return userPermissions.value.includes(permission);
};

// 菜单列表
const menuList = ref([
  {
    key: 'dashboard',
    title: '首页',
    icon: DashboardOutlined,
    permission: 'Menu/Home',
    children: [
      { key: 'dashboard', title: '首页', permission: 'Menu/Home/Index', icon: DashboardOutlined }
    ]
  },
  {
    key: 'my',
    title: '我的',
    icon: RobotOutlined,
    permission: 'Menu/MyMenu',
    children: [
      { key: 'my-message', title: '我的消息', permission: 'Menu/MyMenu/MyMessage', icon: MessageOutlined },
      { key: 'my-ai-chat', title: '我的AI对话', permission: 'Menu/MyMenu/MyAiChat', icon: RobotOutlined },
      { key: 'my-group-chat', title: '我的群聊', permission: 'Menu/MyMenu/MyGroupChats', icon: TeamOutlined },
      { key: 'my-ai-chat-room', title: '智能体聊天室', permission: 'Menu/MyMenu/MyAiChat', icon: MessageOutlined },
      { key: 'my-ai-tasks', title: '我的AI自动任务', permission: 'Menu/MyMenu/MyAiTasks', icon: ScheduleOutlined },
      { key: 'my-ai-agents', title: '我的可用智能体', permission: 'Menu/MyMenu/MyAiAgents', icon: AppstoreOutlined },
      { key: 'my-openai-compatible-key', title: 'OpenAI 对接密钥', permission: 'Menu/MyMenu/MyOpenAICompatibleKey', icon: KeyOutlined },
      { key: 'my-ai-token-usage', title: '我的Token消耗', permission: 'Menu/MyMenu/MyTokenUsage', icon: PieChartOutlined },
      { key: 'my-ai-memories', title: '我的智能体记忆', permission: 'Menu/MyMenu/MyAiMemories', icon: BookOutlined },
      { key: 'my-feedback', title: '优化建议', permission: 'Menu/MyMenu/MyFeedback', icon: CommentOutlined }
    ]
  },
  {
    key: 'aimanagement',
    title: 'AI管理',
    icon: GitlabOutlined,
    permission: 'Menu/AIManagement',
    children: [
      { key: 'ai-appsmg', title: '智能体管理', permission: 'Menu/AIManagement/AIAppsManagement', icon: RobotOutlined },
      { key: 'ai-promptsmg', title: '提示词管理', permission: 'Menu/AIManagement/AIPromptsManagement', icon: FileTextOutlined },
      { key: 'ai-kmssmg', title: '知识库管理', permission: 'Menu/AIManagement/AIKmssManagement', icon: BookOutlined },
      { key: 'ai-modelmg', title: '模型配置管理', permission: 'Menu/AIManagement/AIModelManagement', icon: SettingOutlined },
      { key: 'ai-skilltoolmg', title: 'AI技能工具管理', permission: 'Menu/AIManagement/AISkillToolManagement', icon: ToolOutlined },
      { key: 'ai-groupchatmg', title: '智能体群聊管理', permission: 'Menu/AIManagement/AIGroupChatManagement', icon: TeamOutlined },
      { key: 'ai-tokenusage', title: 'Token消耗统计', permission: 'Menu/AIManagement/AITokenUsage', icon: PieChartOutlined },
      { key: 'ai-tokenquota', title: '用户额度管理', permission: 'Menu/AIManagement/AIUserTokenQuota', icon: WalletOutlined },
      { key: 'ai-skillcalllog', title: '技能调用日志', permission: 'Menu/AIManagement/AISkillCallLog', icon: AuditOutlined }
    ]
  },
  {
    key: 'organizational-management',
    title: '组织架构',
    icon: UserOutlined,
    permission: 'Menu/OrganizationalManagement',
    children: [
      { key: 'organizational-position', title: '岗位管理', permission: 'Menu/OrganizationalManagement/PositionManagement', icon: AuditOutlined },
      { key: 'organizational-department', title: '部门管理', permission: 'Menu/OrganizationalManagement/DepartmentManagement', icon: TeamOutlined }
    ]
  },
  {
    key: 'user-management',
    title: '用户管理',
    icon: UserOutlined,
    permission: 'Menu/UserManagement',
    children: [
      { key: 'user-list', title: '用户列表', permission: 'Menu/UserManagement/UserList', icon: UserOutlined },
      { key: 'user-role', title: '角色管理', permission: 'Menu/UserManagement/UserRole', icon: SafetyOutlined },
      { key: 'user-permission', title: '权限管理', permission: 'Menu/UserManagement/UserPermission', icon: KeyOutlined }
    ]
  },
  {
    key: 'system-settings',
    title: '系统管理',
    icon: SettingOutlined,
    permission: 'Menu/SystemSettings',
    children: [
      { key: 'system-announcement', title: '系统公告', permission: 'Menu/SystemSettings/SystemAnnouncement', icon: NotificationOutlined },
      { key: 'system-dic', title: '系统配置', permission: 'Menu/SystemSettings/SystemDic', icon: SettingOutlined },
      { key: 'system-tenant', title: '租户管理', permission: 'Menu/SystemSettings/SystemTenant', icon: BankOutlined },
      { key: 'system-code-generator', title: '代码生成器', permission: 'Menu/SystemSettings/SystemCodeGenerator', icon: CodeOutlined },
      { key: 'log-management', title: '日志管理', permission: 'Menu/SystemSettings/LogManagement', icon: FileTextOutlined }, 
      { key: 'oslog', title: '关键数据变动日志', permission: 'Menu/SystemSettings/OsLog', icon: HistoryOutlined },
      { key: 'system-feedback', title: '优化建议管理', permission: 'Menu/SystemSettings/SystemFeedback', icon: SolutionOutlined }
    ]
  }
]);

// 切换主题
const switchTheme = (theme) => {
  currentTheme.value = `theme-${theme}`;
  // 保存主题选择到本地存储
  localStorage.setItem("app-theme", theme);
};

// 切换页面浏览模式
const switchPageMode = (mode) => {
  pageMode.value = mode;
  localStorage.setItem('page-mode', mode);

  if (mode === 'single') {
    // 切换到单页面模式时，将当前路由对应的页面作为内部标签页打开
    const currentPath = router.currentRoute.value.path;
    const routeKey = getRouteKey(currentPath);
    const title = pageTitleMap[routeKey] || routeKey;
    openTab(routeKey, title);
  } else {
    // 切换到标签页模式时，清空内部标签页
    openTabs.value = [];
    activeTabKey.value = '';
  }
};

// 菜单点击事件
const handleMenuClick = ({ key }) => {
  selectedKeys.value = [key];

  // 标签页模式：在新浏览器标签页中打开
  if (pageMode.value === 'tab') {
    window.open(getRoutePath(key), '_blank');
    return;
  }

  // 单页面模式：使用内部标签页
  const title = pageTitleMap[key] || key;
  openTab(key, title);
  router.push(getRoutePath(key));
};

// 退出登录
const handleLogout = async () => {
  console.log("用户退出登录");
  try {
    // 通知后端拉黑当前 token，使旧 token 立即失效
    await logout();
  } catch (e) {
    // 后端退出失败（如网络异常）不阻塞本地清理
  }
  await localStorage.removeItem("token");
  await localStorage.removeItem("user");
await localStorage.removeItem("UserPermissions");
  // 代登录态退出时同步清理 origin 快照（非代登录态这三个 key 本就不存在，行为不变）
  localStorage.removeItem("originToken");
  localStorage.removeItem("originUser");
  localStorage.removeItem("originUserPermissions");
  router.push("/login");
};
// 返回原账号：拉黑代登录 token → 恢复 origin 快照 → 清 origin key → 整页回 /home
const handleBackToOrigin = async () => {
  const originToken = localStorage.getItem('originToken');
  const originUser = localStorage.getItem('originUser');
  const originUserPermissions = localStorage.getItem('originUserPermissions');
  try {
    // 通知后端拉黑代登录 token，失败不阻塞本地恢复
    await logout();
  } catch (e) {
    // 后端退出失败（如网络异常）不阻塞本地清理
  }
  if (originToken) {
    // 快照存在：原样字符串恢复原账号凭证（不解析重组）
    localStorage.setItem('token', originToken);
    localStorage.setItem('user', originUser);
    localStorage.setItem('UserPermissions', originUserPermissions);
    localStorage.removeItem('originToken');
    localStorage.removeItem('originUser');
    localStorage.removeItem('originUserPermissions');
    // 整页 reload 重建权限菜单（菜单在 onMounted 读 localStorage，禁 router.push）
    window.location.href = '/home';
  } else {
    // 快照缺失兜底（异常态）：清全部登录 key 回登录页
    localStorage.removeItem('token');
    localStorage.removeItem('user');
    localStorage.removeItem('UserPermissions');
    message.error('未找到原账号凭证，请重新登录');
    router.push('/login');
  }
};
// 个人中心
const handleUserInfo = () => {
  selectedKeys.value = ["handleUserInfo"];

  // 标签页模式：在新浏览器标签页中打开
  if (pageMode.value === 'tab') {
    window.open('/home/user/profile', '_blank');
    return;
  }

  // 单页面模式：使用内部标签页
  openTab("handleUserInfo", "个人中心");
  router.push("/home/user/profile");
};
const ALLOWED_THEMES = ["enterprise", "blackblue", "default", "green", "purple", "darkblue", "simple-white"];

onMounted(() => {
  // 初始化代登录态标识（账号名旁「代登录」标识与「返回我的账号」入口依赖此值）
  isSwitchLogin.value = !!localStorage.getItem('originToken');

  const savedTheme = localStorage.getItem("app-theme");
  if (savedTheme && ALLOWED_THEMES.includes(savedTheme)) {
    currentTheme.value = `theme-${savedTheme}`;
  } else {
    currentTheme.value = "theme-simple-white";
    localStorage.setItem("app-theme", "simple-white");
  }

  // 加载页面浏览模式，默认标签页模式
  const savedPageMode = localStorage.getItem('page-mode');
  pageMode.value = savedPageMode === 'single' ? 'single' : 'tab';

  // 根据当前路由同步菜单选中状态（新标签页打开时自动定位）
  const currentPath = router.currentRoute.value.path;
  const routeKey = getRouteKey(currentPath);
  selectedKeys.value = [routeKey];
  for (const menu of menuList.value) {
    if (menu.children && menu.children.some(child => child.key === routeKey)) {
      openKeys.value = [menu.key];
      break;
    }
  }

  // 单页面模式下，将当前路由对应的页面作为标签页打开
  if (pageMode.value === 'single') {
    const title = pageTitleMap[routeKey] || routeKey;
    openTab(routeKey, title);
  }

  const raw = localStorage.getItem("user");
  if (raw) {
    try {
      const response = JSON.parse(raw);
      if (response?.name) userInfo.name = response.name;
    } catch {
      /* ignore */
    }
  }
  const permissionsRaw = localStorage.getItem("UserPermissions");
  if (permissionsRaw) {
    try {
      const permissions = JSON.parse(permissionsRaw);
       const user = JSON.parse(raw);
      if (Array.isArray(permissions)) { 
         permissions.forEach((item, index) => { 
          permissions[index] = item.replace(String(user.tenantId+'/'), "");
        });     
        userPermissions.value = permissions;   
      }
    } catch {
      // 权限数据解析失败，清空权限（安全默认：不显示菜单，需重新登录）
      console.warn('权限数据解析失败，请重新登录');
      userPermissions.value = [];
    }
  } else {
    // 没有权限数据，清空权限（安全默认：不显示菜单，需重新登录）
    userPermissions.value = [];
  }

  fetchNoReadCount();

  // 常驻监听消息推送，收到后侧边弹出通知
  openMsgConnection();

  document.addEventListener('fullscreenchange', () => {
    isFullScreen.value = !!document.fullscreenElement;
  });
});

onBeforeUnmount(() => {
  if (msgSignalR) {
    try { msgSignalR.stop(); } catch (e) { /* ignore */ }
    msgSignalR = null;
  }
  msgNotifies.value = [];
});
</script>

