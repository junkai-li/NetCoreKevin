<template>
  <div class="ai-tasks-container">
    <div class="page-header">
      <h2 class="page-title">我的AI自动任务</h2>
      <p class="page-description">管理和监控您的AI自动任务：支持暂停（暂停后不再执行，可随时恢复）</p>
    </div>

    <a-card :bordered="false" class="task-card">
      <div class="card-header">
        <a-space :size="12">
          <a-button type="primary" @click="refreshTasks" :loading="loading">
            <ReloadOutlined />
            刷新任务
          </a-button>
          <a-button type="primary" ghost @click="openAddModal">
            <PlusOutlined />
            新增任务
          </a-button>
          <a-input-search
            v-model:value="searchKey"
            placeholder="按任务名称搜索"
            style="width: 260px"
            allow-clear
            @search="handleSearch"
          />
          <a-select v-model:value="stateFilter" style="width: 130px" @change="handleStateChange">
            <a-select-option value="">全部状态</a-select-option>
            <a-select-option value="running">运行中</a-select-option>
            <a-select-option value="paused">已暂停</a-select-option>
          </a-select>
        </a-space>
      </div>

      <a-table
        :columns="columns"
        :data-source="taskList"
        :loading="loading"
        :pagination="pagination"
        row-key="id"
        :scroll="{ x: 'max-content' }"
        @change="handleTableChange"
      >
        <template #bodyCell="{ column, record }">
          <template v-if="column.key === 'app'">
            {{ appNameMap[String(record.appId)] || '—' }}
          </template>
          <template v-else-if="column.key === 'type'">
            <a-tag :color="record.taskType === 'cron' ? 'blue' : (record.taskType === 'range' ? 'cyan' : 'purple')">
              {{ record.taskType === 'cron' ? '周期性' : (record.taskType === 'range' ? '按日期' : '一次性') }}
            </a-tag>
          </template>
          <template v-else-if="column.key === 'state'">
            <a-tag v-if="record.isExecuted" color="default">{{ record.taskType === 'range' ? '已结束' : '已执行' }}</a-tag>
            <a-tag v-else :color="record.isPaused ? 'orange' : 'green'">
              {{ record.isPaused ? '已暂停' : '运行中' }}
            </a-tag>
          </template>
          <template v-else-if="column.key === 'cron'">
            <span v-if="record.taskType === 'range'">{{ formatRangeRule(record) }}</span>
            <span v-else>{{ record.cron }}</span>
          </template>
          <template v-else-if="column.key === 'next'">
            {{ record.isExecuted ? (record.taskType === 'range' ? '已结束' : '已执行') : (record.isPaused ? '—（已暂停）' : (record.next || '—')) }}
          </template>
          <template v-else-if="column.key === 'last'">
            {{ record.last || '—' }}
          </template>
          <template v-else-if="column.key === 'actions'">
            <a-space :size="8">
              <a-button
                type="primary"
                size="small"
                @click="handleExecute(record.name)"
                :disabled="record.executing || record.isPaused || record.isExecuted"
              >
                <PlayCircleOutlined />
                {{ record.executing ? '执行中' : '执行' }}
              </a-button>
              <a-button
                size="small"
                @click="record.isPaused ? handleResume(record) : handlePause(record)"
                :loading="record.toggling"
                :disabled="record.isExecuted"
              >
                <template v-if="!record.isPaused"><PauseCircleOutlined /></template>
                <template v-else><CaretRightOutlined /></template>
                {{ record.isPaused ? '恢复' : '暂停' }}
              </a-button>
              <a-button
                size="small"
                @click="openEditModal(record)"
                :disabled="record.isPaused"
              >
                <EditOutlined />
                编辑
              </a-button>
              <a-button
                size="small"
                @click="openRunLogs(record)"
              >
                <HistoryOutlined />
                执行记录
              </a-button>
              <a-button
                size="small"
                danger
                @click="handleDelete(record.name)"
              >
                <DeleteOutlined />
                删除
              </a-button>
            </a-space>
          </template>
        </template>
      </a-table>

      <div v-if="taskList.length === 0 && !loading" class="empty-state">
        <a-empty description="暂无任务" />
      </div>
    </a-card>

    <!-- 新增/编辑任务弹窗 -->
    <a-modal
      v-model:visible="taskModal.visible"
      :title="taskModal.mode === 'add' ? '新增自动任务' : '编辑自动任务'"
      :confirm-loading="taskModal.saving"
      ok-text="保存"
      cancel-text="取消"
      width="560px"
      @ok="handleTaskSave"
    >
      <a-form :label-col="{ span: 5 }" :wrapper-col="{ span: 18 }">
        <a-form-item label="任务名称" required>
          <a-input v-model:value="taskModal.name" placeholder="如：每天早上九点AI资讯总结" :maxlength="50" />
        </a-form-item>
        <a-form-item label="任务类型" required>
          <a-radio-group v-model:value="taskModal.taskType">
            <a-radio value="cron">周期性</a-radio>
            <a-radio value="once">一次性</a-radio>
            <a-radio value="range">按日期</a-radio>
          </a-radio-group>
        </a-form-item>
        <template v-if="taskModal.taskType === 'cron'">
          <a-form-item label="执行周期" required>
            <a-select v-model:value="taskModal.preset" style="width: 100%">
              <a-select-option value="everyMinute">每分钟</a-select-option>
              <a-select-option value="every5Min">每5分钟</a-select-option>
              <a-select-option value="every30Min">每30分钟</a-select-option>
              <a-select-option value="hourly">每小时</a-select-option>
              <a-select-option value="daily">每天</a-select-option>
              <a-select-option value="weekly">每周</a-select-option>
              <a-select-option value="monthly">每月</a-select-option>
              <a-select-option value="custom">自定义</a-select-option>
            </a-select>
          </a-form-item>
          <a-form-item v-if="['daily', 'weekly', 'monthly'].includes(taskModal.preset)" label="执行时间" required>
            <a-time-picker v-model:value="taskModal.time" format="HH:mm" style="width: 120px" />
            <span v-if="taskModal.preset === 'weekly'" style="margin-left: 12px">
              <a-select v-model:value="taskModal.weekDay" style="width: 120px">
                <a-select-option :value="1">周一</a-select-option>
                <a-select-option :value="2">周二</a-select-option>
                <a-select-option :value="3">周三</a-select-option>
                <a-select-option :value="4">周四</a-select-option>
                <a-select-option :value="5">周五</a-select-option>
                <a-select-option :value="6">周六</a-select-option>
                <a-select-option :value="0">周日</a-select-option>
              </a-select>
            </span>
            <span v-else-if="taskModal.preset === 'monthly'" style="margin-left: 12px">
              <a-select v-model:value="taskModal.monthDay" style="width: 120px">
                <a-select-option v-for="d in 28" :key="d" :value="d">{{ d }}日</a-select-option>
              </a-select>
            </span>
          </a-form-item>
          <a-form-item v-if="taskModal.preset === 'custom'" label="Cron表达式" required>
            <a-input v-model:value="taskModal.customCron" placeholder="5字段格式，如：0 9 * * *" />
          </a-form-item>
        </template>
        <template v-else-if="taskModal.taskType === 'once'">
          <a-form-item label="执行时间" required>
            <a-date-picker
              v-model:value="taskModal.executeTime"
              show-time
              format="YYYY-MM-DD HH:mm"
              placeholder="选择执行时间（必须晚于当前时间）"
              style="width: 100%"
            />
          </a-form-item>
        </template>
        <template v-else>
          <a-form-item label="开始日期" required>
            <a-date-picker
              v-model:value="taskModal.rangeStartDate"
              format="YYYY-MM-DD"
              placeholder="选择开始日期"
              style="width: 100%"
            />
          </a-form-item>
          <a-form-item label="结束日期" required>
            <a-date-picker
              v-model:value="taskModal.rangeEndDate"
              format="YYYY-MM-DD"
              placeholder="选择结束日期"
              style="width: 100%"
            />
          </a-form-item>
          <a-form-item label="每天执行时间" required>
            <a-time-picker v-model:value="taskModal.rangeTime" format="HH:mm" style="width: 120px" />
            <span class="range-tip">区间内每天到点执行一次，结束日期后自动停止</span>
          </a-form-item>
        </template>
        <a-form-item label="智能体" required>
          <a-select
            v-model:value="taskModal.appId"
            placeholder="选择执行任务的智能体"
            style="width: 100%"
            :options="appOptions"
            show-search
            option-filter-prop="label"
          />
        </a-form-item>
        <a-form-item label="任务内容" required>
          <a-textarea
            v-model:value="taskModal.content"
            placeholder="一句话描述让智能体干什么，如：搜索并总结AI领域今日热门资讯"
            :rows="3"
            :maxlength="500"
          />
        </a-form-item>
      </a-form>
    </a-modal>

    <!-- 执行记录抽屉 -->
    <a-drawer
      v-model:visible="logDrawer.visible"
      :title="`执行记录：${logDrawer.task ? logDrawer.task.name : ''}`"
      width="680px"
    >
      <a-spin :spinning="logDrawer.loading">
        <a-list
          :data-source="logDrawer.list"
          item-layout="vertical"
          :pagination="{
            current: logDrawer.pagination.current,
            pageSize: logDrawer.pagination.pageSize,
            total: logDrawer.pagination.total,
            showTotal: (t) => `共 ${t} 条`,
            onChange: onLogPageChange,
          }"
        >
          <template #renderItem="{ item }">
            <a-list-item>
              <div class="log-item">
                <div class="log-head">
                  <a-tag :color="item.status === 'success' ? 'green' : 'red'">
                    {{ item.status === 'success' ? '成功' : '失败' }}
                  </a-tag>
                  <span class="log-time">{{ item.runTime }}</span>
                  <span v-if="item.durationSeconds != null" class="log-duration">
                    耗时 {{ formatDuration(item.durationSeconds) }}
                  </span>
                  <a-button
                    v-if="item.chatId && item.chatId !== '0'"
                    size="small"
                    type="link"
                    @click="goChatDetail(item.chatId)"
                  >
                    查看对话
                  </a-button>
                </div>
                <div
                  class="log-result"
                  :class="{ 'log-result-expanded': item._expanded }"
                >
                  {{ item.resultContent || '（无结果内容）' }}
                </div>
                <a-button
                  v-if="(item.resultContent || '').length > 150"
                  size="small"
                  type="link"
                  style="padding: 0"
                  @click="item._expanded = !item._expanded"
                >
                  {{ item._expanded ? '收起' : '展开完整内容' }}
                </a-button>
              </div>
            </a-list-item>
          </template>
          <template #empty>
            <a-empty description="暂无执行记录" />
          </template>
        </a-list>
      </a-spin>
    </a-drawer>
  </div>
</template>

<script setup>
import { ref, reactive, onMounted } from "vue";
import { message, Modal } from "ant-design-vue";
import { useRouter } from "vue-router";
import dayjs from "dayjs";
import {
  ReloadOutlined,
  PlusOutlined,
  PlayCircleOutlined,
  PauseCircleOutlined,
  CaretRightOutlined,
  EditOutlined,
  HistoryOutlined,
  DeleteOutlined,
} from "@ant-design/icons-vue";
import {
  getMyTaskPage,
  removeCronTask,
  triggerCronTask,
  pauseTask,
  resumeTask,
  addTask,
  updateTask,
  getTaskRunLogPage,
} from "../../api/ai/aitask";
import { getMyAIAppsALLList } from "../../api/ai/aiapps";

const router = useRouter();

const loading = ref(false);
const taskList = ref([]);
const searchKey = ref("");
const stateFilter = ref("");
const pagination = reactive({
  current: 1,
  pageSize: 20,
  total: 0,
  showSizeChanger: true,
  showTotal: (total) => `共 ${total} 条`,
});

const columns = [
  {
    title: "任务名称",
    dataIndex: "name",
    key: "name",
    width: 180,
    ellipsis: true,
  },
  {
    title: "智能体",
    key: "app",
    width: 140,
    ellipsis: true,
  },
  {
    title: "类型",
    key: "type",
    width: 90,
  },
  {
    title: "状态",
    key: "state",
    width: 90,
  },
  {
    title: "执行规则",
    dataIndex: "cron",
    key: "cron",
    width: 210,
    ellipsis: true,
  },
  {
    title: "下次执行时间",
    key: "next",
    width: 180,
    ellipsis: true,
  },
  {
    title: "上次执行时间",
    key: "last",
    width: 180,
    ellipsis: true,
  },
  {
    title: "任务内容",
    dataIndex: "content",
    key: "content",
    width: 220,
    ellipsis: true,
  },
  {
    title: "操作",
    key: "actions",
    width: 400,
    fixed: "right",
  },
];

const fetchTasks = async () => {
  loading.value = true;
  try {
    const response = await getMyTaskPage({
      searchKey: searchKey.value || "",
      state: stateFilter.value || "",
      pageNum: pagination.current,
      pageSize: pagination.pageSize,
    });
    if (response.code === 200 && response.isSuccess) {
      const data = response.data || {};
      taskList.value = (data.list || []).map((item) => ({
        ...item,
        executing: false,
        toggling: false,
      }));
      pagination.total = data.total || 0;
    } else {
      message.error(response.message || "获取任务列表失败");
    }
  } catch (error) {
    console.error("Failed to fetch tasks:", error);
    message.error("获取任务列表失败，请稍后重试");
  } finally {
    loading.value = false;
  }
};

const handleTableChange = (pag) => {
  pagination.current = pag.current;
  pagination.pageSize = pag.pageSize;
  fetchTasks();
};

const handleStateChange = () => {
  pagination.current = 1;
  fetchTasks();
};

const handleSearch = () => {
  pagination.current = 1;
  fetchTasks();
};

const refreshTasks = () => {
  fetchTasks();
};

const handleExecute = async (name) => {
  const task = taskList.value.find((t) => t.name === name);
  if (!task || task.executing) return;

  task.executing = true;
  try {
    const response = await triggerCronTask(name);
    // 包装器对 HTTP 200 恒返回 IsSuccess=true，实际结果在 data 里，必须校验 data === true
    if (response.code === 200 && response.isSuccess && response.data === true) {
      message.success("任务执行成功");
      await fetchTasks();
    } else {
      message.error(response.message || "执行任务失败");
    }
  } catch (error) {
    console.error("Failed to execute task:", error);
    message.error("执行任务失败，请稍后重试");
  } finally {
    task.executing = false;
  }
};

const handlePause = async (task) => {
  if (task.toggling) return;
  Modal.confirm({
    title: "确认暂停该任务？",
    content: `暂停后「${task.name}」将不再自动执行，任务配置保留，可随时在列表中恢复。`,
    okText: "暂停",
    cancelText: "取消",
    onOk: async () => {
      task.toggling = true;
      try {
        const response = await pauseTask(task.name);
        if (response.code === 200 && response.isSuccess && response.data === true) {
          message.success("任务已暂停");
          await fetchTasks();
        } else {
          message.error(response.message || "暂停任务失败");
        }
      } catch (error) {
        console.error("Failed to pause task:", error);
        message.error("暂停任务失败，请稍后重试");
      } finally {
        task.toggling = false;
      }
    },
  });
};

const handleResume = async (task) => {
  if (task.toggling) return;
  task.toggling = true;
  try {
    const response = await resumeTask(task.name);
    if (response.code === 200 && response.isSuccess && response.data === true) {
      message.success("任务已恢复执行");
      await fetchTasks();
    } else {
      message.error(response.message || "恢复任务失败");
    }
  } catch (error) {
    console.error("Failed to resume task:", error);
    message.error("恢复任务失败，请稍后重试");
  } finally {
    task.toggling = false;
  }
};

const handleDelete = async (name) => {
  try {
    const response = await removeCronTask(name);
    if (response.code === 200 && response.isSuccess && response.data === true) {
      message.success("任务删除成功");
      await fetchTasks();
    } else {
      message.error((typeof response.data === "string" && response.data) || response.message || "删除任务失败");
    }
  } catch (error) {
    console.error("Failed to delete task:", error);
    message.error("删除任务失败，请稍后重试");
  }
};

// 智能体下拉数据
const appOptions = ref([]);
const appNameMap = reactive({});

const fetchApps = async () => {
  try {
    const response = await getMyAIAppsALLList();
    if (response && response.code === 200 && Array.isArray(response.data)) {
      appOptions.value = response.data.map((app) => ({ label: app.name, value: String(app.id) }));
      response.data.forEach((app) => {
        appNameMap[String(app.id)] = app.name;
      });
    }
  } catch (error) {
    console.error("Failed to load AI apps:", error);
  }
};

// 新增/编辑任务弹窗
const taskModal = reactive({
  visible: false,
  saving: false,
  mode: "add",
  id: 0,
  name: "",
  oldName: "",
  taskType: "cron",
  preset: "daily",
  time: null,
  weekDay: 1,
  monthDay: 1,
  customCron: "",
  executeTime: null,
  rangeStartDate: null,
  rangeEndDate: null,
  rangeTime: null,
  appId: undefined,
  content: "",
});

const openAddModal = () => {
  Object.assign(taskModal, {
    visible: true,
    saving: false,
    mode: "add",
    id: 0,
    name: "",
    oldName: "",
    taskType: "cron",
    preset: "daily",
    time: dayjs().hour(9).minute(0).second(0),
    weekDay: 1,
    monthDay: 1,
    customCron: "",
    executeTime: null,
    rangeStartDate: null,
    rangeEndDate: null,
    rangeTime: dayjs().hour(9).minute(0).second(0),
    appId: undefined,
    content: "",
  });
};

const openEditModal = (record) => {
  taskModal.visible = true;
  taskModal.saving = false;
  taskModal.mode = "edit";
  taskModal.id = record.id || 0;
  taskModal.name = record.name || "";
  taskModal.oldName = record.name || "";
  taskModal.taskType = record.taskType === "once" ? "once" : (record.taskType === "range" ? "range" : "cron");
  taskModal.content = record.content || "";
  taskModal.appId = record.appId ? String(record.appId) : undefined;
  taskModal.time = dayjs().hour(9).minute(0).second(0);
  taskModal.rangeStartDate = null;
  taskModal.rangeEndDate = null;
  taskModal.rangeTime = dayjs().hour(9).minute(0).second(0);
  if (taskModal.taskType === "cron") {
    // 已保存的 cron 原样回填到自定义输入框，可修改后重新保存
    taskModal.preset = "custom";
    taskModal.customCron = record.cron || "";
  } else if (taskModal.taskType === "range") {
    taskModal.preset = "daily";
    const parsedStart = dayjs(record.startTime);
    const parsedEnd = dayjs(record.endTime);
    if (parsedStart.isValid()) {
      taskModal.rangeStartDate = parsedStart.startOf("day");
      taskModal.rangeTime = parsedStart;
    }
    if (parsedEnd.isValid()) {
      taskModal.rangeEndDate = parsedEnd.startOf("day");
    }
  } else {
    taskModal.preset = "daily";
    const parsed = dayjs(record.next, "YYYY-MM-DD HH:mm");
    taskModal.executeTime = parsed.isValid() ? parsed : dayjs(record.next);
  }
};

// 按日期任务在表格中的执行规则展示：2026-12-28 ~ 2026-12-31 每天 08:00
const formatRangeRule = (record) => {
  const s = record.startTime || "";
  const e = record.endTime || "";
  if (s.length < 16 || e.length < 16) return record.cron || "按日期任务";
  return `${s.slice(0, 10)} ~ ${e.slice(0, 10)} 每天 ${s.slice(11, 16)}`;
};

// 按所选周期预设拼装 5 字段 cron 表达式
const buildCronExpression = () => {
  const p = taskModal.preset;
  if (p === "everyMinute") return "* * * * *";
  if (p === "every5Min") return "*/5 * * * *";
  if (p === "every30Min") return "*/30 * * * *";
  if (p === "hourly") return "0 * * * *";
  const t = taskModal.time && taskModal.time.isValid() ? taskModal.time : dayjs().hour(9).minute(0).second(0);
  if (p === "daily") return `${t.minute()} ${t.hour()} * * *`;
  if (p === "weekly") return `${t.minute()} ${t.hour()} * * ${taskModal.weekDay}`;
  if (p === "monthly") return `${t.minute()} ${t.hour()} ${taskModal.monthDay} * *`;
  return (taskModal.customCron || "").trim();
};

const handleTaskSave = async () => {
  const m = taskModal;
  if (!m.name || !m.name.trim()) {
    message.warning("请输入任务名称");
    return;
  }
  if (!m.appId) {
    message.warning("请选择智能体");
    return;
  }
  if (!m.content || !m.content.trim()) {
    message.warning("请输入任务内容");
    return;
  }
  let cron = "";
  let executeTime = "";
  let startTime = "";
  let endTime = "";
  if (m.taskType === "cron") {
    cron = buildCronExpression();
    if (!cron) {
      message.warning("请填写Cron表达式");
      return;
    }
  } else if (m.taskType === "range") {
    if (!m.rangeStartDate || !m.rangeStartDate.isValid()) {
      message.warning("请选择开始日期");
      return;
    }
    if (!m.rangeEndDate || !m.rangeEndDate.isValid()) {
      message.warning("请选择结束日期");
      return;
    }
    const t = m.rangeTime && m.rangeTime.isValid() ? m.rangeTime : dayjs().hour(9).minute(0).second(0);
    const start = m.rangeStartDate
      .startOf("day")
      .hour(t.hour())
      .minute(t.minute())
      .second(0)
      .millisecond(0);
    const end = m.rangeEndDate
      .startOf("day")
      .hour(t.hour())
      .minute(t.minute())
      .second(0)
      .millisecond(0);
    if (!start.isAfter(dayjs())) {
      message.warning("开始日期时间必须晚于当前时间");
      return;
    }
    if (end.isBefore(start)) {
      message.warning("结束日期不能早于开始日期");
      return;
    }
    if (end.diff(start, "day") + 1 > 366) {
      message.warning("日期区间最长支持 366 天");
      return;
    }
    startTime = start.format("YYYY-MM-DD HH:mm");
    endTime = end.format("YYYY-MM-DD HH:mm");
  } else {
    if (!m.executeTime || !m.executeTime.isValid()) {
      message.warning("请选择执行时间");
      return;
    }
    if (!m.executeTime.isAfter(dayjs())) {
      message.warning("执行时间必须晚于当前时间");
      return;
    }
    executeTime = m.executeTime.format("YYYY-MM-DD HH:mm");
  }
  m.saving = true;
  try {
    const payload = {
      id: m.id || 0,
      name: m.name.trim(),
      oldName: m.oldName || "",
      taskType: m.taskType,
      cron,
      executeTime,
      startTime,
      endTime,
      // AI 上下文快照（AIShareInfoDto JSON）：与后端全局 JSON 约定一致（snake_case + long 字符串），只传绑定智能体ID，后端用智能体配置补全其余上下文
      taskData: JSON.stringify({ ai_apps_id: String(m.appId) }),
      content: m.content.trim(),
    };
    const response = m.mode === "add" ? await addTask(payload) : await updateTask(payload);
    if (response.code === 200 && response.isSuccess && response.data === true) {
      message.success(m.mode === "add" ? "任务添加成功" : "任务更新成功");
      taskModal.visible = false;
      await fetchTasks();
    } else {
      message.error((typeof response.data === "string" && response.data) || response.message || (m.mode === "add" ? "添加任务失败" : "更新任务失败"));
    }
  } catch (error) {
    console.error("Failed to save task:", error);
    message.error(m.mode === "add" ? "添加任务失败，请稍后重试" : "更新任务失败，请稍后重试");
  } finally {
    m.saving = false;
  }
};

// 执行记录抽屉
const logDrawer = reactive({
  visible: false,
  task: null,
  list: [],
  loading: false,
  pagination: { current: 1, pageSize: 10, total: 0 },
});

const openRunLogs = (record) => {
  logDrawer.task = record;
  logDrawer.pagination.current = 1;
  logDrawer.visible = true;
  fetchRunLogs();
};

const fetchRunLogs = async () => {
  if (!logDrawer.task) return;
  logDrawer.loading = true;
  try {
    const response = await getTaskRunLogPage({
      taskConfigId: logDrawer.task.id,
      pageNum: logDrawer.pagination.current,
      pageSize: logDrawer.pagination.pageSize,
    });
    if (response.code === 200 && response.isSuccess) {
      const data = response.data || {};
      logDrawer.list = data.list || [];
      logDrawer.pagination.total = data.total || 0;
    } else {
      message.error(response.message || "获取执行记录失败");
    }
  } catch (error) {
    console.error("Failed to fetch run logs:", error);
    message.error("获取执行记录失败，请稍后重试");
  } finally {
    logDrawer.loading = false;
  }
};

const onLogPageChange = (page, pageSize) => {
  logDrawer.pagination.current = page;
  logDrawer.pagination.pageSize = pageSize;
  fetchRunLogs();
};

const formatDuration = (seconds) => {
  const s = Number(seconds || 0);
  if (s < 60) return `${s.toFixed(1)}秒`;
  return `${(s / 60).toFixed(1)}分钟`;
};

// AI 对话详情：直接跳转到"我的对话"页面，以只读模式打开对应对话（与聊天界面保持一致）
const goChatDetail = (chatId) => {
  router.push({ name: "MyAIChat", query: { chatId: String(chatId), readonly: "1" } });
};

onMounted(() => {
  fetchTasks();
  fetchApps();
});
</script>

<style scoped>
.ai-tasks-container {
  padding: 24px;
}

.page-header {
  margin-bottom: 24px;
}

.page-title {
  font-size: 20px;
  font-weight: 600;
  color: rgba(0, 0, 0, 0.88);
  margin: 0 0 8px;
}

.page-description {
  font-size: 14px;
  color: rgba(0, 0, 0, 0.45);
  margin: 0;
}

.task-card {
  background: #fff;
  border-radius: 8px;
  box-shadow: 0 1px 2px rgba(0, 0, 0, 0.03);
}

.card-header {
  display: flex;
  justify-content: flex-start;
  margin-bottom: 16px;
  padding-bottom: 16px;
  border-bottom: 1px solid #f0f0f0;
}

.empty-state {
  padding: 40px 0;
  text-align: center;
}

.range-tip {
  margin-left: 12px;
  color: rgba(0, 0, 0, 0.45);
  font-size: 12px;
}

:deep(.ant-table-thead > tr > th) {
  background: #fafafa;
  color: rgba(0, 0, 0, 0.88);
  border-bottom: 1px solid #f0f0f0;
}

:deep(.ant-table-tbody > tr:hover > td) {
  background: rgba(22, 119, 255, 0.04);
}

:deep(.ant-btn-primary) {
  background: var(--accent);
  border-color: var(--accent);
}

/* ghost 主按钮：全局 buttons.css 用 !important 把背景刷成主题色，与 antd ghost 的主题色文字同色导致文字隐形，这里恢复透明背景+主题色文字 */
:deep(.ant-btn-background-ghost.ant-btn-primary) {
  background: transparent !important;
  border-color: var(--accent) !important;
  color: var(--accent) !important;
}

:deep(.ant-btn-background-ghost.ant-btn-primary:hover),
:deep(.ant-btn-background-ghost.ant-btn-primary:focus) {
  background: var(--accent) !important;
  color: #fff !important;
}

:deep(.ant-btn-primary:hover) {
  background: var(--accent-hover);
  border-color: var(--accent-hover);
}

.log-item {
  width: 100%;
}

.log-head {
  display: flex;
  align-items: center;
  gap: 12px;
  margin-bottom: 8px;
}

.log-time {
  color: rgba(0, 0, 0, 0.45);
  font-size: 13px;
}

.log-duration {
  color: rgba(0, 0, 0, 0.45);
  font-size: 13px;
}

.log-result {
  color: rgba(0, 0, 0, 0.75);
  font-size: 13px;
  line-height: 1.6;
  white-space: pre-wrap;
  word-break: break-all;
  /* 内容多时默认截断为 3 行，避免把列表撑成一大坨；点击"展开完整内容"可看全文 */
  display: -webkit-box;
  -webkit-line-clamp: 3;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.log-result-expanded {
  display: block;
  -webkit-line-clamp: unset;
  overflow: visible;
}
</style>
