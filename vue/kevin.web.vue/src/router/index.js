import { createRouter, createWebHistory } from 'vue-router';
import KevinLogin from '@/pages/kevinLogin.vue';
import Home from '@/pages/kevinHome.vue';
import Dashboard from '@/pages/kevinDashboard.vue';
import UserList from '@/pages/UserList.vue';
import UserRole from '@/pages/UserRole.vue';
import UserProfile from '@/pages/UserProfile.vue';
import UnderDevelopment from '@/pages/UnderDevelopment.vue';
import PermissionMg from '@/pages/PermissionMg.vue'; 
import HttpLogMg from '@/pages/HttpLog.vue'; 
import OSLogMG from '@/pages/OSLog.vue';   
import ChatRoom from '@/pages/ai/ChatRoom.vue';
// 消息管理相关页面
import SystemAnnouncement from '@/pages/SystemAnnouncement.vue';
import MyMessages from '@/pages/MyMessages.vue';
import DicConfig from '@/pages/DicMg.vue';
// 代码生成器页面
import CodeGenerator from '@/pages/CodeGenerator.vue';
// AI管理相关页面
import AiAppsMg from '@/pages/ai/AgentManagement.vue';
import AiPromptsMg from '@/pages/ai/PromptManagement.vue';
import AiKmssMg from '@/pages/ai/KnowledgeBaseManagement.vue';
import AiModelMg from '@/pages/ai/ModelManagement.vue';
import AiSkillToolMg from '@/pages/ai/SkillToolManagement.vue';
import AiGroupChatMg from '@/pages/ai/GroupChatManagement.vue';
import MyAIChat from '@/pages/ai/MyAIChat.vue';
import MyGroupChat from '@/pages/ai/MyGroupChat.vue';
import MyAITasks from '@/pages/ai/MyAITasks.vue';
import MyAgentList from '@/pages/ai/MyAgentList.vue';
import MyAgentMemories from '@/pages/ai/MyAgentMemories.vue';
import OpenAICompatibleKey from '@/pages/ai/OpenAICompatibleKey.vue';
import MyTokenUsage from '@/pages/ai/MyTokenUsage.vue';
import TokenUsageManagement from '@/pages/ai/TokenUsageManagement.vue';
import TokenQuotaManagement from '@/pages/ai/TokenQuotaManagement.vue';
import SkillCallLog from '@/pages/ai/SkillCallLog.vue';
//组织架构相关页面
import PositionManagement from '@/pages/organizational/PositionManagement.vue';
import DepartmentManagement from '@/pages/organizational/DepartmentManagement.vue';
// 租户管理页面
import TenantManagement from '@/pages/TenantManagement.vue';
// 优化建议反馈页面
import MyFeedback from '@/pages/feedback/MyFeedback.vue';
import FeedbackManagement from '@/pages/system/FeedbackManagement.vue';

const routes = [
  {
    path: '/',
    redirect: '/login'
  },
  {
    path: '/login',
    name: 'Login',
    component: KevinLogin
  },
  {
    path: '/home',
    name: 'Home',
    component: Home,
    meta: { requiresAuth: true },
    children: [
      {
        path: '',
        name: 'Dashboard',
        component: Dashboard
      },
      {
        path: 'user/list',
        name: 'UserList',
        component: UserList
      },
      {
        path: 'user/role',
        name: 'UserRole',
        component: UserRole
      },
      {
        path: 'user/profile',
        name: 'UserProfile',
        component: UserProfile
      },
      {
        path: 'user/permission',
        name: 'PermissionMg',
        component: PermissionMg
      },
      {
        path: 'system/dic',
        name: 'dicConfig',
        component: DicConfig
      },
      {
        path: 'system/log',
        name: 'HttpLogMg',
        component: HttpLogMg
      },
      {
        path: 'system/oslog',
        name: 'OSLogMG',
        component: OSLogMG
      },
      {
        path: 'system/announcement',
        name: 'SystemAnnouncement',
        component: SystemAnnouncement
      },
      {
        path: 'system/tenant',
        name: 'TenantManagement',
        component: TenantManagement
      },
      {
        path: 'system/code-generator',
        name: 'CodeGenerator',
        component: CodeGenerator
      },
      {
        path: 'system/feedback',
        name: 'FeedbackManagement',
        component: FeedbackManagement
      },
      {
        path: 'my/message',
        name: 'MyMessages',
        component: MyMessages
      },
        {
        path: 'my/ai-chat',
        name: 'MyAIChat',
        component: MyAIChat
      },
      {
        path: 'my/group-chat',
        name: 'MyGroupChat',
        component: MyGroupChat
      },
      {
        path: 'my/ai-chat-room',
        name: 'ChatRoom',
        component: ChatRoom
      },
      {
        path: 'my/ai-tasks',
        name: 'MyAITasks',
        component: MyAITasks
      },
      {
        path: 'my/ai-agents',
        name: 'MyAgentList',
        component: MyAgentList
      },
      {
        path: 'my/ai-memories',
        name: 'MyAgentMemories',
        component: MyAgentMemories
      },
      {
        path: 'my/openai-compatible-key',
        name: 'OpenAICompatibleKey',
        component: OpenAICompatibleKey
      },
      {
        path: 'my/ai-token-usage',
        name: 'MyTokenUsage',
        component: MyTokenUsage
      },
      {
        path: 'my/feedback',
        name: 'MyFeedback',
        component: MyFeedback
      },
      {
        path: 'underdevelopment',
        name: 'UnderDevelopment',
        component: UnderDevelopment
      },
      {
        path: 'aimanagement',
        name: 'aimanagement',
        component: UnderDevelopment
      },
        {
        path: 'aimanagement/aiappsmg',
        name: 'aiappsmg',
        component: AiAppsMg
      },
        {
        path: 'aimanagement/aipromptsmg',
        name: 'aipromptsmg',
        component: AiPromptsMg
      },
        {
        path: 'aimanagement/aikmssmg',
        name: 'aikmssmg',
        component: AiKmssMg // 替换为实际的知识库管理页面
      },
        {
        path: 'aimanagement/aimodelmg',
        name: 'aimodelmg',
        component: AiModelMg
      },
      {
        path: 'aimanagement/aiskilltoolmg',
        name: 'aiskilltoolmg',
        component: AiSkillToolMg
      },
      {
        path: 'aimanagement/aigroupchatmg',
        name: 'aigroupchatmg',
        component: AiGroupChatMg
      },
      {
        path: 'aimanagement/aitokenusage',
        name: 'aitokenusage',
        component: TokenUsageManagement
      },
      {
        path: 'aimanagement/aitokenquota',
        name: 'aitokenquota',
        component: TokenQuotaManagement
      },
      {
        path: 'aimanagement/aiskillcalllog',
        name: 'aiskillcalllog',
        component: SkillCallLog
      },
      {
        path: 'position/management',
        name: 'positionManagement',
        component: PositionManagement
      }  ,{
        path: 'department/management',
        name: 'departmentManagement',
        component: DepartmentManagement
      }  
    ]
  } 
];

const router = createRouter({
  history: createWebHistory(),
  routes
});

// 添加路由守卫
router.beforeEach((to, from, next) => {
  const requiresAuth = to.matched.some(record => record.meta.requiresAuth);
  const isAuthenticated = localStorage.getItem('token');

  if (requiresAuth && !isAuthenticated) {
    next('/login');
  } else if (to.path === '/login' && isAuthenticated) {
    next('/home');
  } else {
    next();
  }
});

export default router;