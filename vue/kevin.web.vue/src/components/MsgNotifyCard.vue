<template>
  <div class="msg-notify-item">
    <div class="msg-notify-countdown">
      <div class="msg-notify-countdown-bar" :style="{ width: (countdown / NOTIFY_TTL) * 100 + '%' }"></div>
      <span class="msg-notify-countdown-text">
        <template v-if="showFull">
          <span class="msg-notify-countdown-num">已读</span>
        </template>
        <template v-else>
          <span class="msg-notify-countdown-num">{{ countdown }}</span> 秒后自动关闭
        </template>
      </span>
    </div>
    <div class="msg-notify-title">
      <div class="msg-notify-title-left">
        <a-tag class="msg-notify-type" :color="msgTypeInfo(notify.sysMsgType).color">{{ msgTypeInfo(notify.sysMsgType).text }}</a-tag>
        <a-tag v-if="notify.appName" class="msg-notify-app">{{ notify.appName }}</a-tag>
        <span class="msg-notify-title-text">{{ notify.title || '新消息' }}</span>
      </div>
      <CloseOutlined class="msg-notify-close" @click="emit('close')" />
    </div>
    <div class="msg-notify-content" :class="{ truncated: isOverLimit && !showFull, expanded: showFull }">
      {{ displayContent }}
      <div v-if="isOverLimit && !showFull" class="msg-notify-content-fade"></div>
    </div>
    <div class="msg-notify-footer">
      <a-button v-if="isOverLimit && !showFull" type="primary" size="small" :loading="reading" @click="handleRead">查看</a-button>
      <a-button v-else-if="showFull" size="small" @click="emit('close')">关闭</a-button>
      <a-button v-else type="primary" size="small" :loading="reading" @click="handleRead">已读</a-button>
    </div>
  </div>
</template>

<script setup>
/* global defineProps, defineEmits */
import { ref, computed, onMounted, onBeforeUnmount } from "vue";
import { CloseOutlined } from "@ant-design/icons-vue";
import { message } from "ant-design-vue";
import { readMessage } from "@/api/message";

const props = defineProps({
  notify: { type: Object, required: true },
});

// expired：倒计时结束；read：已读成功；close：手动关闭
const emit = defineEmits(["expired", "read", "close"]);

const NOTIFY_TTL = 10;
const CONTENT_LIMIT = 100; // 内容超过 100 字截断隐藏，点击查看展开
const countdown = ref(NOTIFY_TTL);
const reading = ref(false);
const showFull = ref(false);
let timer = null;

// 消息类型文案与标签色（与后端 MessageType 枚举一致：1公告 2私人私信 3系统消息 4系统私信 6AI消息）
const MSG_TYPE_MAP = {
  1: { text: '公司公告', color: 'volcano' },
  2: { text: '私人私信', color: 'blue' },
  3: { text: '系统消息', color: 'orange' },
  4: { text: '系统私信', color: 'purple' },
  6: { text: 'AI消息', color: 'green' },
};
const msgTypeInfo = (type) => MSG_TYPE_MAP[type] || { text: '消息', color: 'default' };

// 内容是否超过截断阈值
const isOverLimit = computed(() => (props.notify.messageContent || '').length > CONTENT_LIMIT);

// 展示内容：未展开且超长时截断，否则全量
const displayContent = computed(() => {
  const content = props.notify.messageContent || '';
  if (showFull.value || content.length <= CONTENT_LIMIT) return content;
  return content.slice(0, CONTENT_LIMIT) + '…';
});

const stopTimer = () => {
  if (timer) {
    clearInterval(timer);
    timer = null;
  }
};

// 倒计时只在子组件内部 tick，不触发父组件与兄弟卡片重渲染
onMounted(() => {
  timer = setInterval(() => {
    countdown.value -= 1;
    if (countdown.value <= 0) {
      stopTimer();
      emit("expired");
    }
  }, 1000);
});

onBeforeUnmount(() => {
  stopTimer();
});

const handleRead = async () => {
  if (reading.value) return;
  reading.value = true;
  try {
    const response = await readMessage(props.notify.id);
    if (response.code === 200) {
      emit("read");
      if (isOverLimit.value) {
        // 已读并展开完整内容，停止倒计时，等用户看完手动关闭
        showFull.value = true;
        stopTimer();
      } else {
        // 短内容已读即关闭
        emit("close");
      }
    } else {
      message.error("标记已读失败");
    }
  } catch (e) {
    message.error("标记已读失败");
  } finally {
    reading.value = false;
  }
};
</script>
