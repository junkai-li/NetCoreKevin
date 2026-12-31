<template>
  <div class="ai-chat-container">
    <div class="chat-page">
      <!-- 左侧对话列表（Octop 侧栏式：紧凑行 + hover ⋮ 菜单） -->
      <div class="chat-sidebar">
        <div class="session-header">
          <h3 class="session-title">对话中心</h3>
          <button class="session-add-btn" title="新建对话" @click="() => showAgentSelectionModal()">
            <PlusOutlined />
          </button>
        </div>
        <div class="session-list">
          <div v-if="loadingConversations" class="session-loading">加载对话中…</div>
          <template v-else>
            <div
              v-for="group in groupedConversations"
              :key="group.label"
              class="session-group"
            >
              <div class="session-group-title">{{ group.label }}</div>
              <div
              v-for="item in group.items"
              :key="item.id"
              class="session-row"
              :class="{ active: item.id === activeConversationId }"
              @click="selectConversation(item)"
            >
              <template v-if="renamingId === item.id">
                <input
                  class="session-name-input"
                  v-model="renameDraft"
                  @click.stop
                  @keyup.enter="commitSessionRename"
                  @keyup.esc="renamingId = null"
                  @blur="commitSessionRename"
                />
              </template>
              <template v-else>
                <div class="session-row-title">
                  <PushpinFilled v-if="pinnedIds.includes(item.id)" class="session-row-pin" />
                  <span class="session-row-text">{{ item.title || "新对话" }}</span>
                </div>
                <a-dropdown :trigger="['click']" placement="bottomRight">
                  <button class="session-row-more" @click.stop aria-label="更多操作">
                    <MoreOutlined />
                  </button>
                  <template #overlay>
                    <a-menu @click="({ key }) => onSessionMenu(key, item)">
                      <a-menu-item key="pin">{{ pinnedIds.includes(item.id) ? '取消置顶' : '置顶' }}</a-menu-item>
                      <a-menu-item key="rename">重命名</a-menu-item>
                      <a-menu-item key="delete">删除对话</a-menu-item>
                    </a-menu>
                  </template>
                </a-dropdown>
              </template>
            </div>
            </div>
            <div v-if="visibleConversations.length === 0" class="session-empty">暂无对话，点右上角 + 开始</div>
          </template>
        </div>
      </div>

      <!-- 右侧聊天区（Octop 式：标题栏 + 960 中轴列） -->
      <div class="chat-main">
        <div class="chat-title-bar" v-if="activeConversation">
          <div class="chat-title-left">
            <button
              v-if="isReadonly"
              class="chat-title-back-btn"
              title="返回"
              @click="goBackFromReadonly"
            >
              <ArrowLeftOutlined />
              <span>返回</span>
            </button>
            <template v-if="!titleEditing">
              <h1 class="chat-title-text">{{ activeConversation.title || "新对话" }}</h1>
              <button v-if="!isReadonly" class="chat-title-edit-btn" title="重命名（仅本地生效，刷新后恢复服务端标题）" @click="startTitleEdit">
                <EditOutlined />
              </button>
              <span v-if="activeConversation.appId" class="chat-title-agent">{{ getAiAppName(activeConversation.appId) }}</span>
              <a-tag v-if="isReadonly" color="orange">只读</a-tag>
            </template>
            <input
              v-else
              ref="titleInputRef"
              class="chat-title-input"
              v-model="titleDraft"
              @keyup.enter="commitTitleRename"
              @keyup.esc="cancelTitleRename"
              @blur="commitTitleRename"
            />
          </div>
          <div class="chat-title-right" v-if="!isReadonly">
            <a-tooltip title="删除该对话">
              <button class="chat-title-more-btn" @click="deleteConversation(activeConversation.id)">
                <DeleteOutlined />
              </button>
            </a-tooltip>
          </div>
        </div>

        <div class="chat-content">
          <!-- 欢迎页：未选中对话时展示 -->
          <div class="welcome" v-if="!activeConversation">
            <div class="welcome-inner">
              <div class="welcome-logo"><RobotOutlined /></div>
              <h2 class="welcome-title">你好，我是 <span class="welcome-agent-mention">AI 助手</span></h2>
              <p class="welcome-subtitle">新建一个对话，或从左侧选择已有会话开始聊天</p>
              <a-button type="primary" @click="() => showAgentSelectionModal()" class="welcome-new-chat">
                <template #icon>
                  <PlusOutlined />
                </template>
                新建对话
              </a-button>
              <div class="quick-section" v-if="aiApps.length > 0">
                <div class="quick-section-title">用智能体开始</div>
                <div class="quick-cards">
                  <button
                    v-for="app in aiApps.slice(0, 6)"
                    :key="app.value"
                    class="quick-card"
                    @click="showAgentSelectionModal(app.value)"
                  >
                    <span class="quick-card-icon"><RobotOutlined /></span>
                    <span class="quick-card-body">
                      <span class="quick-card-title">{{ app.label }}</span>
                      <span class="quick-card-desc">与该智能体开启新对话</span>
                    </span>
                  </button>
                </div>
              </div>
            </div>
          </div>

          <div v-else class="message-list" ref="messagesContainer" @click="handleMessageImgClick">
            <div v-if="hasMoreMessages" class="history-load-more">
              <LoadingOutlined v-if="loadingMessages" />
              <span>{{ loadingMessages ? "正在加载更早的消息…" : "向上滚动加载更早的消息" }}</span>
            </div>
            <div class="message-list-inner">
              <div
                v-for="message in messages"
                :key="message.id"
                class="message-row"
                :class="message.isSend === true ? 'row-user' : 'row-ai'"
              >
                <div class="msg-avatar">
                  <!-- antd 图标集里没有实心人像，用户头像自己画一个填充式 glyph -->
                  <svg v-if="message.isSend === true" class="avatar-user-glyph" viewBox="0 0 24 24" aria-hidden="true">
                    <circle cx="12" cy="7" r="4" fill="currentColor" />
                    <path d="M3.6 20.2c0-4.3 3.77-7.2 8.4-7.2s8.4 2.9 8.4 7.2z" fill="currentColor" />
                  </svg>
                  <RobotOutlined v-else class="avatar-ai-glyph" />
                </div>
                <div class="msg-col">
                  <div class="msg-bubble" :class="message.isSend === true ? 'bubble-user' : 'bubble-ai'">
                    <!-- AI 消息 content 是原始 markdown（含 ![generated](url) 文生图链接），走 renderMarkdown 转 HTML 后 v-html 渲染；用户消息保持原样 -->
                    <div class="msg-text" v-if="message.isSend === false && !isVoiceMode" v-html="renderMarkdown(message.content)"></div>
                    <div class="msg-text" v-else-if="message.isSend === true" v-html="message.content"></div>
                  </div>
                  <!-- 站内预览/公开文件入口：工具返回固定 JSON 后在此展示，预览走右侧抽屉，公开链接新标签打开 -->
                  <div v-if="message.isSend === false && messageFilePreviews(message.aiToolsContent).length" class="msg-file-previews">
                    <div v-for="(pf, pi) in messageFilePreviews(message.aiToolsContent)" :key="'pf-' + pi" class="msg-file-preview-item">
                      <FileTextOutlined class="msg-file-preview-icon" />
                      <span class="msg-file-preview-name" :title="pf.fileName">{{ pf.fileName }}</span>
                      <a v-if="pf.url" class="msg-file-preview-btn" :href="pf.url" target="_blank" rel="noopener noreferrer">
                        <ExportOutlined /> 打开
                      </a>
                      <button v-else type="button" class="msg-file-preview-btn" @click="openFilePreview(pf)">
                        <EyeOutlined /> 预览
                      </button>
                    </div>
                  </div>
                  <!-- AI 语音条 -->
                  <div
                    v-if="isVoiceMode && message.isSend === false && message.content"
                    class="voice-msg-bar"
                  >
                    <div class="voice-msg-left" @click.stop="playAIVoice(message)">
                      <SoundOutlined class="voice-msg-icon" />
                      <div :class="['voice-msg-wave', { playing: isSpeaking && currentSpeakingMsgId === message.id }]">
                        <span v-for="i in 8" :key="i" class="voice-wave-bar" :style="{ animationDelay: (i * 0.1) + 's' }"></span>
                      </div>
                      <span v-if="isSpeaking && currentSpeakingMsgId === message.id" class="voice-msg-duration">播放中...</span>
                    </div>
                  </div>
                  <!-- 语音模式 + 转文字：文字显示在语音条下方 -->
                  <div v-if="isVoiceMode && showTextInVoiceMode && message.isSend === false && message.content" class="msg-text voice-expanded-text" v-html="renderMarkdown(message.content)"></div>
                  <a-collapse v-if="message.aiReasoningContent" class="message-collapse" ghost :default-active-key="expandedReasoning ? ['reasoning'] : []">
                    <a-collapse-panel key="reasoning" header="思考过程">
                      <div class="collapse-content">
                        <div v-if="message.aiReasoningContent.length > 350">{{ truncateContent(message.aiReasoningContent) }}<a @click="showDetailModal('思考过程详情', message.aiReasoningContent)">点击查看详情</a></div>
                        <div v-else>{{ message.aiReasoningContent }}</div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <a-collapse v-if="message.aiToolsContent" class="message-collapse" ghost :default-active-key="expandedTools ? ['tools'] : []">
                    <a-collapse-panel key="tools" header="工具调用">
                      <div class="collapse-content">
                        <template v-if="toolLogs(message.aiToolsContent).length">
                          <!-- 每个工具一个手风琴：头部只占一行（序号+名称+状态），点开才看参数与结果 -->
                          <a-collapse ghost class="tool-log-collapse" :bordered="false">
                            <template v-for="(item, i) in visibleToolLogs(message.aiToolsContent)" :key="'tool-' + i">
                              <a-collapse-panel v-if="item.type === 'call'" :key="'tool-' + i">
                                <template #header>
                                  <span class="tool-log-index">{{ item.order }}</span>
                                  <span class="tool-log-name">{{ item.name }}</span>
                                  <span v-if="item.result !== null" class="tool-log-status ok">已返回</span>
                                  <span v-else-if="item.error" class="tool-log-status error">调用异常</span>
                                  <span v-else class="tool-log-status running">执行中…</span>
                                </template>
                                <div class="tool-log-row"><span class="tool-log-label">参数</span><span class="tool-log-value">{{ item.args || '（无）' }}</span></div>
                                <div class="tool-log-row" v-if="item.result !== null">
                                  <span class="tool-log-label">结果</span>
                                  <span class="tool-log-value"><template v-if="item.result.length > 500">{{ truncateContent(item.result, 500) }}<a @click="showResultDetail(item.result)">点击查看详情</a></template><template v-else>{{ item.result }}</template></span>
                                </div>
                                <div class="tool-log-row" v-if="item.error || item.resultError"><span class="tool-log-label">异常</span><span class="tool-log-value tool-log-error">{{ item.error || item.resultError }}</span></div>
                              </a-collapse-panel>
                            </template>
                          </a-collapse>
                          <template v-for="(item, i) in visibleToolLogs(message.aiToolsContent)" :key="'text-' + i">
                            <div v-if="item.type !== 'call'" class="tool-log-text">{{ item.content }}</div>
                          </template>
                          <a v-if="toolLogs(message.aiToolsContent).filter(it => it.type === 'call').length > 10" class="tool-log-detail-link" @click="showDetailModal('工具调用详情', message.aiToolsContent)">查看全部工具调用（共 {{ toolLogs(message.aiToolsContent).filter(it => it.type === 'call').length }} 个）</a>
                        </template>
                        <div v-else>{{ message.aiToolsContent }}</div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <a-collapse v-if="message.fileNames && message.contentFileUrls" class="message-collapse" ghost>
                    <a-collapse-panel key="files" header="附件">
                      <div class="collapse-content file-list-content">
                        <template v-for="(file, index) in parseAttachmentList(message)" :key="index">
                          <div v-if="isAudioFile(file.name)" class="file-item">
                            <SoundOutlined />
                            <audio controls :src="file.url" class="audio-player"></audio>
                            <span class="file-name">{{ file.name }}</span>
                          </div>
                          <!-- 整行（图标+文件名）都是链接：名字过长换行后第二行同样可点 -->
                          <a
                            v-else-if="file.url"
                            class="file-item file-link"
                            :href="file.url"
                            target="_blank"
                            rel="noopener noreferrer"
                            :title="file.name"
                          >
                            <FileTextOutlined />
                            <span>{{ file.name }}</span>
                          </a>
                          <div v-else class="file-item">
                            <FileTextOutlined />
                            <span class="file-name">{{ file.name }}</span>
                          </div>
                        </template>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <a-collapse v-if="message.aIChatHistorysBindLogs && message.aIChatHistorysBindLogs.length > 0" class="message-collapse" ghost>
                    <a-collapse-panel key="logs" header="AI相关日志">
                      <div class="collapse-content">
                        <div v-for="(log, index) in message.aIChatHistorysBindLogs" :key="index" class="log-item">
                          <span class="log-type-tag">{{ getLogTypeName(log.logType) }}</span>
                          <template v-if="log.logContent && log.logContent.length > 200">
                            {{ truncateContent(log.logContent) }}<a @click="showDetailModal('AI相关日志详情', log.logContent)">点击查看详情</a>
                          </template>
                          <template v-else>{{ log.logContent }}</template>
                        </div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <!-- 推荐问题：后端二次问 AI 生成，实时走 recommendmsg 事件、历史从回复记录的绑定日志回显，点一下直接作为一轮提问发送 -->
                  <div v-if="message.isSend === false && message.id === lastAiReplyId && message.recommendQuestions && message.recommendQuestions.length && !isReadonly" class="recommend-questions">
                    <span
                      v-for="(q, qi) in message.recommendQuestions"
                      :key="qi"
                      class="recommend-chip"
                      @click="useRecommendQuestion(q)"
                    >{{ q }}</span>
                  </div>
                  <!-- 官方待办进度：最新一条 AI 回复上展示活跃批次待办（GetChatPlan 读落库明细，每轮回复后实时刷新）；
                       活跃批次=存在未完成项的批次，整批展示（完成划线）；批次全部完成后整批隐藏，不再跨轮叠加；
                       流式期间本轮回复还没入列，待办实时面板改挂在下方流式占位区（见流式气泡后的同名面板），这里让位避免双份 -->
                  <div v-if="message.isSend === false && !isSending && message.id === lastAiReplyId && activeBatchTodos.length" class="plan-todos">
                    <div class="plan-todos-title" :title="todosCollapsed ? '展开待办清单' : '收起待办清单'" @click="todosCollapsed = !todosCollapsed">
                      <DownOutlined :class="['plan-todos-arrow', { collapsed: todosCollapsed }]" />
                      执行计划（{{ activeBatchTodos.filter(t => t.isComplete).length }}/{{ activeBatchTodos.length }}）
                    </div>
                    <div v-show="!todosCollapsed" class="plan-todos-body">
                      <div v-for="todo in activeBatchTodos" :key="todo.todoId" :class="['plan-todo-item', { done: todo.isComplete }]">
                        <span class="plan-todo-check">{{ todo.isComplete ? '✓' : '○' }}</span>
                        <span class="plan-todo-text">{{ todo.title }}</span>
                      </div>
                    </div>
                  </div>
                  <!-- 计划操作条：仅最新一条计划回复显示；确认后以默认模式发送“开始执行计划”，调整则留在计划模式继续对话 -->
                  <div v-if="message.isSend === false && message.isPlan && message.id === latestPlanId && !isSending && !isReadonly" class="plan-actions">
                    <button class="plan-btn plan-btn-execute" @click="confirmPlanExecute()">
                      <PlayCircleOutlined /> 开始执行
                    </button>
                    <button class="plan-btn plan-btn-adjust" @click="adjustPlan">
                      <EditOutlined /> 调整计划
                    </button>
                  </div>
                  <!-- hover 操作行：默认隐藏，悬停消息行时出现；失败时的 ⚠ / ⟳ 常显；只读展示时整体隐藏 -->
                  <div class="msg-actions-row" v-if="!isReadonly">
                    <button class="msg-action-btn" title="复制" @click="copyMessageContent(message.content)">
                      <CopyOutlined />
                    </button>
                    <button v-if="message.isSend === true" class="msg-action-btn" title="编辑重发（回填输入框）" @click="quoteMessage(message)">
                      <EditOutlined />
                    </button>
                    <a-tooltip
                      v-if="isMsgFailed(message)"
                      :title="`发送失败：${failReasonBrief(message.failReason, 140)}`"
                      :overlay-style="{ maxWidth: '420px' }">
                      <button class="msg-action-btn always fail-detail-button" @click="showFailDetail(message)">
                        <ExclamationCircleFilled />
                      </button>
                    </a-tooltip>
                    <a-tooltip v-if="isMsgFailed(message)" :title="retryTitle(message)">
                      <button
                        class="msg-action-btn always retry-button"
                        :disabled="retryingMsgId === message.id"
                        @click="retryMessage(message)">
                        <LoadingOutlined v-if="retryingMsgId === message.id" />
                        <RedoOutlined v-else />
                      </button>
                    </a-tooltip>
                    <button
                      v-if="message.isSend === false && message.id === lastAiReplyId && !isSending"
                      class="msg-action-btn"
                      title="重新生成"
                      @click="regenerateLast">
                      <RedoOutlined />
                    </button>
                  </div>
                  <div class="msg-meta">
                    {{ formatTime(message.createdAt) }}
                    <span v-if="message.isSend === false && message.durationSeconds" class="token-count">耗时: {{ formatDuration(message.durationSeconds) }}</span>
                    <span v-if="message.totalTokenCount" class="token-count">消耗: {{ formatTokenCount(message.totalTokenCount) }} tokens</span>
                    <span v-if="tokenDetail(message)" class="token-count token-detail">{{ tokenDetail(message) }}</span>
                  </div>
                </div>
              </div>

              <!-- 流式生成占位：与普通 AI 消息同一套行式结构 -->
              <div v-if="isSending" class="message-row row-ai">
                <div class="msg-avatar">
                  <RobotOutlined class="avatar-ai-glyph thinking" />
                </div>
                <div class="msg-col">
                  <div class="thinking-dots">
                    <span></span><span></span><span></span>
                  </div>
                  <!-- 流式期间也走 renderMarkdown，让文生图 markdown 链接一到达就能实时渲染成 <img>，不用等流结束 -->
                  <div v-if="isSending && (!isVoiceMode || showTextInVoiceMode) && aimessage2" class="msg-bubble bubble-ai">
                    <div class="msg-text msg-text-stream" v-html="renderMarkdown(aimessage2)"></div>
                  </div>
                  <!-- 流式期间站内预览/公开文件入口：工具返回固定 JSON 后立即出现在流式气泡下方 -->
                  <div v-if="messageFilePreviews(aIToolsContentMsg).length" class="msg-file-previews">
                    <div v-for="(pf, pi) in messageFilePreviews(aIToolsContentMsg)" :key="'spf-' + pi" class="msg-file-preview-item">
                      <FileTextOutlined class="msg-file-preview-icon" />
                      <span class="msg-file-preview-name" :title="pf.fileName">{{ pf.fileName }}</span>
                      <a v-if="pf.url" class="msg-file-preview-btn" :href="pf.url" target="_blank" rel="noopener noreferrer">
                        <ExportOutlined /> 打开
                      </a>
                      <button v-else type="button" class="msg-file-preview-btn" @click="openFilePreview(pf)">
                        <EyeOutlined /> 预览
                      </button>
                    </div>
                  </div>
                  <!-- 流式期间的待办实时面板：本轮回复还没入列，待办挂在最新位置（流式气泡正下方），
                       plantodosmsg 推送实时更新进度；本轮结束后回复入列，面板自动切回消息上的同名面板 -->
                  <div v-if="activeBatchTodos.length" class="plan-todos plan-todos-stream">
                    <div class="plan-todos-title" :title="todosCollapsed ? '展开待办清单' : '收起待办清单'" @click="todosCollapsed = !todosCollapsed">
                      <DownOutlined :class="['plan-todos-arrow', { collapsed: todosCollapsed }]" />
                      执行计划（{{ activeBatchTodos.filter(t => t.isComplete).length }}/{{ activeBatchTodos.length }}）
                    </div>
                    <div v-show="!todosCollapsed" class="plan-todos-body">
                      <div v-for="todo in activeBatchTodos" :key="todo.todoId" :class="['plan-todo-item', { done: todo.isComplete }]">
                        <span class="plan-todo-check">{{ todo.isComplete ? '✓' : '○' }}</span>
                        <span class="plan-todo-text">{{ todo.title }}</span>
                      </div>
                    </div>
                  </div>
                  <!-- 流式播放中的语音条 -->
                  <div v-if="isVoiceMode && isSpeaking && streamingTtsActive" class="voice-msg-bar voice-msg-bar-streaming">
                    <div class="voice-msg-left">
                      <SoundOutlined class="voice-msg-icon" />
                      <div class="voice-msg-wave playing">
                        <span v-for="i in 8" :key="i" class="voice-wave-bar" :style="{ animationDelay: (i * 0.1) + 's' }"></span>
                      </div>
                      <span class="voice-msg-duration">播放中...</span>
                    </div>
                  </div>
                  <div class="msg-meta stream-status">{{ aimessage }}<span v-if="sendElapsedSeconds" class="token-count">已耗时: {{ sendElapsedSeconds }} 秒</span></div>
                  <a-collapse v-model:active-key="reasoningActiveKey" class="message-collapse" ghost v-if="aIReasoningContentMsg">
                    <a-collapse-panel key="reasoning" header="思考过程">
                      <div class="collapse-content">
                        <div v-if="aIReasoningContentMsg.length > 350">{{ truncateContent(aIReasoningContentMsg) }}<a @click="showDetailModal('思考过程详情', aIReasoningContentMsg)">点击查看详情</a></div>
                        <div v-else>{{ aIReasoningContentMsg }}</div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <a-collapse v-model:active-key="toolsActiveKey" class="message-collapse" ghost v-if="aIToolsContentMsg">
                    <a-collapse-panel key="tools" header="工具调用">
                      <div class="collapse-content">
                        <template v-if="toolLogs(aIToolsContentMsg).length">
                          <!-- 每个工具一个手风琴：头部只占一行（序号+名称+状态），点开才看参数与结果 -->
                          <a-collapse ghost class="tool-log-collapse" :bordered="false">
                            <template v-for="(item, i) in visibleToolLogs(aIToolsContentMsg)" :key="'tool-' + i">
                              <a-collapse-panel v-if="item.type === 'call'" :key="'tool-' + i">
                                <template #header>
                                  <span class="tool-log-index">{{ item.order }}</span>
                                  <span class="tool-log-name">{{ item.name }}</span>
                                  <span v-if="item.result !== null" class="tool-log-status ok">已返回</span>
                                  <span v-else-if="item.error" class="tool-log-status error">调用异常</span>
                                  <span v-else class="tool-log-status running">执行中…</span>
                                </template>
                                <div class="tool-log-row"><span class="tool-log-label">参数</span><span class="tool-log-value">{{ item.args || '（无）' }}</span></div>
                                <div class="tool-log-row" v-if="item.result !== null">
                                  <span class="tool-log-label">结果</span>
                                  <span class="tool-log-value"><template v-if="item.result.length > 500">{{ truncateContent(item.result, 500) }}<a @click="showResultDetail(item.result)">点击查看详情</a></template><template v-else>{{ item.result }}</template></span>
                                </div>
                                <div class="tool-log-row" v-if="item.error || item.resultError"><span class="tool-log-label">异常</span><span class="tool-log-value tool-log-error">{{ item.error || item.resultError }}</span></div>
                              </a-collapse-panel>
                            </template>
                          </a-collapse>
                          <template v-for="(item, i) in visibleToolLogs(aIToolsContentMsg)" :key="'text-' + i">
                            <div v-if="item.type !== 'call'" class="tool-log-text">{{ item.content }}</div>
                          </template>
                        </template>
                        <div v-else>{{ aIToolsContentMsg }}</div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                </div>
              </div>
            </div>
          </div>

        </div>

        <!-- 等待队列：流式期间不锁输入，新消息先排队，当前回复结束后自动逐条发送 -->
        <div class="queued-messages" v-if="queuedMessages.length > 0">
          <div class="queued-label">等待队列 {{ queuedMessages.length }}/{{ QUEUE_MAX_ITEMS }} · 当前回复结束后自动发送</div>
          <div v-for="(q, qi) in queuedMessages" :key="q.id" class="queued-item">
            <span class="queued-index">{{ qi + 1 }}</span>
            <span class="queued-text">{{ q.content }}</span>
            <span v-if="q.files.length" class="queued-files"><FileTextOutlined /> {{ q.files.length }}</span>
            <button class="queued-btn" title="取回编辑" @click="reclaimQueued(qi)">
              <EditOutlined />
            </button>
            <button class="queued-btn" title="删除" @click="removeQueued(qi)">
              <CloseOutlined />
            </button>
          </div>
        </div>

        <div class="chat-input" v-if="activeConversation && !isReadonly">
          <div class="input-wrapper">
            <!-- 本轮动态选择的知识库/Skill chips：内存态跨消息保留，单个×移除，可一键清空 -->
            <div v-if="selectedKmsItems.length > 0 || selectedSkillItems.length > 0 || selectedMcpItems.length > 0 || excludeDefaultKmss || excludeDefaultSkills" class="kms-skill-chips-bar">
              <span v-for="item in selectedKmsItems" :key="'kms-' + item.id" class="kms-skill-chip kms-chip">
                知识库·{{ item.name }}
                <CloseOutlined class="chip-remove" @click="removeSelectedKms(item.id)" />
              </span>
              <span v-for="item in selectedSkillItems" :key="'skill-' + item.id" class="kms-skill-chip skill-chip">
                技能·{{ item.name }}
                <CloseOutlined class="chip-remove" @click="removeSelectedSkill(item.id)" />
              </span>
              <span v-for="item in selectedMcpItems" :key="'mcp-' + item.id" class="kms-skill-chip mcp-chip">
                MCP·{{ item.name }}
                <CloseOutlined class="chip-remove" @click="removeSelectedMcp(item.id)" />
              </span>
              <span v-if="excludeDefaultKmss" class="kms-skill-chip exclude-chip">忽略默认知识库</span>
              <span v-if="excludeDefaultSkills" class="kms-skill-chip exclude-chip">忽略默认技能</span>
              <a class="chips-clear-all" @click="clearAllSelection">清空</a>
            </div>
            <!-- 本轮知识库/技能选择弹层 -->
            <ChatKmsSkillSelector
              v-model:open="selectorOpen"
              @esc-close="focusMsgInput"
              :kms-ids="selectedKmsIds"
              :skill-ids="selectedSkillIds"
              :mcp-ids="selectedMcpIds"
              :exclude-default-kmss="excludeDefaultKmss"
              :exclude-default-skills="excludeDefaultSkills"
              @confirm="handleSelectorConfirm"
            />
            <div v-if="uploadedFileList.length > 0" class="uploaded-files-bar">
              <a-tag
                v-for="(file, index) in uploadedFileList"
                :key="index"
                closable
                @close="removeUploadedFile(index)"
              >
                <a :href="file.url" target="_blank" download="{{ file.name }}" class="file-download-link">
                  <FileTextOutlined />
                  {{ file.name }}
                </a>
              </a-tag>
            </div>
            <div class="input-row">
              <!-- 文字输入框（仅语音模式关闭时显示）；流式期间不再锁定，回车入队 -->
              <a-textarea
                v-if="!isVoiceMode"
                v-model:value="newMessage"
                :placeholder="isSending ? '输入消息…（生成中，回车加入等待队列）' : '输入消息…（输入 / 选择本轮知识库与技能）'"
                class="msg-input"
                @pressEnter="handlePressEnter"
                @keydown="handleInputKeydown"
                :auto-size="{ minRows: 2, maxRows: 6 }"
                allow-clear
              />
              <!-- 语音模式: 录音预览 + 发送提示 -->
              <div v-if="isVoiceMode" class="voice-input-area">
                <!-- 录音中显示识别文字预览 -->
                <div v-if="isRecording || isRecognizing" class="voice-preview">
                  <span class="voice-preview-label">{{ isRecording ? '录音中...' : '正在识别...' }}</span>
                  <span class="voice-preview-text">{{ recognizedPreviewText || '...' }}</span>
                </div>
                <!-- 发送后提示 -->
                <div v-else-if="voiceSentHint" class="voice-sent-hint">
                  <CheckCircleFilled v-if="voiceSentHint.includes('已发送')" class="voice-sent-icon success" />
                  <InfoCircleFilled v-else class="voice-sent-icon warning" />
                  <span>{{ voiceSentHint }}</span>
                </div>
                <div v-else class="voice-hint-text">按住下方按钮开始说话，说完松开自动发送</div>
              </div>
            </div>
            <!-- 语音录制按钮（按住说话，松开自动发送） -->
            <div v-if="isVoiceMode" class="voice-recorder-area">
              <div class="voice-recorder-wrapper">
                <div
                  :class="['voice-record-btn', { recording: isRecording, recognizing: isRecognizing, disabled: isSending }]"
                  @mousedown="startRecording"
                  @mouseup="stopRecording"
                  @mouseleave="cancelRecording"
                  @touchstart.prevent="startRecording"
                  @touchend.prevent="stopRecording"
                  @touchcancel.prevent="cancelRecording"
                >
                  <AudioOutlined class="voice-record-icon" />
                  <span class="voice-record-text">{{ isRecording ? '松开 结束' : '按住 说话' }}</span>
                </div>
              </div>
              <div class="asr-provider-tag">{{ asrProviderLabel }}</div>
              <div v-if="isRecording || isRecognizing" class="recording-indicator">
                <span class="recording-dot" :class="{ recognizing: isRecognizing }"></span>
                <span class="recording-text">{{ isRecording ? '正在录音...' : '正在识别...' }}</span>
              </div>
            </div>
            <div class="actions-row">
              <div class="actions-left">
                <FileUpload
                  ref="fileUploadRef"
                  business="AIChat"
                  :key-value="activeConversationId || ''"
                  sign="chat"
                  :multiple="true"
                  :accept="'.txt,.pdf,.md,.ppt,.pptx,.docx,.html,.doc,.xls,.xlsx,.jpg,.jpeg,.png,.gif,.bmp,.webp,.svg,.mp3,.wav,.m4a,.ogg,.flac,.aac,.opus,.amr'"
                  :show-upload-list="false"
                  upload-button-text=""
                  @upload-success="handleFileUploadSuccess"
                  @upload-error="handleFileUploadError"
                />
                <!-- 知识库/技能选择入口：随时打开/关闭本轮挂载弹层 -->
                <a-tooltip placement="top">
                  <template #title>选择本轮知识库与技能</template>
                  <button
                    class="kms-skill-trigger-btn"
                    :class="{ active: selectedKmsItems.length > 0 || selectedSkillItems.length > 0 }"
                    @click="selectorOpen = !selectorOpen"
                  >
                    <BookOutlined />
                  </button>
                </a-tooltip>
                <!-- 上下文使用量：圆圈展示已用百分比，鼠标悬浮看明细（估算口径：未压缩历史 + 压缩摘要） -->
                <a-tooltip
                  v-if="contextUsage && contextUsage.maxTokens > 0"
                  placement="top"
                  :overlay-style="{ maxWidth: '400px' }"
                >
                  <template #title>
                    <div>上下文（含摘要）：{{ formatUsageToken(contextUsage.usedTokens) }} / {{ formatUsageToken(contextUsage.maxTokens) }} tokens</div>
                    <div>未压缩历史：约 {{ formatUsageToken(contextUsage.historyTokens) }} tokens（{{ contextUsagePercent }}%）</div>
                    <div>压缩摘要：约 {{ formatUsageToken(contextUsage.compactionTokens) }} tokens</div>
                    <div v-if="contextUsage.lastInputTokens">最近一次真实输入：{{ formatUsageToken(contextUsage.lastInputTokens) }} tokens</div>
                    <div v-if="contextUsage.triggerRatio > 0">使用率达到 {{ contextUsage.triggerRatio }}% 时自动压缩历史</div>
                    <div class="context-usage-tip">估算口径：1 字符≈0.6 Token，不含系统提示词与工具定义</div>
                  </template>
                  <div class="context-usage-ring">
                    <a-progress
                      type="circle"
                      status="normal"
                      :percent="contextUsagePercent"
                      :size="32"
                      :stroke-width="10"
                      :stroke-color="contextUsageColor"
                      :format="() => contextUsagePercent + '%'"
                    />
                  </div>
                </a-tooltip>
                <a-switch v-model:checked="isRecommendQuestion" class="recommend-question-switch">
                  <template #checkedChildren>推荐问题</template>
                  <template #unCheckedChildren>推荐问题</template>
                </a-switch>
                <!-- 会话工作模式：默认执行 / 计划（先出计划待确认），二选一 -->
                <div class="stream-mode-selector agent-mode-selector">
                  <span
                    v-for="m in agentModeOptions"
                    :key="m.value"
                    :class="['stream-mode-option', { active: agentMode === m.value }]"
                    @click="agentMode = m.value"
                  >{{ m.label }}</span>
                </div>
                <a-switch v-model:checked="isOnlineSearch" class="online-search-switch">
                  <template #checkedChildren>联网搜索</template>
                  <template #unCheckedChildren>联网搜索</template>
                </a-switch>
                <a-switch v-model:checked="isVoiceMode" class="voice-mode-switch">
                  <template #checkedChildren>语音模式</template>
                  <template #unCheckedChildren>语音模式</template>
                </a-switch>
                <!-- 流式输出方式选择：SSE（默认）/ SignalR，药丸分段切换，和左侧开关同高 -->
                <div class="stream-mode-selector">
                  <span
                    v-for="m in streamModeOptions"
                    :key="m.value"
                    :class="['stream-mode-option', { active: streamMode === m.value }]"
                    @click="streamMode = m.value"
                  >{{ m.label }}</span>
                </div>
                <a-button
                  class="phone-mode-btn"
                  @click="enterPhoneMode"
                  size="small"
                >
                  <template #icon>
                    <PhoneOutlined />
                  </template>
                  电话
                </a-button>
                <!-- 倍速选择器（仅语音模式开启时显示） -->
                <div v-if="isVoiceMode" class="voice-speed-selector global-speed-selector">
                  <span
                    v-for="s in speedOptions"
                    :key="s.value"
                    :class="['speed-option', { active: voiceSpeed === s.value }]"
                    @click="setVoiceSpeed(s.value)"
                  >{{ s.label }}</span>
                </div>
                <!-- 转文本开关（语音模式下是否显示文字） -->
                <a-switch v-if="isVoiceMode" v-model:checked="showTextInVoiceMode" class="text-display-switch">
                  <template #checkedChildren>转文字</template>
                  <template #unCheckedChildren>转文字</template>
                </a-switch>
              </div>
              <div class="actions-right">
                <a-button v-if="isSending" class="stop-btn" title="停止生成" @click="stopMessage()">
                  <template #icon>
                    <StopOutlined />
                  </template>
                </a-button>
                <a-button
                  type="primary"
                  class="send-btn"
                  @click="sendMessage()"
                  :disabled="!newMessage.trim()"
                  :title="isSending ? '加入等待队列' : '发送'"
                >
                  <template #icon>
                    <SendOutlined />
                  </template>
                </a-button>
              </div>
            </div>
          </div>
        </div>

        <a-modal v-model:open="detailModalVisible" :title="detailModalTitle" :footer="null" width="1000px">
          <div v-if="detailModalTitle === '工具调用详情' && toolLogs(detailModalContent).length" class="detail-modal-body">
            <!-- 每个工具一个手风琴：默认收起（头部只占一行），点开才看参数与结果 -->
            <a-collapse ghost class="tool-detail-collapse" :bordered="false">
              <template v-for="(item, i) in toolLogs(detailModalContent)" :key="'tool-' + i">
                <a-collapse-panel v-if="item.type === 'call'" :key="'tool-' + i">
                  <template #header>
                    <span class="tool-detail-index">{{ item.order }}</span>
                    <span class="tool-detail-name">{{ item.name }}</span>
                    <span class="tool-detail-callid">{{ item.callId }}</span>
                    <span v-if="item.result !== null" class="tool-detail-status ok">已返回</span>
                    <span v-else-if="item.error" class="tool-detail-status error">调用异常</span>
                    <span v-else class="tool-detail-status running">执行中…</span>
                  </template>
                  <div class="tool-detail-block">
                    <div class="tool-detail-label">参数</div>
                    <div class="tool-detail-value">{{ item.args || '（无）' }}</div>
                  </div>
                  <div class="tool-detail-block" v-if="item.result !== null">
                    <div class="tool-detail-label">结果</div>
                    <div class="tool-detail-value"><template v-if="item.result.length > 500">{{ truncateContent(item.result, 500) }}<a @click="showResultDetail(item.result)">点击查看详情</a></template><template v-else>{{ item.result }}</template></div>
                  </div>
                  <div class="tool-detail-block" v-if="item.error || item.resultError">
                    <div class="tool-detail-label">异常</div>
                    <div class="tool-detail-value tool-detail-error">{{ item.error || item.resultError }}</div>
                  </div>
                </a-collapse-panel>
              </template>
            </a-collapse>
            <template v-for="(item, i) in toolLogs(detailModalContent)" :key="'text-' + i">
              <div v-if="item.type !== 'call'" class="tool-detail-text">{{ item.content }}</div>
            </template>
          </div>
          <div v-else class="detail-modal-body">{{ detailModalContent }}</div>
        </a-modal>
        <a-modal v-model:open="resultDetailVisible" title="工具返回详情" :footer="null" width="1000px">
          <div class="detail-modal-body">{{ resultDetailContent }}</div>
        </a-modal>
      </div>
    </div>

    </div>

    <!-- 电话模式全屏覆盖 -->
    <Teleport to="body">
      <div v-if="isPhoneMode && !phoneModeCollapsed" class="phone-mode-overlay">
        <div class="phone-call-container">
          <!-- 收起按钮：隐藏全屏覆盖层，后台保持聆听 -->
          <div class="phone-collapse-btn" @click="phoneModeCollapsed = true">
            <span class="phone-collapse-text">收起</span>
          </div>
          <!-- 字幕按钮 -->
          <div class="phone-subtitle-btn" :class="{ active: phoneSubtitleEnabled }" @click="phoneSubtitleEnabled = !phoneSubtitleEnabled">
            <span class="phone-subtitle-btn-text">字幕</span>
          </div>
          <!-- 顶部：通话计时 -->
          <div class="phone-timer">
            <span class="phone-timer-text">{{ formatPhoneCallDuration(phoneCallDuration) }}</span>
          </div>

          <!-- 中部：AI头像 + 名称 + 状态 + 波形 -->
          <div class="phone-main">
            <div class="phone-avatar">
              <div class="phone-avatar-ring" :class="{ active: isSpeaking }"></div>
              <div class="ai-robot-mini phone-robot">
                <div class="robot-head-mini">
                  <div class="robot-eye-left-mini"></div>
                  <div class="robot-eye-right-mini"></div>
                  <div class="robot-mouth-mini"></div>
                </div>
                <div class="robot-antenna-mini">
                  <div class="antenna-dot-mini"></div>
                </div>
              </div>
            </div>
            <div class="phone-name">{{ getAiAppName(activeConversation?.appId) || 'AI 助手' }}</div>
            <div class="phone-status">{{ phoneStatusText }}</div>
            <div class="phone-asr-tag">{{ asrProviderLabel }}</div>
            <!-- 播放波形（AI说话时显示） -->
            <div class="phone-wave" v-if="isSpeaking">
              <span v-for="i in 24" :key="i" class="phone-wave-bar" :style="{ animationDelay: (i * 0.05) + 's' }"></span>
            </div>
          </div>

          <!-- 底部：识别预览 + 麦克风指示器 + 挂断 -->
          <div class="phone-controls">
            <div class="phone-recognize-preview" v-if="isRecording || isRecognizing">
              {{ recognizedPreviewText || '...' }}
            </div>
            <div class="phone-buttons">
              <!-- 麦克风指示器（自动监听中） -->
              <div class="phone-mic-wrapper">
                <div :class="['phone-mic-indicator', { listening: isRecording }]">
                  <AudioOutlined class="phone-mic-icon" />
                </div>
                <span class="phone-mic-label">{{ isRecording ? '聆听中' : (isSending || isSpeaking ? '等待中' : '准备中') }}</span>
              </div>
              <!-- 手动发送按钮 -->
              <div class="phone-send-btn" @click="sendPhoneMessage" v-if="isRecording">
                <SendOutlined class="phone-send-icon" />
              </div>
              <!-- 挂断按钮 -->
              <div class="phone-hangup-btn" @click="hangUpPhone">
                <PhoneOutlined class="phone-hangup-icon" />
              </div>
            </div>
          </div>
          <!-- 字幕面板（提升到 phone-call-container 层级） -->
          <div v-if="phoneSubtitleEnabled" class="phone-subtitle-panel" ref="phoneSubtitlePanel">
            <div v-if="phoneMessages.length === 0" class="phone-subtitle-empty">开始说话后，字幕将显示在这里</div>
            <div v-for="(msg) in phoneMessages" :key="msg.id" :class="['phone-subtitle-item', msg.isSend ? 'user' : 'ai']">
              <span class="phone-subtitle-role">{{ msg.isSend ? '你' : 'AI' }}</span>
              <span class="phone-subtitle-content">{{ msg.content }}</span>
            </div>
          </div>
        </div>
      </div>
    </Teleport>

    <!-- 电话模式收起后的悬浮恢复按钮：点击恢复全屏 -->
    <Teleport to="body">
      <div v-if="isPhoneMode && phoneModeCollapsed" class="phone-restore-btn" @click="phoneModeCollapsed = false">
        <PhoneOutlined class="phone-restore-icon" :class="{ 'restore-pulse': isSpeaking }" />
        <div class="phone-restore-info">
          <span class="phone-restore-name">{{ getAiAppName(activeConversation?.appId) || 'AI 助手' }}</span>
          <span class="phone-restore-text">{{ isSpeaking ? '播放中' : (isRecording ? '聆听中' : '电话中') }}</span>
        </div>
        <span class="phone-restore-dot" :class="{ active: isRecording }"></span>
      </div>
    </Teleport>

    <!-- AI 气泡里 markdown 图片的预览控制器：v-html 生成的 <img> 没有 Vue 实例绑事件，
         改由 .message-list 事件委托捕获 IMG 点击 → 更新 previewImageUrl + previewVisible →
         这个隐藏的 <a-image> 通过 preview.visible 双向绑定弹出 ant-design-vue 的图片预览遮罩（自带缩放/旋转/下载）。 -->
    <a-image
      :src="previewImageUrl"
      :style="{ display: 'none' }"
      :preview="{
        visible: previewVisible,
        onVisibleChange: (v) => (previewVisible = v),
      }"
    />

    <!-- 站内文件预览抽屉：仅按 fileId 走站内接口拉流，右侧打开 -->
    <ChatFilePreviewDrawer v-model:open="filePreviewVisible" :file="filePreviewFile" />
</template>

<script setup>
/* eslint-disable */
import { ref, onMounted, nextTick, watch, h, onUnmounted, computed } from "vue";
import {
  PlusOutlined,
  RobotOutlined,
  DeleteOutlined,
  CopyOutlined,
  LoadingOutlined,
  StopOutlined,
  FileTextOutlined,
  SendOutlined,
  AudioOutlined,
  SoundOutlined,
  CheckCircleFilled,
  InfoCircleFilled,
  PhoneOutlined,
  RedoOutlined,
  ExclamationCircleFilled,
  EditOutlined,
  MoreOutlined,
  PushpinFilled,
  CloseOutlined,
  PlayCircleOutlined,
  BookOutlined,
  DownOutlined,
  ArrowLeftOutlined,
  EyeOutlined,
  ExportOutlined,
} from "@ant-design/icons-vue";
import FileUpload from "../../components/FileUpload.vue";
import ChatKmsSkillSelector from "../../components/ai/ChatKmsSkillSelector.vue";
import ChatFilePreviewDrawer from "../../components/ai/ChatFilePreviewDrawer.vue";
import { uploadFile, getFileInfoById } from "../../api/file";
import { message, Modal, Select } from "ant-design-vue";
import { getMyAIAppsALLList } from "../../api/ai/aiapps.js";
import { getAIChatsMyPageData, addAIChats, deleteAIChats, getAIChatsDetail } from "../../api/ai/aichats.js";
import { useRoute, useRouter } from "vue-router";
import {
  getAIChatHistorysPageData,
  addAIChatHistorys,
  getAIChatContextUsage,
  getChatPlan,
} from "../../api/ai/aichathistorys.js";
import * as signalR from '@microsoft/signalr';
import { GetSnowflakeId } from '../../api/baseapi';
import { getAliAsrToken } from '../../api/ai/aliasr.js';
import { AliAsrAdapter } from '../../utils/aliAsrAdapter.js';
import { marked } from 'marked';

// marked 配置：GFM 语法 + 换行转 <br>，让模型返回的 markdown（含 ![generated](url) 文生图链接）能正确渲染成 HTML
// breaks:true 让单个 \n 也换行，符合聊天场景的直觉；gfm:true 打开 GitHub Flavored Markdown（表格、删除线、任务列表等）
marked.setOptions({ gfm: true, breaks: true });

/**
 * 把 AI 返回的 markdown 字符串转成 HTML 供 v-html 渲染。
 * 仅用于 AI 消息（message.isSend === false）与流式预览，用户消息保持原样避免破坏既有行为。
 * null / undefined / 空串兜底返回空串，防止 marked 抛错。
 */
const renderMarkdown = (text) => {
  if (!text) return '';
  try {
    return marked.parse(text);
  } catch (e) {
    // 极端情况下（比如流式中间截断出现异常 markdown）降级为纯文本，避免整个气泡消失
    console.warn('markdown 渲染失败，降级为纯文本:', e);
    return String(text);
  }
};

// 图片预览状态：由隐藏的 <a-image> 触发 ant-design-vue 预览遮罩
const previewVisible = ref(false);
const previewImageUrl = ref('');

// 站内文件预览抽屉状态：由工具返回的固定 JSON 解析出的 { fileId, fileName }
const filePreviewVisible = ref(false);
const filePreviewFile = ref(null);
const openFilePreview = (file) => {
  filePreviewFile.value = file;
  filePreviewVisible.value = true;
};

/**
 * 消息列表点击事件委托：v-html 注入的 <img> 没有 Vue 实例绑事件，只能靠父容器捕获冒泡。
 * 只在 .msg-text 里的 img 上触发（避开头像、内嵌 SVG 图标等其他 img），
 * 命中后把 src 塞进 previewImageUrl 并打开预览遮罩。
 */
const handleMessageImgClick = (e) => {
  const img = e.target;
  if (!img || img.tagName !== 'IMG') return;
  if (!img.closest('.msg-text')) return;
  previewImageUrl.value = img.currentSrc || img.src;
  previewVisible.value = true;
};

// 模拟数据
const route = useRoute();
const router = useRouter();
const conversations = ref([]);
const activeConversationId = ref(null);
const activeConversation = ref(null);
const messages = ref([]);
const newMessage = ref("");
const loadingConversations = ref(false);
const isSending = ref(false);
// 只读展示模式：从 AI 任务执行记录"查看对话"跳入时只读（隐藏输入区与消息操作）
const isReadonly = ref(false);
const messagesContainer = ref(null);
const aimessage=ref("");
const aimessage2=ref("");
const aIToolsContentMsg=ref("");
const aIReasoningContentMsg=ref("");
const reasoningActiveKey = ref([]);
const toolsActiveKey = ref([]);
const currentReceivingMsgId = ref(null);
const expandedReasoning = ref(false);
const expandedTools = ref(false);
const lastSentMessage = ref("");
const lastSentMessageId = ref(null);
// 正在重试的那条提问Id：用于红色按钮的 loading 态，并挡住重复点击
const retryingMsgId = ref(null);
let abortController = null;

// 文件上传相关
const uploadedFileList = ref([]);
const pendingFileNames = ref([]);
const pendingFileUrls = ref([]);
const fileBackups = ref([]);
const fileUploadRef = ref(null);

// 自动收起标志位
const reasoningAutoCollapsed = ref(false);
const toolsAutoCollapsed = ref(false);

// 监听思考过程内容长度
watch(aIReasoningContentMsg, (newVal, oldVal) => {
  if (!newVal) return;
  // 内容首次出现且不超过300字，自动展开
  if (!oldVal && newVal.length <= 300) {
    reasoningActiveKey.value = ['reasoning'];
    reasoningAutoCollapsed.value=false;
  }
  // 内容超过300字且之前没超过，自动收起一次
  if (newVal.length > 300 && oldVal && oldVal.length <= 300 && !reasoningAutoCollapsed.value) {
    reasoningActiveKey.value = [];
    reasoningAutoCollapsed.value = true;
  }
});

// 监听工具调用内容长度
watch(aIToolsContentMsg, (newVal, oldVal) => {
  if (!newVal) return;
  // 内容首次出现且不超过350字，自动展开
  if (!oldVal && newVal.length <= 300) {
    toolsActiveKey.value = ['tools'];
    toolsAutoCollapsed.value=false;
  }
  // 内容超过300字且之前没超过，自动收起一次
  if (newVal.length > 300 && oldVal && oldVal.length <= 300 && !toolsAutoCollapsed.value) {
    toolsActiveKey.value = [];
    toolsAutoCollapsed.value = true;
  }
});

const detailModalVisible = ref(false);
const detailModalContent = ref("");
const detailModalTitle = ref("");
const resultDetailVisible = ref(false);
const resultDetailContent = ref("");
// 添加联网搜索开关变量
const isOnlineSearch = ref(false); // 默认为关闭状态
// 推荐问题开关：默认开启，开启后服务端在提问时就并行“二次问 AI”生成 3 个追问建议，回答结束后一并下发
const isRecommendQuestion = ref(true);
// recommendmsg 在 done 之前到达（那时回复气泡还没入列），先缓存起来，由 finalizeAiReply 入列时挂上去
const pendingRecommend = ref([]);
// 推荐问题 chip 点击：直接当一轮提问发出去（复用 sendMessage，与手输回车走同一条链路，
// 上一轮推荐已经回灌给模型，所以这轮能被理解为追问）
const useRecommendQuestion = (q) => {
  newMessage.value = q;
  sendMessage();
};
// 只给最后一条 AI 回复留推荐 chip：点一下就直接发送，旧回复上的推荐误触代价太高
const lastAiReplyId = computed(() => {
  for (let i = messages.value.length - 1; i >= 0; i--) {
    if (messages.value[i].isSend === false) return messages.value[i].id;
  }
  return null;
});
// 推荐问题落库形态：回复行的绑定日志里 logType=5 的那条（logContent 为 JSON 字符串数组）
// 历史回显时把它从「AI相关日志」面板里摘出来单独渲染成 chip，避免同一份数据展示两遍
const RECOMMEND_LOG_TYPE = 5;
const extractRecommendLogs = (logs) => {
  const list = logs || [];
  const target = list.find((l) => l.logType === RECOMMEND_LOG_TYPE);
  let recommend = [];
  if (target) {
    try {
      const parsed = JSON.parse(target.logContent);
      if (Array.isArray(parsed)) recommend = parsed.slice(0, 3);
    } catch (e) { /* 非法 JSON 当没有推荐处理 */ }
  }
  return {
    recommend,
    logs: list.filter((l) => l.logType !== RECOMMEND_LOG_TYPE),
  };
};
// recommendmsg 事件（SSE/SignalR 共用）：解析 JSON 数组后挂到对应 AI 回复气泡
const handleRecommendMsg = (msg) => {
  let list = [];
  try {
    list = JSON.parse(msg);
  } catch (e) {
    return; // 非法 payload 直接丢弃
  }
  if (!Array.isArray(list) || list.length === 0) return;
  pendingRecommend.value = list.slice(0, 3);
  const target = messages.value.find((m) => m.id === currentReceivingMsgId.value);
  if (target && target.isSend === false) {
    target.recommendQuestions = pendingRecommend.value;
  }
  // 回复气泡还没入列（done 事件尚未到达）时先缓存在 pendingRecommend，由 finalizeAiReply 入列时补挂
};
// 流式输出方式：'sse'（默认，直连 AddSSE 接口读 HTTP 流）| 'signalr'（走 /api/MySignalRHub 旁路推送 + Add 接口）
const streamMode = ref('sse');
// 分段切换项：value 与上面发送逻辑里的 streamMode 判断保持一致
const streamModeOptions = [
  { value: 'sse', label: 'SSE 流式' },
  { value: 'signalr', label: 'SignalR' },
];

// 会话工作模式：0 默认执行 / 1 计划（先出计划待确认），二选一互斥
const agentMode = ref(0);

// 会话官方规划/待办状态（GetChatPlan）：最新计划消息上展示待办进度，执行轮完成后刷新完成状态
const chatPlan = ref({ currentMode: '', todos: [] });
// 活跃批次待办：存在未完成项的批次（批次号最大者，同一时刻至多一个活跃批次）整批展示——
// 未完成的空心圈、已完成的划线；批次全部完成后整批不再展示，避免跨轮叠加
const activeBatchTodos = computed(() => {
  const todos = chatPlan.value.todos || [];
  const pending = todos.filter((t) => !t.isComplete);
  if (!pending.length) return [];
  const batchId = Math.max(...pending.map((t) => t.batchId || 1));
  return todos.filter((t) => (t.batchId || 1) === batchId);
});
// 待办清单收起/展开状态：标题点击切换，切换会话时重置为展开
const todosCollapsed = ref(false);

// ===== 本轮动态选择知识库与技能（/ 弹层） =====
// 内存态跨消息保留：发送后不清除，下一条消息继续生效；离开页面随组件销毁；不进消息正文、不落库
const selectorOpen = ref(false);
const selectedKmsIds = ref([]); // 已选知识库 Id（string，随请求透传）
const selectedSkillIds = ref([]); // 已选技能 Id（string，随请求透传）
const selectedMcpIds = ref([]); // 已选 MCP Id（string，随请求透传）
const selectedKmsItems = ref([]); // [{id, name}] 供 chips 展示
const selectedSkillItems = ref([]);
const selectedMcpItems = ref([]);
const excludeDefaultKmss = ref(false); // 忽略智能体默认知识库（本轮）
const excludeDefaultSkills = ref(false); // 忽略智能体默认技能（本轮）

// / 触发弹层：仅在光标位于开头或空白之后时拦截（避免 URL/路径中的 / 被吞）；中文输入法组合态（打"1/2"、网址等）不拦截
const handleInputKeydown = (e) => {
  if (e.key !== "/" || e.isComposing) return;
  const el = e.target;
  const cursor = el && typeof el.selectionStart === "number" ? el.selectionStart : newMessage.value.length;
  const before = newMessage.value.slice(0, cursor);
  if (!before || /\s$/.test(before)) {
    e.preventDefault();
    selectorOpen.value = true;
  }
};

// 弹层确认：写入内存态（chips 与发送透传共用）
const handleSelectorConfirm = (payload) => {
  if (!payload) return;
  selectedKmsIds.value = payload.kmsIds || [];
  selectedSkillIds.value = payload.skillIds || [];
  selectedMcpIds.value = payload.mcpIds || [];
  selectedKmsItems.value = payload.kmsItems || [];
  selectedSkillItems.value = payload.skillItems || [];
  selectedMcpItems.value = payload.mcpItems || [];
  excludeDefaultKmss.value = !!payload.excludeDefaultKmss;
  excludeDefaultSkills.value = !!payload.excludeDefaultSkills;
};

const removeSelectedKms = (id) => {
  selectedKmsIds.value = selectedKmsIds.value.filter((t) => t !== id);
  selectedKmsItems.value = selectedKmsItems.value.filter((t) => t.id !== id);
};
const removeSelectedSkill = (id) => {
  selectedSkillIds.value = selectedSkillIds.value.filter((t) => t !== id);
  selectedSkillItems.value = selectedSkillItems.value.filter((t) => t.id !== id);
};
const removeSelectedMcp = (id) => {
  selectedMcpIds.value = selectedMcpIds.value.filter((t) => t !== id);
  selectedMcpItems.value = selectedMcpItems.value.filter((t) => t.id !== id);
};
const clearAllSelection = () => {
  selectedKmsIds.value = [];
  selectedSkillIds.value = [];
  selectedMcpIds.value = [];
  selectedKmsItems.value = [];
  selectedSkillItems.value = [];
  selectedMcpItems.value = [];
  excludeDefaultKmss.value = false;
  excludeDefaultSkills.value = false;
};
const agentModeOptions = [
  { value: 0, label: '默认执行' },
  { value: 1, label: '计划' },
];
// 最新一条计划回复的 id：只在这条上挂"开始执行/调整计划"操作条，避免旧版本计划被误执行
const latestPlanId = computed(() => {
  for (let i = messages.value.length - 1; i >= 0; i--) {
    if (!messages.value[i].isSend && messages.value[i].isPlan) return messages.value[i].id;
  }
  return null;
});

// 语音模式相关变量
const isVoiceMode = ref(false); // 语音模式开关
const showTextInVoiceMode = ref(false); // 语音模式下是否显示文字（转文本模式）
const isRecording = ref(false); // 是否正在录音
const isRecognizing = ref(false); // 是否正在识别（延迟停止中）
const micPermissionGranted = ref(false); // 麦克风权限是否已获取
const recognizedPreviewText = ref(''); // 语音识别预览文字
const voiceSentHint = ref(''); // 语音发送后提示
let recordingStartTime = 0; // 录音开始时间戳
let pendingStopTimer = null; // 延迟停止识别的定时器
const recognition = ref(null); // 语音识别实例

// 阿里云实时 ASR 配置
const aliAsrAppKey = ref(''); // 阿里云语音识别 AppKey（从后端获取）
const aliAsrToken = ref(''); // 阿里云临时 Token
const aliAsrTokenExpiry = ref(0); // Token 过期时间戳
const aliAsrFailed = ref(false); // 阿里云 ASR 连接失败后，不再重试，直接走浏览器兜底

// 当前使用的 ASR 引擎（显示用）
const asrProviderLabel = computed(() => {
  if (aliAsrFailed.value) return '浏览器(阿里云降级)';
  return aliAsrToken.value && aliAsrAppKey.value ? '阿里云 ASR' : '浏览器';
});
const isSpeaking = ref(false); // 是否正在播放语音
const currentSpeakingMsgId = ref(null); // 当前正在播放的消息ID
const voiceSpeed = ref(1.0); // 语音播放倍速
const speedOptions = [
  { label: '1x', value: 1.0 },
  { label: '1.5x', value: 1.5 },
  { label: '2x', value: 2.0 },
  { label: '2.5x', value: 2.5 }, 
];

// 设置播放倍速
const setVoiceSpeed = (speed) => {
  voiceSpeed.value = speed;
};

// ========== 电话模式 ==========
const isPhoneMode = ref(false); // 电话模式开关
const phoneModeCollapsed = ref(false); // 电话模式全屏收起标志（收起后后台保持聆听，仅隐藏全屏覆盖层）
const phoneSubtitleEnabled = ref(false); // 字幕开关
const phoneCallStartMsgId = ref(null); // 进入电话模式时最后一条消息的 ID，用于筛选本次通话的消息
// 电话模式字幕：直接复用 messages，与聊天记录保持一致
const phoneMessages = computed(() => {
  if (!phoneCallStartMsgId.value) return messages.value;
  const startIdx = messages.value.findIndex(m => m.id === phoneCallStartMsgId.value);
  return startIdx >= 0 ? messages.value.slice(startIdx + 1) : messages.value;
});
const phoneSubtitlePanel = ref(null); // 字幕面板 DOM 引用
const previousVoiceMode = ref(false); // 进入电话模式前 isVoiceMode 的原值
const phoneCallDuration = ref(0); // 通话时长（秒）
let phoneCallTimer = null; // 通话计时句柄
const PHONE_SILENCE_THRESHOLD = 3000; // 静默3秒后自动发送
let phoneSilenceTimer = null; // 静默检测定时器
let phoneLastSpeechTime = 0; // 最后一次检测到语音的时间

// 通话状态文字（根据录音/识别/发送/播放状态自动计算）
const phoneStatusText = computed(() => {
  if (isRecording.value) return '正在聆听...';
  if (isRecognizing.value) return '识别中...';
  if (isSending.value && !isSpeaking.value) return 'AI 思考中...';
  if (isSpeaking.value) return '正在回复...';
  return '通话中';
});

// ========== 语音功能 ==========

// onresult 节流机制：Chrome interimResults 每 50-100ms 触发一次 onresult，
// 直接更新 Vue ref 会导致大量 DOM 重渲染 → 用户感知卡顿。
// 使用 requestAnimationFrame 合并多次 onresult 的更新，每帧最多触发一次 DOM 更新。
let previewTextBuffer = '';      // 缓存最新的识别文本
let previewTextRafId = null;     // requestAnimationFrame 句柄
let lastPreviewText = '';        // 上一次已渲染的文本（用于对比变化）

const flushPreviewText = () => {
  previewTextRafId = null;
  if (previewTextBuffer !== lastPreviewText) {
    lastPreviewText = previewTextBuffer;
    recognizedPreviewText.value = previewTextBuffer;
  }
};

const updatePreviewText = (text) => {
  if (text === previewTextBuffer) return; // 文本未变化，跳过
  previewTextBuffer = text;
  if (!previewTextRafId) {
    previewTextRafId = requestAnimationFrame(flushPreviewText);
  }
};

const resetPreviewTextBuffer = () => {
  previewTextBuffer = '';
  lastPreviewText = '';
  if (previewTextRafId) {
    cancelAnimationFrame(previewTextRafId);
    previewTextRafId = null;
  }
  recognizedPreviewText.value = '';
};

// 获取阿里云 ASR Token（过期自动刷新）
const fetchAliAsrToken = async () => {
  const now = Date.now();
  if (aliAsrToken.value && now < aliAsrTokenExpiry.value - 60000) {
    return; // Token 还有效（提前 1 分钟刷新）
  }
  try {
    const res = await getAliAsrToken();
    if (res.code === 200 && res.data) {
      aliAsrAppKey.value = res.data.appKey || '';
      aliAsrToken.value = res.data.token || '';
      // 使用后端返回的过期时间，兜底 24 小时
      aliAsrTokenExpiry.value = res.data.expireTime
        ? Number(res.data.expireTime) * 1000
        : now + 23 * 60 * 60 * 1000;
    }
  } catch (err) {
    console.error('获取阿里云 ASR Token 失败:', err);
  }
};

// 初始化语音识别（阿里云实时 ASR，兜底浏览器 SpeechRecognition）
const initSpeechRecognition = () => {
  // 优先使用阿里云实时 ASR，如果已失败则跳过
  if (!aliAsrFailed.value && aliAsrToken.value && aliAsrAppKey.value) {
    return new AliAsrAdapter({
      appKey: aliAsrAppKey.value,
      token: aliAsrToken.value,
    });
  }
  // 兜底：浏览器原生 SpeechRecognition
  const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;
  if (!SpeechRecognition) {
    message.warning('您的浏览器不支持语音识别，请使用 Chrome 浏览器');
    return null;
  }
  if (!window.isSecureContext) {
    message.error('语音识别需要 HTTPS 环境或 localhost 访问');
    return null;
  }
  const rec = new SpeechRecognition();
  rec.lang = 'zh-CN';
  rec.interimResults = true;
  rec.continuous = true;
  rec.maxAlternatives = 1;
  return rec;
};

// 检查/申请麦克风权限
const ensureMicrophonePermission = async () => {
  // 优先用 Permissions API 查询当前状态
  if (navigator.permissions) {
    try {
      const status = await navigator.permissions.query({ name: 'microphone' });
      if (status.state === 'granted') {
        micPermissionGranted.value = true;
        return true;
      }
      if (status.state === 'denied') {
        micPermissionGranted.value = false;
        // 权限已被拒绝，浏览器不会再弹窗，需要引导用户手动开启
        Modal.warning({
          title: '麦克风权限被拒绝',
          content: '浏览器已记住您之前的拒绝选择，需要手动重新开启。请点击浏览器地址栏左侧的锁形图标（或设置图标），找到"麦克风"权限并改为"允许"，然后刷新页面重试。',
          okText: '我知道了',
        });
        return false;
      }
      // state === 'prompt': 可以通过 getUserMedia 触发权限弹窗
    } catch (e) {
      // Permissions API 不支持 microphone，降级到 getUserMedia
    }
  }
  // 通过 getUserMedia 触发权限申请弹窗
  try {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
    // 申请成功，立即释放资源（只是用来触发权限）
    stream.getTracks().forEach((t) => t.stop());
    micPermissionGranted.value = true;
    return true;
  } catch (err) {
    micPermissionGranted.value = false;
    if (err.name === 'NotAllowedError' || err.name === 'PermissionDeniedError') {
      Modal.warning({
        title: '麦克风权限被拒绝',
        content: '您拒绝了麦克风权限。如需重新开启，请点击浏览器地址栏左侧的锁形图标，找到"麦克风"权限并改为"允许"，然后刷新页面重试。',
        okText: '我知道了',
      });
    } else if (err.name === 'NotFoundError' || err.name === 'DevicesNotFoundError') {
      message.error('未检测到麦克风设备');
    } else {
      message.error('麦克风访问失败: ' + err.message);
    }
    return false;
  }
};

// 开始录音
const startRecording = (e) => {
  if (isSending.value) return;

  // 检查麦克风权限是否已获取
  if (!micPermissionGranted.value) {
    message.warning('正在申请麦克风权限，请稍后再试');
    // 异步触发权限申请
    ensureMicrophonePermission();
    return;
  }

  // 在用户手势中解锁语音合成（为后续AI回复自动播放做准备）
  unlockSpeechSynthesis();

  // 开始录音时，停止正在播放的AI语音
  if (isSpeaking.value) {
    staticPlaybackGen++; // 使旧回调失效
    streamingTtsActive = false;
    staticPlaybackMsgId = null;
    staticSentenceList = [];
    staticSentenceIndex = 0;
    window.speechSynthesis.cancel();
    resetSpeakingState();
  }

  // 每次创建新的识别实例（stop/abort 后旧实例无法复用）
  // 先清理上一轮残留实例，避免旧实例占用语音服务/回调误触发导致识别失效
  if (recognition.value) {
    const old = recognition.value;
    try { old.onend = null; old.onerror = null; old.onresult = null; old.abort(); } catch (e) { /* ignore */ }
  }
  recognition.value = initSpeechRecognition();
  if (!recognition.value) return;

  isRecording.value = true;
  isRecognizing.value = false;
  resetPreviewTextBuffer();
  newMessage.value = '';
  recordingStartTime = Date.now();

  recognition.value.onresult = (event) => {
    let finalText = '';
    let interimText = '';
    for (let i = 0; i < event.results.length; i++) {
      const result = event.results[i];
      if (result.isFinal) {
        finalText += result[0].transcript;
      } else {
        interimText = result[0].transcript;
      }
    }
    updatePreviewText(finalText + interimText);
  };

  recognition.value.onerror = (event) => {
    console.error('语音识别错误:', event.error);
    if (event.error === 'aborted' || event.error === 'no-speech') {
      return;
    }
    if (event.error === 'not-allowed' || event.error === 'service-not-allowed') {
      Modal.warning({
        title: '麦克风权限被拒绝',
        content: '请点击浏览器地址栏左侧的锁形图标，找到"麦克风"权限并改为"允许"，然后刷新页面重试。',
        okText: '我知道了',
      });
    } else {
      message.error('语音识别失败: ' + event.error);
    }
    isRecording.value = false;
    isRecognizing.value = false;
  };

  recognition.value.onend = () => {
    // 如果不是我们主动 stop 的，才重置 isRecording
    if (isRecording.value) {
      isRecording.value = false;
    }
  };

  try {
    recognition.value.start();
    console.log('语音识别已启动');
  } catch (err) {
    console.error('启动语音识别失败:', err);
    isRecording.value = false;
    isRecognizing.value = false;
  }
};

// 停止录音并发送
const stopRecording = () => {
  if (!isRecording.value) return;
  
  // 检查录音时长（最短 300ms，防止误触）
  const duration = Date.now() - recordingStartTime;
  if (duration < 300) {
    // 录音时间太短，直接取消
    isRecording.value = false;
    if (recognition.value) {
      try { recognition.value.abort(); } catch (e) { /* ignore */ }
    }
    resetPreviewTextBuffer();
    voiceSentHint.value = '说话时间太短';
    setTimeout(() => { voiceSentHint.value = ''; }, PHONE_SILENCE_THRESHOLD);
    return;
  }
  
  // 正常流程：进入识别状态，延迟 500ms 让识别引擎处理最后的语音
  isRecording.value = false;
  isRecognizing.value = true;
  
  pendingStopTimer = setTimeout(() => {
    isRecognizing.value = false;
    pendingStopTimer = null;
    
    // 停止识别引擎
    if (recognition.value) {
      try { recognition.value.stop(); } catch (e) { /* ignore */ }
    }
    
    // 等 onend 事件处理完最后一批结果后，发送消息
    // 再等一个小延迟确保最后的 final result 已到达
    setTimeout(() => {
      // 立即刷新 buffer，确保读取到最新的识别文本
      if (previewTextRafId) {
        cancelAnimationFrame(previewTextRafId);
        previewTextRafId = null;
      }
      flushPreviewText();
      const text = recognizedPreviewText.value.trim();
      if (text) {
        newMessage.value = text;
        resetPreviewTextBuffer();
        voiceSentHint.value = '已发送 ✓';
        setTimeout(() => { voiceSentHint.value = ''; }, PHONE_SILENCE_THRESHOLD);
        sendMessage();
      } else {
        resetPreviewTextBuffer();
        voiceSentHint.value = '未识别到内容，已取消';
        setTimeout(() => { voiceSentHint.value = ''; }, PHONE_SILENCE_THRESHOLD);
      }
    }, 300);
  }, 500);
};

// 取消录音
const cancelRecording = () => {
  if (!isRecording.value && !isRecognizing.value) return;
  isRecording.value = false;
  isRecognizing.value = false;
  // 取消待执行的停止定时器
  if (pendingStopTimer) {
    clearTimeout(pendingStopTimer);
    pendingStopTimer = null;
  }
  newMessage.value = '';
  resetPreviewTextBuffer();
  voiceSentHint.value = '已取消';
  setTimeout(() => { voiceSentHint.value = ''; }, 1000);
  if (recognition.value) {
    try {
      recognition.value.abort();
    } catch (e) {
      // ignore
    }
  }
};

// ========== 电话模式功能 ==========

// 重置电话模式的播放/识别/计时状态（不切换 isPhoneMode / isVoiceMode）
// 供 hangUpPhone 退出时调用，以及 enterPhoneMode 在"已在电话模式中再点电话"时复用
const resetPhoneCallState = () => {
  stopPhoneAutoListen();
  if (isSending.value) {
    stopMessage();
  }
  // 停止 TTS 播放
  staticPlaybackGen++;
  window.speechSynthesis.cancel();
  streamingTtsActive = false;
  streamingTtsPlayedLength = 0;
  staticPlaybackMsgId = null;
  staticSentenceList = [];
  staticSentenceIndex = 0;
  resetSpeakingState();
  userStoppedSending = false;
  stopPhoneCallTimer();
};

// 进入电话模式
const enterPhoneMode = async () => {
  if (!activeConversation.value) {
    message.warning('请先选择一个对话');
    return;
  }
  if (isPhoneMode.value) {
    // 已在电话模式中（例如收起后切换了对话再点电话）：先彻底重置识别/TTS/计时，再为当前对话重新发起
    resetPhoneCallState();
  } else {
    // 首次进入：记住之前的语音模式状态
    previousVoiceMode.value = isVoiceMode.value;
    // 启用语音模式，复用全部 TTS/录音/自动播放逻辑
    // watch(isVoiceMode) 会自动解锁语音合成 + 申请麦克风权限
    isVoiceMode.value = true;
    isPhoneMode.value = true;
  }
  phoneModeCollapsed.value = false;
  phoneCallDuration.value = 0;
  phoneCallStartMsgId.value = messages.value.length > 0 ? messages.value[messages.value.length - 1].id : null;
  phoneSubtitleEnabled.value = false;
  startPhoneCallTimer();
  setTimeout(() => {
    if (isPhoneMode.value) {
      startPhoneAutoListen();
    }
  }, 1000);
};

// 通话计时开始
const startPhoneCallTimer = () => {
  stopPhoneCallTimer();
  phoneCallTimer = setInterval(() => {
    phoneCallDuration.value++;
  }, 1000);
};

// 通话计时停止
const stopPhoneCallTimer = () => {
  if (phoneCallTimer) {
    clearInterval(phoneCallTimer);
    phoneCallTimer = null;
  }
};

// 格式化通话时长
const formatPhoneCallDuration = (seconds) => {
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  const s = seconds % 60;
  const pad = (n) => String(n).padStart(2, '0');
  return h > 0 ? `${pad(h)}:${pad(m)}:${pad(s)}` : `${pad(m)}:${pad(s)}`;
};

// 电话模式：启动自动监听（实时对话，无需按住）
const startPhoneAutoListen = () => {
  // 播放中不监听，播放结束后由 watch(isSpeaking) 重新启动
  if (!isPhoneMode.value) return;
  if (isRecording.value) return; // 已在监听中，防止重复启动
  if (!micPermissionGranted.value) {
    // 等待权限获取后重试
    setTimeout(() => {
      if (isPhoneMode.value) startPhoneAutoListen();
    }, 1000);
    return;
  }

  unlockSpeechSynthesis();

  // 清理上一轮残留的识别实例：解除回调并 abort，避免旧实例 onend 误重启新实例、
  // 或旧实例占用语音服务导致几轮后识别失效（Chrome Web Speech 多实例互相干扰）
  if (recognition.value) {
    const old = recognition.value;
    try { old.onend = null; old.onerror = null; old.onresult = null; old.abort(); } catch (e) { /* ignore */ }
  }

  const rec = initSpeechRecognition();
  if (!rec) return;
  recognition.value = rec;

  isRecording.value = true;
  isRecognizing.value = false;
  resetPreviewTextBuffer();
  phoneLastSpeechTime = Date.now();

  rec.onresult = (event) => {
    phoneLastSpeechTime = Date.now();

    // 从完整的 results 数组重建文本（兼容原生 SpeechRecognition 累积和 AliAsrAdapter 替换两种模式）
    let finalText = '';
    let interimText = '';
    for (let i = 0; i < event.results.length; i++) {
      const result = event.results[i];
      if (result.isFinal) {
        finalText += result[0].transcript;
      } else {
        interimText = result[0].transcript;
      }
    }
    const fullText = finalText + interimText;
    updatePreviewText(fullText);

    // 检测到句末标点（。！？.!?）的 final 结果时立即发送，不等静默超时
    // 使用 fullText（累积全部文本）而非 lastResult 单句，因为长句可能被 VAD 切分，
    // 最后一句不带标点但整体文本末尾有标点
    const lastResult = event.results[event.results.length - 1];
    if (lastResult && lastResult.isFinal && /[。！？.!?]\s*$/.test(fullText)) {
      // 立即刷新 buffer，确保 recognizedPreviewText 是最新的
      if (previewTextRafId) {
        cancelAnimationFrame(previewTextRafId);
        previewTextRafId = null;
      }
      flushPreviewText();
      // 防重复：避免在通话中、TTS 播放中状态下重复触发
      if (!isPhoneMode.value || isSpeaking.value || window.speechSynthesis.speaking) return;
      const text = recognizedPreviewText.value.trim();
      if (text) {
        sendPhoneMessage();
      }
    }
  };

  rec.onerror = (event) => {
    console.error('语音识别错误:', event.error);
    if (event.error === 'aborted' || event.error === 'no-speech') return;
    if (event.error === 'not-allowed' || event.error === 'service-not-allowed') {
      message.error('麦克风权限被拒绝');
    } else {
      message.error('语音识别失败: ' + (event.error || '未知错误'));
    }
    isRecording.value = false;
    // 电话模式下识别意外失败，自动重建实例恢复监听
    if (isPhoneMode.value) {
      setTimeout(() => {
        if (isPhoneMode.value) startPhoneAutoListen();
      }, 300);
    }
  };

  rec.onend = () => {
    // 旧实例（已被新实例取代）的 onend：直接返回
    if (recognition.value !== rec) return;
    // 电话模式下自动重启识别（浏览器可能自动停止）
    if (isPhoneMode.value && isRecording.value) {
      // 不调用 rec.start() —— AliAsrAdapter._fireEnd() 已把 this.onend 置 null，
      // 复用旧实例会导致新 ASR 的错误/结束事件无法上报，识别静默死亡。
      isRecording.value = false;
      startPhoneAutoListen();
    } else {
      isRecording.value = false;
    }
  };

  try {
    rec.start();
  } catch (err) {
    console.error('启动语音识别失败:', err);
    isRecording.value = false;
    setTimeout(() => {
      if (isPhoneMode.value && !isSpeaking.value) {
        startPhoneAutoListen();
      }
    }, 500);
  }

  // 启动静默检测：用户停说话1.8秒后自动发送（TTS 播放中不发送）
  stopPhoneSilenceTimer();
  phoneSilenceTimer = setInterval(() => {
    if (!isPhoneMode.value) {
      stopPhoneSilenceTimer();
      return;
    }
    // TTS 播放中不发送消息（播放时录音已关闭，此检查作为安全兜底）
    if (isSpeaking.value || window.speechSynthesis.speaking || window.speechSynthesis.pending) {
      return;
    }
    const silenceDuration = Date.now() - phoneLastSpeechTime;
    // 立即刷新 buffer，确保检测到最新的识别文本
    if (previewTextRafId) {
      cancelAnimationFrame(previewTextRafId);
      previewTextRafId = null;
    }
    flushPreviewText();
    if (silenceDuration > PHONE_SILENCE_THRESHOLD && recognizedPreviewText.value.trim()) {
      sendPhoneMessage();
    }
  }, 300);
};

// 停止静默检测定时器
const stopPhoneSilenceTimer = () => {
  if (phoneSilenceTimer) {
    clearInterval(phoneSilenceTimer);
    phoneSilenceTimer = null;
  }
};

// 停止电话模式自动监听
const stopPhoneAutoListen = () => {
  stopPhoneSilenceTimer();
  isRecording.value = false;
  isRecognizing.value = false;
  if (recognition.value) {
    try { recognition.value.abort(); } catch (e) { /* ignore */ }
  }
  resetPreviewTextBuffer();
};

// 电话模式：静默触发后自动发送消息
const sendPhoneMessage = () => {
  if (previewTextRafId) {
    cancelAnimationFrame(previewTextRafId);
    previewTextRafId = null;
  }
  flushPreviewText();
  let text = recognizedPreviewText.value.trim();

  // 如果正在发送中，中断上一次并把新旧文本合并一起发送
  if (isSending.value) {
    const prevText = lastSentMessage.value || '';
    stopMessage();
    text = (prevText + text).trim();
  }

  if (phoneSubtitleEnabled.value) {
    // 字幕模式：不停止识别，重置缓冲区让新的识别结果重新累积，实现连续聆听
    if (recognition.value && recognition.value.resetBuffer) {
      recognition.value.resetBuffer();
    }
    resetPreviewTextBuffer();
    phoneLastSpeechTime = Date.now(); // 重置静默计时，避免立即触发再次发送
    // 重新启动静默检测，监听下一段语音
    stopPhoneSilenceTimer();
    phoneSilenceTimer = setInterval(() => {
      if (!isPhoneMode.value) {
        stopPhoneSilenceTimer();
        return;
      }
      if (isSpeaking.value || window.speechSynthesis.speaking || window.speechSynthesis.pending) {
        return;
      }
      const silenceDuration = Date.now() - phoneLastSpeechTime;
      if (previewTextRafId) {
        cancelAnimationFrame(previewTextRafId);
        previewTextRafId = null;
      }
      flushPreviewText();
      if (silenceDuration > PHONE_SILENCE_THRESHOLD && recognizedPreviewText.value.trim()) {
        sendPhoneMessage();
      }
    }, 300);
  } else {
    // 非字幕模式：停止识别，等 AI 回复播报完后再恢复
    stopPhoneSilenceTimer();
    isRecording.value = false;
    if (recognition.value) {
      try { recognition.value.stop(); } catch (e) { /* ignore */ }
    }
    resetPreviewTextBuffer();
  }

  if (!text) {
    if (!phoneSubtitleEnabled.value) {
      setTimeout(() => {
        if (isPhoneMode.value) startPhoneAutoListen();
      }, 300);
    }
    return;
  }

  // 正常发送
  newMessage.value = text;
  sendMessage();
  // 字幕模式下识别已在运行，无需恢复；非字幕模式等 watch(isSpeaking) 播完恢复
};

// 挂断电话
const hangUpPhone = () => {
  resetPhoneCallState();
  // 退出电话模式
  isPhoneMode.value = false;
  phoneModeCollapsed.value = false;
  // 恢复之前的语音模式状态
  isVoiceMode.value = previousVoiceMode.value;
};

// 播放AI语音（TTS）
// 清理文本用于语音播放：去除表情、特殊符号、标点、Markdown语法等
const sanitizeTextForTTS = (text) => {
  if (!text) return '';
  let t = text;
  // 去除表情符号（emoji）
  t = t.replace(/[\u{1F300}-\u{1F9FF}\u{2600}-\u{26FF}\u{2700}-\u{27BF}\u{1F600}-\u{1F64F}\u{1F680}-\u{1F6FF}\u{1F1E0}-\u{1F1FF}\u{1F900}-\u{1F9FF}\u{1FA00}-\u{1FA6F}\u{1FA70}-\u{1FAFF}\u{200D}\u{FE00}-\u{FE0F}]/gu, ' ');
  // 去除Markdown代码块 ```...```
  t = t.replace(/```[\s\S]*?```/g, ' ');
  // 去除行内代码 `...`
  t = t.replace(/`[^`]*`/g, ' ');
  // 去除Markdown链接 [text](url) → text
  t = t.replace(/\[([^\]]+)\]\([^)]*\)/g, '$1');
  // 去除Markdown图片 ![alt](url)
  t = t.replace(/!\[[^\]]*\]\([^)]*\)/g, ' ');
  // 去除Markdown加粗/斜体标记 **text** *text*
  t = t.replace(/\*\*([^*]+)\*\*/g, '$1');
  t = t.replace(/\*([^*]+)\*/g, '$1');
  t = t.replace(/__([^_]+)__/g, '$1');
  t = t.replace(/_([^_]+)_/g, '$1');
  // 去除Markdown标题 # 
  t = t.replace(/^#{1,6}\s+/gm, '');
  // 去除URL
  t = t.replace(/https?:\/\/[^\s]+/g, ' ');
  // 去除中文标点符号
  t = t.replace(/[，。！？、；：""''（）【】《》〈〉…—·！]/g, ' ');
  // 去除英文标点符号
  t = t.replace(/[,.!?;:"'()\[\]{}<>]/g, ' ');
  // 去除多余空白
  t = t.replace(/\s+/g, ' ').trim();
  return t;
};

// 获取最自然的中文语音（普通话，排除粤语/台湾音）
let cachedBestVoice = null;
let speechUnlocked = false; // 语音合成是否已解锁（浏览器自动播放策略）

// 在用户手势中解锁语音合成（解决首次自动播放被阻止的问题）
const unlockSpeechSynthesis = () => {
  if (speechUnlocked) return;
  try {
    const unlocker = new SpeechSynthesisUtterance('');
    unlocker.volume = 0;
    unlocker.lang = 'cmn-Hans-CN';
    window.speechSynthesis.speak(unlocker);
    window.speechSynthesis.cancel();
    speechUnlocked = true;
    console.log('语音合成已解锁');
  } catch (e) {
    // ignore
  }
};
const getBestChineseVoice = () => {
  if (cachedBestVoice) return cachedBestVoice;
  const voices = window.speechSynthesis.getVoices();  

  // 只选择普通话语音（严格排除粤语/台湾/繁体）
  const mandarinVoices = voices.filter((v) => {
    if (!v.lang) return false;
    const lang = v.lang.toLowerCase();
    // 排除所有粤语和台湾音变体
    if (lang.includes('hk') || lang.includes('tw') || lang.includes('yue') || lang.includes('hant')) return false;
    // 必须是普通话：zh-CN 或 cmn-Hans-CN
    if (lang === 'zh-cn' || lang === 'cmn-hans-cn') return true;
    // 其他 zh-* 只在明确排除了粤语的情况下才接受
    return lang.startsWith('zh') && !lang.includes('hk') && !lang.includes('tw');
  }); 
  if (mandarinVoices.length === 0) {
    console.warn('[TTS] 未找到任何普通话语音！将使用 utterance.lang 让浏览器自动选择');
    cachedBestVoice = null;
    return null;
  }

  // 排除 Preview/Experimental 等实验性语音
  const stableVoices = mandarinVoices.filter(
    (v) => !v.name.toLowerCase().includes('preview') && !v.name.toLowerCase().includes('experimental')
  );

  // 优先选择本地服务的语音（响应更快）
  const localVoices = stableVoices.filter((v) => v.localService);

  // 普通话女声优先级关键词
  const preferredKeywords = [
    'yaoyao', 'yaoyao-neural', 'huihui', 'xiaoxiao', 'xiaoyi',
    'xiaomeng', 'xiaorou', 'yunxi', 'yunjian', 'yunyang',
    'yunkang', 'yunxia', 'tingting'
  ];

  // 优先匹配含关键词的本地语音
  let best = localVoices.find((v) =>
    preferredKeywords.some((k) => v.name.toLowerCase().includes(k))
  );

  // 退而求其次：stable 语音中匹配关键词
  if (!best) {
    best = stableVoices.find((v) =>
      preferredKeywords.some((k) => v.name.toLowerCase().includes(k))
    );
  }

  // 再退而求其次：第一个非 Default 非 Preview 的
  if (!best && stableVoices.length > 0) {
    best = stableVoices.find((v) => !v.name.toLowerCase().includes('default')) || stableVoices[0];
  }

  // 最后兜底：第一个普通话语音
  if (!best) best = mandarinVoices[0];

  console.log('[TTS] 选中语音:', best ? `${best.name} (${best.lang})` : '无');
  cachedBestVoice = best;
  return best;
};

// 初始化时加载语音列表（某些浏览器需要异步加载）
if ('speechSynthesis' in window) {
  window.speechSynthesis.onvoiceschanged = () => {
    cachedBestVoice = null;
    getBestChineseVoice();
  };
}

// ========== 非流式 TTS：逐句播放（支持实时倍速调整）==========

let staticSentenceList = []; // 句子列表
let staticSentenceIndex = 0; // 下一句的索引
let staticPlaybackMsgId = null; // 当前播放的消息ID
let staticPlaybackGen = 0; // 播换代次（递增使旧回调失效，防止竞争）

// 将文本分割成句子
const splitTextIntoSentences = (text) => {
  if (!text || !text.trim()) return [];
  const sentences = [];
  let start = 0;
  for (let i = 0; i < text.length; i++) {
    if (/[。！？.!?\n]/.test(text[i])) {
      const s = text.substring(start, i + 1).trim();
      if (s) sentences.push(s);
      start = i + 1;
    }
  }
  if (start < text.length) {
    const r = text.substring(start).trim();
    if (r) sentences.push(r);
  }
  return sentences.length > 0 ? sentences : [text.trim()];
};

// 播放下一句（非流式，每句读取最新倍速）
const playNextStaticSentence = (gen) => {
  if (gen !== staticPlaybackGen) return; // 被新播放取代
  if (!staticPlaybackMsgId || staticSentenceIndex >= staticSentenceList.length) {
    resetSpeakingState();
    staticPlaybackMsgId = null;
    staticSentenceList = [];
    staticSentenceIndex = 0;
    return;
  }

  const sentence = staticSentenceList[staticSentenceIndex];
  staticSentenceIndex++;

  const utterance = new SpeechSynthesisUtterance(sentence);
  utterance.lang = 'zh-CN';
  const bestVoice = getBestChineseVoice();
  if (bestVoice) {
    utterance.voice = bestVoice; // 有普通话语音时才设置
  }
  // 没有普通话语音时不设置 voice，浏览器会根据 lang='zh-CN' 自动选择
  utterance.pitch = 1.0;
  utterance.rate = voiceSpeed.value; // 每句读取最新倍速
  // 电话模式降低音量，减弱扬声器回声对麦克风识别的干扰（与 speakSentence 保持一致）
  utterance.volume = isPhoneMode.value ? 0.6 : 1.0;

  utterance.onstart = () => {
    if (gen !== staticPlaybackGen) return;
    isSpeaking.value = true;
  };
  utterance.onend = () => {
    if (gen !== staticPlaybackGen) return;
    playNextStaticSentence(gen);
  };
  utterance.onerror = () => {
    if (gen !== staticPlaybackGen) return;
    playNextStaticSentence(gen);
  };

  window.speechSynthesis.speak(utterance);
};

const playAIVoice = (message) => {
  if (!message || !message.content) return;

  // 如果正在播放同一条消息，则停止
  if (isSpeaking.value && currentSpeakingMsgId.value === message.id) {
    staticPlaybackGen++; // 递增代次，使旧回调失效
    window.speechSynthesis.cancel();
    streamingTtsActive = false;
    resetSpeakingState();
    staticPlaybackMsgId = null;
    staticSentenceList = [];
    staticSentenceIndex = 0;
    return;
  }

  // 停止之前的播放（包括流式播放）
  staticPlaybackGen++; // 递增代次，使旧回调失效
  window.speechSynthesis.cancel();
  streamingTtsActive = false;
  resetSpeakingState();

  // 去除HTML标签获取纯文本
  // 现在 message.content 是原始 markdown（含 ![generated](url) 文生图链接），需要先转成 HTML 再去标签，
  // 否则 TTS 会读出"感叹号 方括号 generated 圆括号 https..."这种垃圾内容。
  // 图片语法先替换成"[图片]"，避免 marked 转成 <img alt="generated"> 后 textContent 读出"generated"这个无意义的 alt 文字。
  const textForTTS = message.content
    .replace(/!\[.*?\]\(.*?\)/g, '[图片]')  // 图片 → [图片]
    .replace(/\[([^\]]*)\]\(.*?\)/g, '$1'); // 链接 [text](url) → text（只读链接文字，不读 URL）
  const tempDiv = document.createElement('div');
  tempDiv.innerHTML = renderMarkdown(textForTTS);
  const plainText = (tempDiv.textContent || tempDiv.innerText || '').trim();
  if (!plainText) return;

  // 清理文本：去除表情、标点、特殊符号等，只保留纯文字
  const cleanText = sanitizeTextForTTS(plainText);
  if (!cleanText) return;

  // 分割成句子，逐句播放（支持实时倍速调整）
  staticSentenceList = splitTextIntoSentences(cleanText);
  staticSentenceIndex = 0;
  staticPlaybackMsgId = message.id;

  const gen = staticPlaybackGen;
  currentSpeakingMsgId.value = message.id;
  isSpeaking.value = true;

  playNextStaticSentence(gen);
  startSpeakingCheck();
};

// 倍速变化时实时调整：取消当前句子，从当前句重新开始（新倍速）
watch(voiceSpeed, () => {
  // 非流式播放中：立即从当前句子重新播放（新倍速）
  if (isSpeaking.value && staticPlaybackMsgId && !streamingTtsActive) {
    staticPlaybackGen++; // 递增代次，使旧 onend 失效
    staticSentenceIndex = Math.max(0, staticSentenceIndex - 1); // 回退到当前句
    window.speechSynthesis.cancel();
    const gen = staticPlaybackGen;
    setTimeout(() => {
      if (gen === staticPlaybackGen && staticPlaybackMsgId) {
        playNextStaticSentence(gen);
      }
    }, 50);
  }
  // 流式播放中：当前句子播完后，下一句自动使用新倍速（speakSentence 每次读取 voiceSpeed.value）
});

// ========== 流式 TTS：边接收边播放 ==========

let streamingTtsPlayedLength = 0; // 已送入 TTS 的文本长度
let streamingTtsActive = false; // 流式 TTS 是否激活
let ttsUtteranceCount = 0; // 当前排队的 utterance 数量
let streamingSentenceQueue = []; // 流式待播放句子队列：上一句播完后才播下一句，避免 Chrome speechSynthesis 队列堆积导致卡顿
let streamingIsPlaying = false; // 流式是否有句子正在播放
let lastStreamSpeakTime = 0; // 上次调用 speechSynthesis.speak() 的时间戳，用于轮询兜底的宽限期
let speakingCheckTimer = null; // 轮询定时器：检测 TTS 是否已停止
let userStoppedSending = false; // 用户主动停止发送，阻止后续自动播放

// 重置播放状态（统一出口）
const resetSpeakingState = () => {
  isSpeaking.value = false;
  currentSpeakingMsgId.value = null;
  ttsUtteranceCount = 0;
  streamingSentenceQueue = [];
  streamingIsPlaying = false;
  lastStreamSpeakTime = 0;
  stopSpeakingCheck();
};

// 启动轮询：检测 speechSynthesis 是否已实际停止（onend 不可靠的兜底方案）
const startSpeakingCheck = () => {
  stopSpeakingCheck();
  speakingCheckTimer = setInterval(() => {
    // 顺序播放队列兜底：Chrome utterance.onend 在移动端经常不触发，
    // 导致队列卡住（播完一句就停）。检测到当前句子已播完但 onend 没触发时，手动推进。
    // 加 500ms 宽限期避免与 speak() 调用竞态（speak 后 pending 可能未立即置 true）
    // 注意：不检查 streamingTtsActive，因为 finishStreamingTTS 后 streamingTtsActive=false 但队列可能还有剩余句子
    if (streamingIsPlaying && !window.speechSynthesis.speaking && !window.speechSynthesis.pending && (Date.now() - lastStreamSpeakTime > 500)) {
      streamingIsPlaying = false;
      playNextStreamingSentence();
      return;
    }
    // 安全网：队列有积压但没在播放（speakSentence 入队后 playNextStreamingSentence 未触发）
    if (!streamingIsPlaying && streamingSentenceQueue.length > 0) {
      playNextStreamingSentence();
      return;
    }
    // speechSynthesis 既不在播放也没有排队，但 isSpeaking 仍为 true → 状态卡住了
    if (isSpeaking.value && !window.speechSynthesis.speaking && !window.speechSynthesis.pending && !streamingTtsActive) {
      resetSpeakingState();
      return;
    }
    // 兜底：speechSynthesis 正在播放但 isSpeaking 未置 true（移动端 utterance.onstart 偶发不触发）
    if (!isSpeaking.value && (window.speechSynthesis.speaking || window.speechSynthesis.pending)) {
      isSpeaking.value = true;
    }
    // Chrome 15秒暂停 bug：长文本会自动暂停，定期 resume 保持播放
    if (window.speechSynthesis.speaking && window.speechSynthesis.paused) {
      window.speechSynthesis.resume();
    }
  }, 300);
};

const stopSpeakingCheck = () => {
  if (speakingCheckTimer) {
    clearInterval(speakingCheckTimer);
    speakingCheckTimer = null;
  }
};

// 开始流式 TTS
const startStreamingTTS = () => {
  if (!isVoiceMode.value) return;
  // 字幕模式下不播报语音，保持持续监听
  if (isPhoneMode.value && phoneSubtitleEnabled.value) return;
  // 播放时关闭录音，避免麦克风干扰播放
  if (isPhoneMode.value) {
    stopPhoneAutoListen();
  }
  window.speechSynthesis.cancel();
  streamingTtsPlayedLength = 0;
  streamingTtsActive = true;
  ttsUtteranceCount = 0;
  streamingSentenceQueue = [];
  streamingIsPlaying = false;
  lastStreamSpeakTime = 0;
  isSpeaking.value = false;
  currentSpeakingMsgId.value = null;
  phoneLastSpeechTime = 0;
  resetPreviewTextBuffer();
  startSpeakingCheck();
};

// 播放队列中的下一句（流式顺序播放：上一句 onend 后才 speak 下一句，避免 utterance 堆积卡顿）
const playNextStreamingSentence = () => {
  // 队列空：暂无可播放的句子
  if (streamingSentenceQueue.length === 0) {
    streamingIsPlaying = false;
    // 流式已结束且队列空 → 整段播放完成，重置状态
    if (!streamingTtsActive) {
      resetSpeakingState();
    }
    return;
  }
  streamingIsPlaying = true;
  const cleanText = streamingSentenceQueue.shift();

  const utterance = new SpeechSynthesisUtterance(cleanText);
  utterance.lang = 'zh-CN';
  const bestVoice = getBestChineseVoice();
  if (bestVoice) {
    utterance.voice = bestVoice; // 有普通话语音时才设置
  }
  // 没有普通话语音时不设置 voice，浏览器会根据 lang='zh-CN' 自动选择
  utterance.pitch = 1.0;
  utterance.rate = voiceSpeed.value; // 每句读取最新倍速
  utterance.volume = isPhoneMode.value ? 0.6 : 1.0;

  utterance.onstart = () => {
    isSpeaking.value = true;
    startSpeakingCheck();
  };
  // 上一句播完才播下一句（顺序播放，不依赖 Chrome 队列）
  utterance.onend = () => {
    playNextStreamingSentence();
  };
  utterance.onerror = () => {
    playNextStreamingSentence();
  };

  window.speechSynthesis.speak(utterance);
  lastStreamSpeakTime = Date.now();
};

// 播放单个句子（入队，等上一句播完再播）
const speakSentence = (text) => {
  if (!text || !text.trim()) return;
  const cleanText = sanitizeTextForTTS(text);
  if (!cleanText) return;

  // 入队，若当前无句子在播则立即开始播放下一句
  streamingSentenceQueue.push(cleanText);
  if (!streamingIsPlaying) {
    playNextStreamingSentence();
  }
};

// 流式播放：从累积文本中提取新的完整句子并播放
const streamTTS = (fullText) => {
  if (!isVoiceMode.value || !streamingTtsActive || !fullText) return;

  // 在已播放位置之后，查找待播放的文本
  const remaining = fullText.substring(streamingTtsPlayedLength);
  if (!remaining || remaining.length < 2) return;

  // 1. 优先找句子结束符（强分割点：。！？.!?\n）
  const sentenceEndRegex = /[。！？.!?\n]/g;
  let lastSentenceEnd = -1;
  let match;
  while ((match = sentenceEndRegex.exec(remaining)) !== null) {
    lastSentenceEnd = match.index + 1;
  }

  if (lastSentenceEnd > 0) {
    // 有完整句子，立即播放
    const newSentences = remaining.substring(0, lastSentenceEnd);
    speakSentence(newSentences);
    streamingTtsPlayedLength += lastSentenceEnd;
    return;
  }

  // 2. 没有句子结束符时，按累积长度决定是否提前播放（避免第一句话太长时等太久）
  const MAX_WAIT_LENGTH = 30; // 超过30字强制播放（无标点也切）
  const MIN_WEAK_BREAK_LENGTH = 8; // 超过8字时，逗号/分号也作为分割点

  if (remaining.length >= MAX_WAIT_LENGTH) {
    // 累积文本已超过最大等待长度，强制播放
    speakSentence(remaining);
    streamingTtsPlayedLength += remaining.length;
    return;
  }

  if (remaining.length >= MIN_WEAK_BREAK_LENGTH) {
    // 检查是否有逗号/分号等弱分割点
    const weakBreakRegex = /[，,；;、：:]/g;
    let lastWeakBreak = -1;
    while ((match = weakBreakRegex.exec(remaining)) !== null) {
      lastWeakBreak = match.index + 1;
    }
    if (lastWeakBreak > 0) {
      const partial = remaining.substring(0, lastWeakBreak);
      speakSentence(partial);
      streamingTtsPlayedLength += lastWeakBreak;
    }
  }
};

// 完成流式播放：播放剩余的未完成文本
const finishStreamingTTS = (fullText, msgId) => {
  if (!isVoiceMode.value) return;
  // 流式未激活（例如中途被停止/切换），由 watch 自动播放处理
  if (!streamingTtsActive) return;

  // 播放剩余文本
  const remaining = fullText.substring(streamingTtsPlayedLength);
  if (remaining.trim()) {
    speakSentence(remaining);
  }
  streamingTtsPlayedLength = fullText.length;
  streamingTtsActive = false;

  // 只有实际有句子在播放或排队时才设置状态（用于语音条动画）
  // 非流式场景（没有收到任何流式文本）队列空且未播放，不设置状态，
  // 由下方 watch 检测到 !isSpeaking 后调用 autoPlayLatestAIVoice 常规播放
  if (streamingIsPlaying || streamingSentenceQueue.length > 0) {
    currentSpeakingMsgId.value = msgId;
    isSpeaking.value = true;
    startSpeakingCheck(); // 确保轮询兜底检测已启动
  }
};

// 自动播放最新AI消息
const autoPlayLatestAIVoice = () => {
  if (!isVoiceMode.value) return;
  if (isSending.value) return;
  // 字幕模式下不播报语音
  if (isPhoneMode.value && phoneSubtitleEnabled.value) return;
  const lastMsg = messages.value[messages.value.length - 1];
  if (lastMsg && !lastMsg.isSend && lastMsg.content && lastMsg.content.trim()) {
    console.log('自动播放AI语音:', lastMsg.content.substring(0, 30));
    nextTick(() => {
      playAIVoice(lastMsg);
    });
  }
};

// 监听消息变化，自动播放AI语音
watch(
  () => messages.value.length,
  (newLen) => {
    // 流式 TTS 激活时跳过（由 finishStreamingTTS 处理播放）
    // isSpeaking 已为 true 时跳过（finishStreamingTTS 已开始播放，避免 playAIVoice 误判为停止）
    // userStoppedSending 时跳过（用户主动停止发送，阻止 SignalR 延迟完成事件触发自动播放）
    if (newLen > 0 && isVoiceMode.value && !isSending.value && !streamingTtsActive && !isSpeaking.value && !userStoppedSending) {
      autoPlayLatestAIVoice();
    }
  }
);

// 关闭语音模式时停止所有语音
watch(isVoiceMode, async (newVal) => {
  if (newVal) {
    // 开启语音模式时：解锁语音合成 + 提前获取阿里云 ASR Token + 申请麦克风权限
    unlockSpeechSynthesis();
    await fetchAliAsrToken();
    await ensureMicrophonePermission();
  } else {
    window.speechSynthesis.cancel();
    streamingTtsActive = false;
    streamingTtsPlayedLength = 0;
    staticPlaybackGen++; // 使旧回调失效
    staticPlaybackMsgId = null;
    staticSentenceList = [];
    staticSentenceIndex = 0;
    resetSpeakingState();
    micPermissionGranted.value = false;
    if (pendingStopTimer) {
      clearTimeout(pendingStopTimer);
      pendingStopTimer = null;
    }
    if (recognition.value && (isRecording.value || isRecognizing.value)) {
      try { recognition.value.abort(); } catch (e) { /* ignore */ }
    }
    isRecording.value = false;
    isRecognizing.value = false;
    resetPreviewTextBuffer();
    voiceSentHint.value = '';
  }
});

// 转文字开关变化时，保持滚动到最底部（避免内容高度变化导致跳动）
watch(showTextInVoiceMode, () => {
  nextTick(() => {
    nextTick(() => {
      if (messagesContainer.value) {
        messagesContainer.value.scrollTop = messagesContainer.value.scrollHeight;
      }
    });
  });
});

// 电话模式：AI回复播放结束后重置录音，重新开始监听
watch(isSpeaking, (newVal, oldVal) => {
  if (!isPhoneMode.value) return;
  // 字幕模式下识别一直运行，不需要重启
  if (phoneSubtitleEnabled.value) return;
  // TTS 播放结束 → 停止当前识别，重置后重新开始监听
  if (oldVal && !newVal) {
    setTimeout(() => {
      if (isPhoneMode.value && !isSpeaking.value) {
        // 用户正在说话中，不中断识别
        if (Date.now() - phoneLastSpeechTime < PHONE_SILENCE_THRESHOLD) return;
        if (recognition.value) {
          try { recognition.value.abort(); } catch (e) { /* ignore */ }
        }
        isRecording.value = false;
        resetPreviewTextBuffer();
        startPhoneAutoListen();
      }
    }, 300);
  }
});

// 电话模式：非流式场景（isSpeaking从未true），发送结束后恢复监听
watch(isSending, (newVal, oldVal) => {
  if (!isPhoneMode.value) return;
  // 字幕模式下识别一直运行，不需要重启
  if (phoneSubtitleEnabled.value) return;
  // 发送结束且未进入播放状态 → 恢复监听
  if (oldVal && !newVal && !isSpeaking.value) {
    setTimeout(() => {
      if (isPhoneMode.value && !isSending.value && !isSpeaking.value) {
        // 用户正在说话中，不中断识别、不重置 buffer
        if (Date.now() - phoneLastSpeechTime < PHONE_SILENCE_THRESHOLD) return;
        if (recognition.value) {
          try { recognition.value.abort(); } catch (e) { /* ignore */ }
        }
        isRecording.value = false;
        resetPreviewTextBuffer();
        startPhoneAutoListen();
      }
    }, 300);
  }
});

// 字幕开启时立即停止播放中的语音，恢复监听
watch(phoneSubtitleEnabled, (newVal) => {
  if (!isPhoneMode.value || !newVal) return;
  if (isSpeaking.value || window.speechSynthesis.speaking) {
    window.speechSynthesis.cancel();
    streamingTtsActive = false;
    streamingTtsPlayedLength = 0;
    staticPlaybackMsgId = null;
    staticSentenceList = [];
    staticSentenceIndex = 0;
    resetSpeakingState();
    // 恢复监听
    if (recognition.value) {
      try { recognition.value.abort(); } catch (e) { /* ignore */ }
    }
    isRecording.value = false;
    resetPreviewTextBuffer();
    setTimeout(() => {
      if (isPhoneMode.value) startPhoneAutoListen();
    }, 300);
  }
});

// 字幕面板自动滚动到底部
let phoneSubtitleScrollRaf = null;
watch([() => phoneMessages.value.length, () => {
  const msgs = phoneMessages.value;
  return msgs.length ? msgs[msgs.length - 1].content : '';
}], () => {
  if (!phoneSubtitleEnabled.value) return;
  if (phoneSubtitleScrollRaf) return;
  phoneSubtitleScrollRaf = requestAnimationFrame(() => {
    phoneSubtitleScrollRaf = null;
    if (phoneSubtitlePanel.value) {
      phoneSubtitlePanel.value.scrollTop = phoneSubtitlePanel.value.scrollHeight;
    }
  });
});

// 分页相关变量
const currentPage = ref(1);
const hasMoreMessages = ref(true);
const loadingMessages = ref(false);
const pageSize = ref(50); // 每页消息数量（提问、回复各占一行，约 25 轮问答）

// 智能体相关
const aiApps = ref([]); // 存储智能体列表
const selectedAiApp = ref(null); // 存储选中的智能体

// ==== 当前会话上下文使用量 ====
const contextUsage = ref(null);

const formatUsageToken = (count) => {
  if (!count && count !== 0) return "0";
  return Number(count).toLocaleString("zh-CN");
};

const contextUsagePercent = computed(() => {
  const usage = contextUsage.value;
  if (!usage || !usage.maxTokens) return 0;
  const percent = usage.percent ?? Math.round(((usage.usedTokens || 0) * 100) / usage.maxTokens);
  return Math.min(100, Math.max(0, percent));
});

// 达到自动压缩触发比例先变黄（提示即将压缩），90% 以上变红
const contextUsageLevel = computed(() => {
  const percent = contextUsagePercent.value;
  if (percent >= 90) return "danger";
  if (contextUsage.value?.triggerRatio > 0 && percent >= contextUsage.value.triggerRatio) return "warn";
  return "normal";
});

// 圆圈颜色：与分级一致
const contextUsageColor = computed(() => {
  if (contextUsageLevel.value === "danger") return "#ff4d4f";
  if (contextUsageLevel.value === "warn") return "#faad14";
  return "#00c8ff";
});

const loadContextUsage = async () => {
  const chatId = activeConversationId.value;
  if (!chatId) {
    contextUsage.value = null;
    return;
  }
  try {
    const response = await getAIChatContextUsage(chatId);
    // 请求期间切换了会话就丢弃结果，避免把 A 会话的用量显示到 B 会话
    if (chatId !== activeConversationId.value) return;
    contextUsage.value = response?.code === 200 ? (response.data || null) : null;
  } catch (error) {
    // 用量只是辅助信息，获取失败不影响对话
    console.warn("获取上下文使用量失败:", error);
  }
};

// 复制功能
const copyMessageContent = async (content) => {
  if (!content) {
    message.warning('没有可复制的内容');
    return;
  }

  try {
    // 优先使用 clipboard API
    if (navigator.clipboard) {
      await navigator.clipboard.writeText(content);
      message.success('内容已复制到剪贴板');
    } else {
      // 降级方案：使用 textarea
      const textarea = document.createElement('textarea');
      textarea.value = content;
      textarea.style.position = 'fixed';
      textarea.style.left = '-9999px';
      document.body.appendChild(textarea);
      textarea.select();
      document.execCommand('copy');
      document.body.removeChild(textarea);
      message.success('内容已复制到剪贴板');
    }
  } catch (err) {
    console.error('复制失败:', err);
    message.error('复制失败');
  }
};

// 将消息内容中的 URL 转换为可点击的链接
const formatMessageContent = (content) => {
  if (!content) return '';

  const urlRegex = /https?:\/\/[^\s<>"']+/gi;

  const escapeHtml = (str) =>
    str.replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

  return content.replace(urlRegex, (url) => {
    let cleanUrl = url;

    // 1. 去掉末尾的 .,;:!? 和 Markdown 符号 * _ ~ `
    cleanUrl = cleanUrl.replace(/[.,;:!?*_~`]+$/, '');
    // 2. 循环去掉不成对的 ) ] } ' "
    while (/[)}\]'"`]$/.test(cleanUrl)) {
      const last = cleanUrl.slice(-1);
      const openMap = { ')': '(', ']': '[', '}': '{', "'": "'", '"': '"', '`': '`' };
      if (cleanUrl.includes(openMap[last])) break;
      cleanUrl = cleanUrl.slice(0, -1);
    }

    // 必须仍是 http(s) 开头
    if (!/^https?:\/\//i.test(cleanUrl)) return url;

    const safeUrl = escapeHtml(cleanUrl);

    const docContent = `<!DOCTYPE html>
<html>
<head><meta charset="UTF-8"><style>body{margin:0;font:14px/1.5 sans-serif;}a{color:#1a73e8;text-decoration:none;word-break:break-all;}a:hover{text-decoration:underline;}</style></head>
<body><a href="${safeUrl}" target="_blank" rel="noopener noreferrer">${safeUrl}</a></body>
</html>`;

    const safeSrcdoc = escapeHtml(docContent);

    // 高度设为 auto，并设最小高度，避免截断
   return `<iframe srcdoc="${safeSrcdoc}" sandbox="allow-same-origin allow-popups" style="border:none;width:100%;height:1.6em;display:inline-block;vertical-align:middle;" title="URL 预览"></iframe>`;
  });
};

// 从剪贴板提取文件：优先 items（保留多文件与类型），回退 files
const collectClipboardFiles = (clipboardData) => {
  if (!clipboardData) return [];
  const files = [];
  const seen = new Set();
  const push = (f) => {
    if (!f) return;
    const key = `${f.name}|${f.size}|${f.lastModified}`;
    if (seen.has(key)) return;
    seen.add(key);
    files.push(f);
  };
  if (clipboardData.items && clipboardData.items.length) {
    for (const item of clipboardData.items) {
      if (item.kind !== 'file') continue;
      push(item.getAsFile());
    }
  }
  if (!files.length && clipboardData.files && clipboardData.files.length) {
    for (const f of clipboardData.files) push(f);
  }
  return files;
};

// 粘贴截图默认名为 image.png / blob，按时间重命名便于区分
const normalizePastedFile = (file) => {
  const name = file.name || '';
  if (name && name !== 'image.png' && name !== 'blob') return file;
  const mime = file.type || 'image/png';
  const ext = (mime.split('/')[1] || 'png').split('+')[0];
  const now = new Date();
  const pad = (n) => String(n).padStart(2, '0');
  const stamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}_${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
  return new File([file], `粘贴图片_${stamp}.${ext}`, { type: mime, lastModified: now.getTime() });
};

// 粘贴图片/文件：剪贴板中的文件走上传接口，成功后加入待发送附件
const handleInputPaste = async (e) => {
  const files = collectClipboardFiles(e.clipboardData);
  if (!files.length) return;
  e.preventDefault();
  for (const rawFile of files) {
    try {
      const file = normalizePastedFile(rawFile);
      const fileId = (await uploadFile('AIChat', activeConversationId.value || '', 'chat', file)).data;
      const fileInfoResponse = await getFileInfoById(fileId);
      const fileInfo = fileInfoResponse.data || {};
      handleFileUploadSuccess({
        fileId,
        fileName: fileInfo.name || file.name,
        url: fileInfo.url || '',
        path: fileInfo.path || ''
      });
    } catch (error) {
      console.error('粘贴文件上传失败:', error);
      message.error(`文件 ${rawFile.name || ''} 上传失败`);
    }
  }
};

// 页面级粘贴监听：输入框未聚焦时 Ctrl+V 也能上传文件，纯文本不拦截
const onWindowPaste = (e) => {
  if (isReadonly.value || !activeConversation.value) return;
  handleInputPaste(e);
};
onMounted(() => {
  window.addEventListener('paste', onWindowPaste, true);
});
onUnmounted(() => {
  window.removeEventListener('paste', onWindowPaste, true);
});

// 文件上传成功处理
const handleFileUploadSuccess = (result) => {
  uploadedFileList.value.push({
    id: result.fileId,
    name: result.fileName,
    url: result.url,
    path: result.path
  });
  pendingFileNames.value.push(result.fileName);
  pendingFileUrls.value.push(result.url);
  nextTick(() => {
    if (fileUploadRef.value) {
      fileUploadRef.value.clearUploadedFiles();
    }
  });
  message.success('文件上传成功');
};

// 文件上传失败处理
const handleFileUploadError = (error) => {
  console.error('文件上传失败:', error);
  message.error('文件上传失败');
};

// 移除已上传文件
const removeUploadedFile = (index) => {
  uploadedFileList.value.splice(index, 1);
  pendingFileNames.value.splice(index, 1);
  pendingFileUrls.value.splice(index, 1);
};

// 清空文件列表
const clearUploadedFiles = () => {
  fileBackups.value = [...uploadedFileList.value];
  uploadedFileList.value = [];
  pendingFileNames.value = [];
  pendingFileUrls.value = [];
};

// 恢复文件列表（中止时）
const restoreUploadedFiles = () => {
  if (fileBackups.value.length > 0) {
    uploadedFileList.value = [...fileBackups.value];
    pendingFileNames.value = uploadedFileList.value.map(f => f.name);
    pendingFileUrls.value = uploadedFileList.value.map(f => f.url);
    fileBackups.value = [];
  }
};

// 获取对话列表
const loadConversations = async () => {
  loadingConversations.value = true;
  try {
    // 调用真实API获取对话列表
    const response = await getAIChatsMyPageData({
      pageNum: 1,
      pageSize: 100, // 获取足够多的对话记录
    });

    if (response && response.code === 200 && response.data) {
      if (response.data.data.length > 0) {
        conversations.value = response.data.data.map((item) => ({
          id: item.id,
          title: item.name,
          lastMessage: item.lastMessage,
          createdAt: item.createTime,
          updatedAt: item.updateTime,
          appId: item.appId,
          // groupChatId 非空为群聊会话（由“我的群聊”页负责，本页过滤）
          groupChatId: item.groupChatId || null,
          groupChatName: item.groupChatName || '',
        }));
        // 带 chatId 跳入（查看对话）时由 openReadonlyChat 接管选中，这里不再默认选第一条
        if (!route.query.chatId) {
          // 选第一条可见会话
          const firstVisible = visibleConversations.value[0];
          if (firstVisible) selectConversation(firstVisible);
        }
      } else {
        conversations.value = [];
      }
    } else {
      throw new Error(response?.msg || "获取对话列表失败");
    }
    loadingConversations.value = false;
  } catch (error) {
    console.error("加载对话列表失败:", error);
    message.error("加载对话列表失败: " + (error.message || error));
    loadingConversations.value = false;
  }
};

// 加载智能体列表
const loadAIApps = async () => {
  try {
    const response = await getMyAIAppsALLList();
    if (response && response.code === 200 && response.data) {
      // 格式化数据以适应Select组件
      aiApps.value = response.data.map((app) => ({
        label: app.name,
        value: app.id,
      }));
    }
  } catch (error) {
    console.error("加载智能体列表失败:", error);
    message.error("加载智能体列表失败");
  }
};

// 显示智能体选择模态框
const showAgentSelectionModal = (defaultAppId = null) => {
  // 设置默认选中的智能体：优先使用传入的appId，其次使用当前对话的appId，最后使用第一个智能体
  selectedAiApp.value = defaultAppId || activeConversation.value?.appId || (aiApps.value.length > 0 ? aiApps.value[0].value : null);

  // 创建模态框
  const modal = Modal.confirm({
    title: "新建对话",
    content: () =>
      h("div", { class: "agent-selection-modal" }, [
        h("div", { class: "modal-section-title" }, "选择智能体"),
        h(Select, {
          placeholder: "请选择智能体",
          options: aiApps.value,
          value: selectedAiApp.value,
          showSearch: true,
          optionFilterProp: "label",
          "onUpdate:value": (value) => {
            selectedAiApp.value = value;
          },
          style: { width: "100%" },
        }),
      ]),
    okText: "确认",
    cancelText: "取消",
    onOk: async () => {
      if (!selectedAiApp.value) {
        message.warning("请选择智能体");
        return Promise.reject();
      }

      // 创建新对话
      try {
        // 禁用取消按钮和确认按钮，防止重复点击
        modal.update({
          cancelButtonProps: { disabled: true },
          okButtonProps: { disabled: true }
        });

        // 显示加载提示
        const loadingMsg = message.loading('正在创建对话...', 0);

        // 执行创建对话操作
        await createNewConversation(selectedAiApp.value);

        // 关闭加载提示
        loadingMsg();

        // 成功后关闭模态框
        return Promise.resolve();
      } catch (error) {
        // 关闭加载提示
        message.destroy();

        // 重新启用按钮
        modal.update({
          cancelButtonProps: { disabled: false },
          okButtonProps: { disabled: false }
        });

        message.error("创建对话失败: " + (error.message || error));
        return Promise.reject();
      }
    },
  });
};

// 创建新对话
const createNewConversation = async (appId) => {
  try {
    const response = await addAIChats({
      appId: appId,
      name: "新对话",
      lastMessage: "",
    });

    if (response && response.code === 200 && response.data) {
      await loadConversations();
      // 新建后直接选中新会话：响应是欢迎语记录，aIChatsId 即新会话 Id（雪花Id按字符串比较）
      const conv = conversations.value.find((c) => c.id === response.data.aIChatsId);
      if (conv) await selectConversation(conv);
    } else {
      throw new Error(response?.msg || "创建对话失败");
    }
  } catch (error) {
    console.error("创建对话失败:", error);
    message.error("创建对话失败: " + (error.message || error));
  }
};

// 获取智能体名称
const getAiAppName = (appId) => {
  if (!appId) return "";
  const aiApp = aiApps.value.find((app) => app.value === appId);
  return aiApp ? aiApp.label : "";
};

// 选择对话
const selectConversation = async (conversation) => {
  // 流式回复直接落在当前消息列表上（本后端没有按会话独立的流），生成中切换会让回复串台
  if (isSending.value) {
    message.warning('回复生成中，请等待完成或先停止生成');
    return;
  }
  // 手动切换会话即退出只读展示模式
  isReadonly.value = false;
  activeConversationId.value = conversation.id;
  activeConversation.value = conversation;
  // 切换会话时先清掉上一个会话的用量，避免请求返回前显示成旧会话的数据
  contextUsage.value = null;

  // 重置分页参数
  currentPage.value = 1;
  hasMoreMessages.value = true;
  messages.value = [];

  // 加载聊天记录
  await loadChatHistory(conversation.id, 1);
  // 刷新上下文使用量（不阻塞滚动）
  loadContextUsage();
  await loadChatPlan(conversation.id);
  // 切会话后待办清单默认展开
  todosCollapsed.value = false;

  // 等待DOM更新后滚动到底部
  nextTick(() => {
    scrollToBottom();
  });
};

// 只读查看对话"返回"：来自"我的消息"时携带原页签、分页与消息ID返回并定位，否则回来源页
const goBackFromReadonly = () => {
  if (route.query.from === "message") {
    const query = {};
    ["tab", "page", "pageSize", "focusId"].forEach((key) => {
      if (route.query[key]) query[key] = String(route.query[key]);
    });
    router.push({ path: "/home/my/message", query });
    return;
  }
  if (window.history.state && window.history.state.back) {
    router.back();
  } else {
    router.push("/home/my/message");
  }
};

// 从 AI 任务执行记录"查看对话"跳入：按 ID 加载对话（含隐藏对话）并进入只读展示模式
const openReadonlyChat = async (chatId) => {
  try {
    const response = await getAIChatsDetail(chatId);
    if (response && response.code === 200 && response.data) {
      const conv = {
        id: response.data.id,
        title: response.data.name || "任务对话",
        lastMessage: response.data.lastMessage || "",
        appId: response.data.appId,
        groupChatId: response.data.groupChatId || null,
        groupChatName: response.data.groupChatName || '',
      };
      // 隐藏对话不在会话列表里，插入顶部以便左侧高亮显示
      if (!conversations.value.some((c) => c.id === conv.id)) {
        conversations.value.unshift(conv);
      }
      await selectConversation(conv);
      isReadonly.value = true;
    } else {
      message.error(response?.msg || "获取对话详情失败");
    }
  } catch (error) {
    console.error("获取对话详情失败:", error);
    message.error("获取对话详情失败");
  }
};

// 已停留在本页时，再点"查看对话"只会变更 query.chatId（组件不重挂载），由 watch 接管打开
// 雪花ID为19位，超出 JS Number 安全整数范围，必须全程按字符串传递，禁止 Number() 转换
watch(
  () => route.query.chatId,
  (val) => {
    const chatId = String(val || "");
    if (chatId && chatId !== "0") {
      openReadonlyChat(chatId);
    }
  }
);

// 切会话会作废仍在途的旧请求：避免旧响应把上一个会话的消息塞进当前会话
let chatHistoryRequestSeq = 0;

// 加载聊天记录
const loadChatHistory = async (chatId, page) => {
  // 翻页加载受 loading/hasMore 约束；切会话（page=1）必须无条件发起，不能被上一会话的在途请求挡住
  if (page !== 1 && (loadingMessages.value || !hasMoreMessages.value)) return;

  const reqSeq = ++chatHistoryRequestSeq;
  loadingMessages.value = true;
  try {
    const response = await getAIChatHistorysPageData({
      whereId: chatId,
      pageNum: page,
      pageSize: pageSize.value,
    });
    // 请求期间又切了会话：丢弃旧响应
    if (reqSeq !== chatHistoryRequestSeq) return;

    if (response && response.code === 200 && response.data) {
      const historyData = response.data.data || [];

      // 处理消息格式
      const historyMessages = historyData.map((item) => {
        const rec = extractRecommendLogs(item.aIChatHistorysBindLogs);
        return {
          id: item.id,
          conversationId: item.aIChatsId,
          isSend: item.isSend,
          content: item.content,
          aiReasoningContent: item.aiReasoningContent,
          aiToolsContent: item.aiToolsContent,
          fileNames: item.fileNames || '',
          contentFileUrls: item.contentFileUrls || '',
          aIChatHistorysBindLogs: rec.logs,
          // 刷新后从绑定日志里回显推荐问题
          recommendQuestions: rec.recommend,
          // dbId 是服务端那条提问的主键，重试时作为 retryOfId 回传（本地新发的消息用列表 key，两者分开）
          dbId: item.id,
          sendStatus: item.sendStatus ?? 0,
          failReason: item.failReason || '',
          retryCount: item.retryCount || 0,
          createdAt: item.createTime || new Date().toISOString(),
          durationSeconds: item.durationSeconds || 0,
          cachedInputTokenCount: item.cachedInputTokenCount || 0,
          inputTokenCount: item.inputTokenCount || 0,
          outputTokenCount: item.outputTokenCount || 0,
          totalTokenCount: item.totalTokenCount || 0,
          reasoningTokenCount: item.reasoningTokenCount || 0,
        };
      });

      // 如果是第一页，直接替换消息列表，否则添加到列表开头（历史消息在前）
      if (page === 1) {
        messages.value = historyMessages.reverse();
      } else {
        // 翻页插入历史消息：跳过 messages watch 的自动滚底，滚动位置在下面手动恢复
        skipNextAutoScroll = true;

        // 保存当前滚动位置
        const container = messagesContainer.value;
        const beforeScrollHeight = container.scrollHeight;
        const beforeScrollTop = container.scrollTop;

        // 将新消息添加到列表开头
        messages.value = [...historyMessages.reverse(), ...messages.value];

        // 保持滚动位置不变
        nextTick(() => {
          container.scrollTop =
            beforeScrollTop + (container.scrollHeight - beforeScrollHeight);
        });
      }

      // 判断是否还有更多数据
      if (historyData.length < pageSize.value) {
        hasMoreMessages.value = false;
      }

      // 更新当前页
      if (page === 1) {
        currentPage.value = 1;
      } else {
        currentPage.value = page;
      }
    } else {
      throw new Error(response?.msg || "获取聊天记录失败");
    }
  } catch (error) {
    if (reqSeq !== chatHistoryRequestSeq) return;
    console.error("加载聊天记录失败:", error);
    message.error("加载聊天记录失败: " + (error.message || error));
  } finally {
    if (reqSeq === chatHistoryRequestSeq) loadingMessages.value = false;
  }
};

// 加载会话官方规划/待办状态：最新计划消息上展示待办进度，切换会话/每轮回复完成后刷新
const loadChatPlan = async (chatId) => {
  try {
    const response = await getChatPlan(chatId);
    if (response && response.code === 200 && response.data) {
      chatPlan.value = {
        currentMode: response.data.currentMode || '',
        todos: response.data.todos || [],
      };
    } else {
      chatPlan.value = { currentMode: '', todos: [] };
    }
  } catch (error) {
    // 无规划状态或接口异常时静默降级：不打断消息流，仅不展示待办
    chatPlan.value = { currentMode: '', todos: [] };
  }
};

// 处理滚动事件，实现无限滚动加载
const handleScroll = () => {
  if (!messagesContainer.value || loadingMessages.value || !hasMoreMessages.value) return;

  const { scrollTop } = messagesContainer.value;
  // 当滚动到顶部附近时加载更多
  if (scrollTop < 50) {
    loadMoreMessages();
  }
};

// 加载更多消息
const loadMoreMessages = () => {
  if (hasMoreMessages.value && activeConversationId.value) {
    loadChatHistory(activeConversationId.value, currentPage.value + 1);
  }
};

// 处理回车键按下
const handlePressEnter = (e) => {
  // 如果按下了 Shift+Enter，则允许换行
  if (e.shiftKey) {
    return; // 继续执行默认的换行行为
  }

  // 阻止默认行为（换行）
  e.preventDefault();
  // 调用发送消息方法
  sendMessage();
};

// 发送消息
const sendMessage = async () => {
  if (!newMessage.value.trim()) return;
  const messageToSend = newMessage.value.trim();
  // 对齐 Octop：流式期间不锁输入，新消息先进等待队列，当前回复结束后再逐条发出
  if (isSending.value) {
    enqueueMessage(messageToSend);
    return;
  }
  const currentFileNames = [...pendingFileNames.value];
  const currentFileUrls = [...pendingFileUrls.value];
  clearUploadedFiles();

    // 使用nextTick确保DOM更新
  nextTick(() => {
     newMessage.value = "";
     // 滚动到底部以显示最新内容
        scrollToBottom();
  });

  // 添加用户消息到列表：发送失败时就地变成“可重试”，不再像以前那样只弹一条提示就什么都不剩
  const userMessage = {
    id: Date.now(),
    conversationId: activeConversationId.value,
    isSend: true,
    content: messageToSend,
    fileNames: currentFileNames.join(','),
    contentFileUrls: currentFileUrls.join(','),
    totalTokenCount: 0,
    createdAt: new Date().toISOString(),
    dbId: null,
    sendStatus: 0,
    failReason: '',
    retryCount: 0,
    agentMode: agentMode.value,
  };
  messages.value.push(userMessage);
  await postChatMessage(userMessage, {
    content: messageToSend,
    fileNames: currentFileNames,
    contentFileUrls: currentFileUrls,
    agentMode: agentMode.value,
  });
};

// 重试：仍走 Add 接口，靠 retryOfId 让服务端废弃上次失败的问答并累加重试次数，链路和首发完全一致
const retryMessage = async (failed) => {
  if (isSending.value || retryingMsgId.value) return;
  const target = messages.value.find((m) => m.id === failed.id);
  if (!target) return;
  // 先本地占位成“重试中”，挡住连点；最终状态以服务端返回为准
  target.sendStatus = 2;
  target.failReason = '';
  // 上次失败留下的回复全部摘掉，避免同一个问题下挂着旧回复
  const targetIdx = messages.value.findIndex((m) => m.id === failed.id);
  for (let i = messages.value.length - 1; i > targetIdx; i--) {
    if (messages.value[i].isSend === false) {
      messages.value.splice(i, 1);
    }
  }
  target.aiMsgId = null;
  retryingMsgId.value = target.id;
  try {
    await postChatMessage(target, {
      content: target.content,
      // 重试沿用展示层的解析结果，名字与链接一一对应，不再把逗号名切成两条附件
      fileNames: parseAttachmentList(target).map((f) => f.name).filter(Boolean),
      contentFileUrls: parseAttachmentList(target).map((f) => f.url).filter(Boolean),
      retryOfId: target.dbId || target.id,
      agentMode: target.agentMode || 0,
    });
  } finally {
    retryingMsgId.value = null;
  }
};

// 计划确认执行：以默认模式发送“开始执行计划”，计划全文已在模型历史中，服务端切回官方 execute 模式按待办推进
const confirmPlanExecute = async () => {
  if (isSending.value) return;
  // 进入执行阶段：界面模式同步切回默认执行，避免下一轮又按计划轮发出
  agentMode.value = 0;
  const content = '开始执行计划';
  const userMessage = {
    id: Date.now(),
    conversationId: activeConversationId.value,
    isSend: true,
    content,
    fileNames: '',
    contentFileUrls: '',
    totalTokenCount: 0,
    createdAt: new Date().toISOString(),
    dbId: null,
    sendStatus: 0,
    failReason: '',
    retryCount: 0,
    agentMode: 0,
  };
  messages.value.push(userMessage);
  await postChatMessage(userMessage, {
    content,
    fileNames: [],
    contentFileUrls: [],
    agentMode: 0,
  });
};

// 调整计划：保持计划模式，聚焦输入框让用户直接描述修改点，下一轮继续产出计划
const adjustPlan = () => {
  agentMode.value = 1;
  nextTick(() => {
    // a-textarea 渲染为 textarea.msg-input，直接按类名定位
    const textarea = document.querySelector('textarea.msg-input');
    if (textarea) textarea.focus();
  });
};

// Esc 关闭 / 选择面板后把光标还给消息输入框（面板打开时焦点在面板搜索框上，关闭后需主动归还）
const focusMsgInput = () => {
  nextTick(() => {
    const textarea = document.querySelector('textarea.msg-input');
    if (textarea) textarea.focus();
  });
};

// 只有提问气泡上给重试入口：sendStatus 1/2 来自库里，请求层就没通的由本地补上
const isMsgFailed = (msg) =>
  msg.isSend === true && (msg.sendStatus === 1 || msg.sendStatus === 2);

// 工具条上只塞得下一两句：默认截到 60 字，tooltip 里给得宽一点（传 140），全文靠弹窗
const failReasonBrief = (reason, max = 60) => {
  if (!reason) return '未获取到具体报错信息';
  return reason.length > max ? reason.substring(0, max) + '...' : reason;
};

const showFailDetail = (msg) => {
  showDetailModal('发送失败详情', msg.failReason || '未获取到具体报错信息');
};

// 重试按钮只剩图标，文案提示改由 tooltip 承载
const retryTitle = (msg) =>
  msg.retryCount > 0 ? `已重试 ${msg.retryCount} 次，点击再次重试` : '发送失败，点击重试';

// 发送耗时计时：发送即开始计时，流式占位区每秒跳动；回复返回后停表，气泡改显服务端耗时
let sendStartTime = 0;
let sendTimer = null;
const sendElapsedSeconds = ref(0);

const startSendTimer = () => {
  stopSendTimer();
  sendStartTime = Date.now();
  sendElapsedSeconds.value = 0;
  sendTimer = setInterval(() => {
    sendElapsedSeconds.value = Math.floor((Date.now() - sendStartTime) / 1000);
  }, 1000);
};

const stopSendTimer = () => {
  if (sendTimer) {
    clearInterval(sendTimer);
    sendTimer = null;
  }
  sendElapsedSeconds.value = 0;
  sendStartTime = 0;
};

/**
 * 新发送与重试共用的发送实现：userMessage 必须已在 messages 中，本函数只就地更新它的
 * sendStatus/failReason，保证任意一层出错都能在那条提问上留下一个可点的红色重试按钮。
 */
const postChatMessage = async (userMessage, par) => {
  // 本轮动态挂载参数：调用方（含重试链路）不显式传入时自动取当前内存态（跨消息保留），与后端 4 个不落库字段对齐
  const {
    content, fileNames = [], contentFileUrls = [], retryOfId = 0,
    agentMode: msgAgentMode = 0,
    selectedKmsIds: parKmsIds = selectedKmsIds.value,
    selectedSkillIds: parSkillIds = selectedSkillIds.value,
    selectedMcpIds: parMcpIds = selectedMcpIds.value,
    excludeDefaultKmss: parExcludeKmss = excludeDefaultKmss.value,
    excludeDefaultSkills: parExcludeSkills = excludeDefaultSkills.value,
  } = par;
  isSending.value = true;
  startSendTimer();
  userStoppedSending = false; // 重置停止标志，允许自动播放
  expandedReasoning.value = false;
  expandedTools.value = false;
  currentReceivingMsgId.value = null;
  aimessage.value='正在思考....'
  aimessage2.value='';
  aIToolsContentMsg.value='';
  aIReasoningContentMsg.value='';
  pendingRecommend.value = [];
  lastSentMessage.value = content;
  lastSentMessageId.value = userMessage.id;
  abortController = new AbortController();

  let snowflakeId = null;
  try {
    snowflakeId = (await GetSnowflakeId()).data;
    // Add 就把这个雪花Id当作提问记录的主键落库，下次重试时拿它当 retryOfId
    userMessage.dbId = snowflakeId;
     // 滚动到底部以显示最新内容
        scrollToBottom();
         //监听流式输出
    // 语音模式下：启动流式 TTS（边接收边播放）
    if (isVoiceMode.value) {
      startStreamingTTS();
    }
    // 按选择的流式方式下发：SSE 直连 AddSSE 读响应流；SignalR 先建连接再走 Add 接口
    if (streamMode.value === 'sse') {
      const data = await sendViaSSE(snowflakeId, {
        content,
        fileNames,
        contentFileUrls,
        retryOfId,
        agentMode: msgAgentMode,
        selectedKmsIds: parKmsIds,
        selectedSkillIds: parSkillIds,
        selectedMcpIds: parMcpIds,
        excludeDefaultKmss: parExcludeKmss,
        excludeDefaultSkills: parExcludeSkills,
      }, abortController.signal);
      finalizeAiReply(data, userMessage, content, snowflakeId);
    } else {
      // 必须 await：连接没建立就发提问，这一轮的流式输出会全部推空
      await getAiMySignalRHubMsg(snowflakeId);
      const reulst = await addAIChatHistorys({
        aIChatsId: activeConversationId.value,
        id: snowflakeId,
        content: content,
        isOnlineSearch: isOnlineSearch.value,
        isRecommendQuestion: isRecommendQuestion.value,
        fileNames: fileNames.join(','),
        contentFileUrls: contentFileUrls.join(','),
        retryOfId: retryOfId,
        agentMode: msgAgentMode,
        selectedKmsIds: parKmsIds,
        selectedSkillIds: parSkillIds,
        selectedMcpIds: parMcpIds,
        excludeDefaultKmss: parExcludeKmss,
        excludeDefaultSkills: parExcludeSkills,
      }, abortController.signal);
      if (reulst?.code !== 200 || !reulst?.data) {
        throw new Error(reulst?.errMsg || '发送失败');
      }
      finalizeAiReply(reulst.data, userMessage, content, snowflakeId);
    }
  } catch (error) {
    stopAiMySignalRHubMsg(snowflakeId);
    const aborted = error.name === 'AbortError' || error.name === 'CanceledError' || error.message?.includes('cancel');
    let errorMsg = '';
    if (aborted) {
      errorMsg = '发送已中止（客户端取消或请求超时）';
      message.info('已中止发送');
    } else {
      errorMsg = error.message || '';
      if (errorMsg.includes('聊天记录已达上限')) {
        Modal.confirm({
          title: '提示',
          content: '聊天记录已达上限，为了更好的体验，请新建对话？',
          okText: '新建对话',
          cancelText: '取消',
          onOk: () => {
            showAgentSelectionModal(activeConversation.value?.appId);
          }
        });
      } else {
        console.error("发送消息失败:", error);
        message.error(errorMsg || "发送失败");
      }
    }
    // 中止、断网、400、500 都当场把这条提问标成失败：不依赖服务端有没有已经落库，
    // 用户都能直接点红色按钮重试（服务端找不到 retryOfId 时会退回成一次普通发送）
    userMessage.sendStatus = 1;
    userMessage.failReason = errorMsg || '发送失败，请检查网络后重试';
    // 重试的附件已经挂在那条提问上，再回填上传区会重复
    if (!retryOfId) {
      restoreUploadedFiles();
    }
    stopSendTimer();
    isSending.value = false;
  }
};

// 滚动到底部（RAF 节流：每帧最多滚动一次，避免流式文本逐字触发大量重排）
let _scrollPending = false;
const scrollToBottom = () => {
  if (_scrollPending) return;
  _scrollPending = true;
  requestAnimationFrame(() => {
    _scrollPending = false;
    if (messagesContainer.value) {
      messagesContainer.value.scrollTop = messagesContainer.value.scrollHeight;
    }
  });
};

const showDetailModal = (title, content) => {
  detailModalTitle.value = title;
  detailModalContent.value = content;
  detailModalVisible.value = true;
};

// 工具返回详情独立弹窗：叠加在"工具调用详情"之上，避免复用主详情弹窗导致内容被替换
const showResultDetail = (content) => {
  resultDetailContent.value = content;
  resultDetailVisible.value = true;
};

// ==== 工具调用日志结构化：把 [工具调用]/[工具返回] 平铺文本按调用ID配对，前端一一对应展示 ====
// 段起点之外的杂项文本（如备用模型切换通知）原样保留为 text 条目
const parseToolLogs = (text) => {
  if (!text) return [];
  const marks = [];
  const markRe = /\[工具调用\]|\[工具返回\]/g;
  let m;
  while ((m = markRe.exec(text)) !== null) {
    marks.push({ tag: m[0], start: m.index });
  }
  const items = [];
  let cursor = 0;
  let callOrder = 0;
  for (let i = 0; i < marks.length; i++) {
    const end = i + 1 < marks.length ? marks[i + 1].start : text.length;
    if (marks[i].start > cursor) {
      const raw = text.slice(cursor, marks[i].start).trim();
      if (raw) items.push({ type: 'text', content: raw });
    }
    const seg = text.slice(marks[i].start, end).trim();
    if (marks[i].tag === '[工具调用]') {
      // 流式追加中参数可能还没写完：解析失败时整段按杂项文本展示，等下一片补全后重新解析
      const cm = seg.match(/^\[工具调用\]\s*名称：([^，,\n]+)[，,]\s*调用ID：([^，,\n]+)[，,]\s*参数：（([\s\S]*?)）\s*(?:异常信息：([\s\S]*))?$/);
      if (cm) {
        callOrder += 1;
        items.push({ type: 'call', order: callOrder, name: cm[1].trim(), callId: cm[2].trim(), args: (cm[3] || '').trim(), error: (cm[4] || '').trim(), result: null, resultError: '' });
      } else {
        items.push({ type: 'text', content: seg });
      }
    } else {
      const rm = seg.match(/^\[工具返回\]\s*调用ID：([^，,\n]+)[，,]\s*结果：([\s\S]*?)(?:\s*异常信息：([\s\S]*))?$/);
      const callId = rm ? rm[1].trim() : '';
      const result = rm ? (rm[2] || '').trim() : '';
      const err = rm ? (rm[3] || '').trim() : '';
      // 按调用ID回挂到最近的未配对调用；找不到（孤立结果/解析失败）时按杂项文本展示
      const callItem = [...items].reverse().find((it) => it.type === 'call' && it.result === null && it.callId === callId);
      if (callItem) {
        callItem.result = result;
        callItem.resultError = err;
      } else {
        items.push({ type: 'text', content: seg });
      }
    }
    cursor = end;
  }
  if (cursor < text.length) {
    const raw = text.slice(cursor).trim();
    if (raw) items.push({ type: 'text', content: raw });
  }
  return items;
};

// 解析结果按文本缓存：消息列表/流式渲染会反复取同一段日志，避免每条消息每帧重复解析
const toolLogCache = new Map();
const toolLogs = (text) => {
  if (!text) return [];
  let items = toolLogCache.get(text);
  if (items === undefined) {
    items = parseToolLogs(text);
    if (toolLogCache.size > 200) toolLogCache.clear();
    toolLogCache.set(text, items);
  }
  return items;
};

// 工具列表超过 10 个时收起：页面只展示前 10 个工具调用条目，其余通过"查看全部工具调用"弹窗查看
const MAX_VISIBLE_TOOL_CALLS = 10;
const visibleToolLogs = (text) => {
  const items = toolLogs(text);
  const callItems = items.filter((it) => it.type === 'call');
  if (callItems.length <= MAX_VISIBLE_TOOL_CALLS) return items;
  return items.filter((it) => it.type !== 'call' || callItems.indexOf(it) < MAX_VISIBLE_TOOL_CALLS);
};

// ==== 站内预览/公开文件：解析工具返回的固定 JSON，在消息体下方展示入口 ====
// file_preview: {type:"file_preview",fileId,fileName} → 站内预览；file_link: {type:"file_link",fileName,url} → 新标签打开
const parsePreviewResult = (result) => {
  if (!result || (result.indexOf('file_preview') === -1 && result.indexOf('file_link') === -1)) return null;
  try {
    const obj = JSON.parse(result);
    if (obj && obj.type === 'file_preview' && obj.fileId) {
      return { fileId: String(obj.fileId), fileName: obj.fileName || '文件' };
    }
    if (obj && obj.type === 'file_link' && obj.url) {
      return { url: String(obj.url), fileName: obj.fileName || '文件' };
    }
  } catch (e) {
    // 非完整 JSON（如被截断）不展示入口
  }
  return null;
};

// 与 toolLogs 同样按文本缓存，避免重复解析
const filePreviewCache = new Map();
const messageFilePreviews = (text) => {
  if (!text) return [];
  let list = filePreviewCache.get(text);
  if (list === undefined) {
    list = toolLogs(text)
      .filter((it) => it.type === 'call' && it.result !== null)
      .map((it) => parsePreviewResult(it.result))
      .filter(Boolean);
    if (filePreviewCache.size > 200) filePreviewCache.clear();
    filePreviewCache.set(text, list);
  }
  return list;
};

const truncateContent = (content, maxLength = 350) => {
  if (!content || content.length <= maxLength) return content;
  return content.substring(0, maxLength) + '...';
};

// 附件名串、链接串各拆一次：逗号拼接存储，名字或链接内部都可能带逗号
const splitAttachmentField = (raw) =>
  (raw || '').split(',').map((s) => s.trim()).filter(Boolean);

// 从链接末端取扩展名（.md / .pdf），用来判断名字在哪一段结束；取不到返回空串
const urlFileExtension = (url) => {
  if (!url) return '';
  const path = url.split(/[?#]/)[0];
  const segment = path.substring(path.lastIndexOf('/') + 1);
  const dot = segment.lastIndexOf('.');
  return dot > 0 ? segment.slice(dot).toLowerCase() : '';
};

/**
 * 名字段数多于链接数，说明有文件名内部带逗号被切开了：按链接数量把相邻段合回完整名字。
 * 合并在哪断：优先取“该段以对应链接的扩展名结尾”处，并给后面的链接留够至少一段；
 * 扩展名一个都对不上时本组只取一段，把多余段兜底并入最后一组。
 */
const rebuildAttachmentNames = (names, urls) => {
  if (!urls.length || names.length <= urls.length) return names;
  const groups = [];
  let start = 0;
  for (let i = 0; i < urls.length; i++) {
    const restGroups = urls.length - 1 - i; // 后面还要留的组数
    if (restGroups === 0) {
      groups.push(names.slice(start).join(','));
      break;
    }
    const maxLen = names.length - start - restGroups; // 本组最多能取几段
    const ext = urlFileExtension(urls[i]);
    let take = 0;
    for (let len = 1; ext && len <= maxLen; len++) {
      if (names[start + len - 1].toLowerCase().endsWith(ext)) {
        take = len;
        break;
      }
    }
    if (!take) take = 1;
    groups.push(names.slice(start, start + take).join(','));
    start += take;
  }
  return groups;
};

// 附件展示列表：名字与链接一一对应；没有对应链接的条目降级成纯文本
const parseAttachmentList = (message) => {
  const names = splitAttachmentField(message?.fileNames);
  const urls = splitAttachmentField(message?.contentFileUrls);
  const rebuilt = rebuildAttachmentNames(names, urls);
  const rows = [];
  const count = Math.max(rebuilt.length, urls.length);
  for (let i = 0; i < count; i++) {
    const url = urls[i] || '';
    const name = rebuilt[i] || url.split(/[?#]/)[0].split('/').pop() || '未命名文件';
    rows.push({ name, url });
  }
  return rows;
};

// 判断文件是否为音频类型
const isAudioFile = (fileName) => {
  if (!fileName) return false;
  const audioExtensions = ['.mp3', '.wav', '.m4a', '.ogg', '.flac', '.aac', '.opus', '.amr'];
  const lowerName = fileName.toLowerCase();
  return audioExtensions.some(ext => lowerName.endsWith(ext));
};

// 获取日志类型名称
const getLogTypeName = (logType) => {
  const types = {
    1: '知识库',
    2: '网络搜索',
    3: '系统提示词',
    4: '文件内容'
  };
  return types[logType] || '未知';
};

// ==== 流式分片 handler：SignalR 推送与 SSE 解析共用，保证两种模式的展示行为完全一致 ====
const handleAiChunk = (msg) => {
  // 使用nextTick确保DOM更新
  nextTick(() => {
    // 实现逐字显示效果
    aimessage2.value += msg;
    // 滚动到底部以显示最新内容
    scrollToBottom();
    // 流式播放语音：检测到完整句子就立即播放
    if (isVoiceMode.value && streamingTtsActive) {
      streamTTS(aimessage2.value);
    }
  });
};
const handleProcessMsg = (msg) => {
  aimessage.value = msg;
};
const handleToolsChunk = (msg) => {
  nextTick(() => {
    aIToolsContentMsg.value += msg;
    if (aIToolsContentMsg.value.length < 350) {
      scrollToBottom();
    }
  });
};
const handleReasoningChunk = (msg) => {
  nextTick(() => {
    aIReasoningContentMsg.value += msg;
    if (aIReasoningContentMsg.value.length < 350) {
      scrollToBottom();
    }
  });
};
// plantodosmsg：模型执行过程中每完成一个 todos_* 工具调用实时推送的最新待办清单（与 GetChatPlan 的 todos 同构），
// 直接替换会话待办状态，执行轮边做边更新进度；解析失败忽略，轮末 loadChatPlan 兜底
const handlePlanTodosMsg = (data) => {
  try {
    const todos = JSON.parse(data);
    if (Array.isArray(todos)) {
      chatPlan.value.todos = todos;
    }
  } catch (e) { /* 忽略无法解析的待办推送 */ }
};

// 解析单个 SSE 帧（以空行分隔）：返回 { event, data }，data 可能多行（后端把换行拆成多条 data:）
const parseSSEFrame = (frame) => {
  let event = 'message';
  const dataLines = [];
  for (let line of frame.split('\n')) {
    if (line.endsWith('\r')) line = line.slice(0, -1);
    if (line === '' || line.startsWith(':')) continue; // 空行/心跳注释
    if (line.startsWith('event:')) event = line.slice(6).trim();
    else if (line.startsWith('data:')) dataLines.push(line.slice(5).replace(/^ /, ''));
  }
  if (dataLines.length === 0) return null;
  return { event, data: dataLines.join('\n') };
};

// 把一个 SSE 事件按通道名分派到与 SignalR 相同的 handler
const dispatchSSEEvent = ({ event, data }) => {
  switch (event) {
    case 'aimsg': handleAiChunk(data); break;
    case 'processmsg': handleProcessMsg(data); break;
    case 'aIToolsContentMsg': handleToolsChunk(data); break;
    case 'aIReasoningContentMsg': handleReasoningChunk(data); break;
    case 'plantodosmsg': handlePlanTodosMsg(data); break;
    case 'recommendmsg': handleRecommendMsg(data); break;
  }
};

/**
 * SSE 发送实现：POST /api/AIChatHistorys/AddSSE，边读流边把分片喂给共用 handler，
 * 收到 done（携带与 Add 的 reulst.data 同构的最终记录）后返回它；error 事件则抛业务异常。
 */
const sendViaSSE = async (snowflakeId, par, signal) => {
  const {
    content, fileNames = [], contentFileUrls = [], retryOfId = 0, agentMode = 0,
    selectedKmsIds = [], selectedSkillIds = [], selectedMcpIds = [],
    excludeDefaultKmss = false, excludeDefaultSkills = false,
  } = par;
  const resp = await fetch(`${process.env.VUE_APP_API_BASE_URL}/api/AIChatHistorys/AddSSE`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      'Authorization': `Bearer ${localStorage.getItem('token')}`,
    },
    credentials: 'include',
    signal,
    body: JSON.stringify({
      aIChatsId: activeConversationId.value,
      id: snowflakeId,
      content,
      isOnlineSearch: isOnlineSearch.value,
      isRecommendQuestion: isRecommendQuestion.value,
      fileNames: fileNames.join(','),
      contentFileUrls: contentFileUrls.join(','),
      retryOfId,
      agentMode,
      selectedKmsIds,
      selectedSkillIds,
      selectedMcpIds,
      excludeDefaultKmss,
      excludeDefaultSkills,
    }),
  });
  if (!resp.ok || !resp.body) {
    // 响应头尚未下发时的整体错误（如 401/403/500），尽量取后端提示
    let errMsg = `发送失败（HTTP ${resp.status}）`;
    try {
      const j = await resp.json();
      errMsg = j.errMsg || j.err_msg || errMsg;
    } catch (e) { /* 非 JSON 错误体，沿用状态码提示 */ }
    throw new Error(errMsg);
  }
  const reader = resp.body.getReader();
  const decoder = new TextDecoder('utf-8');
  let buffer = '';
  let doneRecord = null;
  let errMsg = '';
  const drain = () => {
    let idx;
    while ((idx = buffer.indexOf('\n\n')) !== -1) {
      const rawFrame = buffer.slice(0, idx);
      buffer = buffer.slice(idx + 2);
      const evt = parseSSEFrame(rawFrame);
      if (!evt) continue;
      if (evt.event === 'done') {
        try { doneRecord = JSON.parse(evt.data); } catch (e) { /* 忽略无法解析的 done */ }
      } else if (evt.event === 'error') {
        errMsg = evt.data;
      } else {
        dispatchSSEEvent(evt);
      }
    }
  };
  // done / error 是本轮的终止事件：收到即收尾。服务端写完最后一个事件后会直接关闭连接
  // （不带 chunked 终止块），Chrome 会把随后那次 reader.read() 判成
  // ERR_INCOMPLETE_CHUNKED_ENCODING 并抛 network error——此时数据其实已收全，
  // 不能再把这条“关流”错误冒泡成发送失败。
  try {
    while (!doneRecord && !errMsg) {
      const { value, done } = await reader.read();
      if (done) {
        buffer += decoder.decode(); // 正常关流：冲掉解码器残留并解析最后一帧
        drain();
        break;
      }
      buffer += decoder.decode(value, { stream: true });
      drain();
    }
  } catch (readErr) {
    // 只有还没拿到任何终止事件时，读取异常才是真正的失败（含用户主动 abort）
    if (!doneRecord && !errMsg) throw readErr;
  }
  if (errMsg) throw new Error(errMsg);
  if (!doneRecord) throw new Error('SSE 未返回最终结果');
  return doneRecord;
};

/**
 * 拿到最终记录后统一收尾：更新对话预览、把回复入列、用已流式接收的文本覆盖展示、停掉旁路推送。
 * SignalR 与 SSE 共用，data 需与 Add 接口的 reulst.data 同构（camelCase + 雪花Id为字符串）。
 */
const finalizeAiReply = (data, userMessage, content, snowflakeId) => {
  scrollToBottom();
  lastSentMessage.value = '';
  lastSentMessageId.value = null;
  // 更新对话列表中的预览
  const conversation = conversations.value.find((c) => c.id === activeConversationId.value);
  if (conversation) {
    conversation.lastMessage = content;
    conversation.updatedAt = new Date().toISOString();
    if (!conversation.title) {
      conversation.title = content.substring(0, 20) + (content.length > 20 ? '...' : '');
    }
  }
  // 模型层的异常被转成“❌ …”正文后仍是 HTTP 200，只能靠 sendStatus 区分“真回复”和“报错”
  const sendFail = data.sendStatus === 1 || data.sendStatus === 2;
  userMessage.sendStatus = sendFail ? 1 : 0;
  userMessage.failReason = data.failReason || '';
  userMessage.retryCount = data.retryCount || 0;

  const recFromLogs = extractRecommendLogs(data.aIChatHistorysBindLogs);
  const aiMessage = {
    id: data.id,
    conversationId: activeConversationId.value,
    isSend: data.isSend,
    content: data.content,
    aiToolsContent: data.aiToolsContent,
    aiReasoningContent: data.aiReasoningContent,
    createdAt: data.createTime,
    durationSeconds: data.durationSeconds || 0,
    aIChatHistorysBindLogs: recFromLogs.logs,
    cachedInputTokenCount: data.cachedInputTokenCount || 0,
    inputTokenCount: data.inputTokenCount || 0,
    outputTokenCount: data.outputTokenCount || 0,
    totalTokenCount: data.totalTokenCount || 0,
    reasoningTokenCount: data.reasoningTokenCount || 0,
    dbId: data.id,
    sendStatus: sendFail ? 1 : 0,
    failReason: data.failReason || '',
    retryCount: data.retryCount || 0,
    recommendQuestions: recFromLogs.recommend,
    // 计划模式轮出的回复：标记后由 latestPlanId 定位到最新一条挂“开始执行/调整计划”操作条
    isPlan: userMessage.agentMode === 1,
  };
  if (aiMessage.aiReasoningContent) {
    expandedReasoning.value = true;
  }
  if (aiMessage.aiToolsContent) {
    expandedTools.value = true;
  }
  messages.value.push(aiMessage);
  // 推荐问题先于 done 到达时挂在流式占位上，这里入列后补挂一次
  if (pendingRecommend.value.length) {
    aiMessage.recommendQuestions = pendingRecommend.value;
  }
  // 记下配对关系，重试时能精确把这次失败的回复换掉
  userMessage.aiMsgId = aiMessage.id;
  currentReceivingMsgId.value = aiMessage.id;
  stopSendTimer();
  isSending.value = false;

  // 先保存流式文本（stopAiMySignalRHubMsg 会清空 aimessage2）
  const streamedText = aimessage2.value;
  stopAiMySignalRHubMsg(snowflakeId);
  // 将流式接收的内容保存到AI消息对象中
  const lastAiMsg = messages.value[messages.value.length - 1];
  if (lastAiMsg && streamedText) {
    lastAiMsg.content = streamedText;
  }
  scrollToBottom();
  // 语音模式下：完成流式播放剩余内容，或常规播放（报错文案不播报）
  if (isVoiceMode.value && !sendFail) {
    finishStreamingTTS(streamedText, lastAiMsg?.id);
  }
  // 本轮问答已落库，刷新上下文使用量圆环
  loadContextUsage();
  // 本轮落库的官方待办同步到最新计划消息上的进度展示
  loadChatPlan(activeConversationId.value);
};

var connectionServer=null;
let connectionTimeout = null;

const getAiMySignalRHubMsg=async (id)=>{
  // 每次发送都会新建一条 HubConnection，先把上一条停掉释放，否则重试几次就攒出一堆泄漏的连接
  if (connectionServer) {
    connectionServer.stop();
    connectionServer = null;
  }
   connectionServer=new signalR.HubConnectionBuilder().withUrl(`${process.env.VUE_APP_API_BASE_URL}/api/MySignalRHub?IdentityId=${id}&Authorization=${localStorage.getItem('token')}`,{

    headers: {
      "Authorization": `Bearer ${localStorage.getItem('token')}`
    }
  })
  .withAutomaticReconnect()
  .build()
connectionServer.onreconnecting(() => {})
connectionServer.onreconnected(() => { })
connectionServer.onclose(() => {})
// 客户端保持连接请求到服务端时间间隔
connectionServer.keepAliveIntervalInMilliseconds = 12e4
// 服务端保持连接请求到客户端时间间隔
connectionServer.serverTimeoutInMilliseconds = 24e4
// 流式分片处理与 SSE 共用同一组 handler（见 handleAiChunk 等），SignalR 只是把 method 名当分发键
connectionServer.on('aimsg', handleAiChunk)
connectionServer.on('processmsg', handleProcessMsg)
connectionServer.on('aIToolsContentMsg', handleToolsChunk)
connectionServer.on('aIReasoningContentMsg', handleReasoningChunk)
connectionServer.on('plantodosmsg', handlePlanTodosMsg)
connectionServer.on('recommendmsg', handleRecommendMsg)
// 上面这些 on(...) 全部注册完才启动连接，否则抢在注册前到的分片会因为还没有监听者被直接丢掉
// start 必须 await 到真正连上再返回：服务端推送目标是 SignalR 分组（组名=本次回答的雪花Id），
// 没连上就发提问请求，本轮所有流式分片都推给一个还不存在的组员，前端只能等 HTTP 返回的整段回复。
// 连不上不把异常抛给调用方：推送只是旁路，最多这一次不流式，不该把用户正常的提问判成发送失败。
try {
  await connectionServer.start();
} catch (err) {
  console.warn('SignalR 连接失败，本次回答不做流式展示', err);
}
}

const stopAiMySignalRHubMsg=(id)=>{
  aimessage.value='';
  aimessage2.value='';
  pendingRecommend.value = [];
  // 不重置 streamingTtsActive，由 finishStreamingTTS 控制
  expandedReasoning.value = false;
  expandedTools.value = false;
  currentReceivingMsgId.value = null;
  if (connectionTimeout) {
    clearTimeout(connectionTimeout);
    connectionTimeout = null;
  }
  connectionServer?.stop();
  // 置空引用：stop() 之后旧连接不应该再被任何地方拿到
  connectionServer = null;
}

const stopMessage = () => {
  if (!isSending.value) return;
  if (abortController) {
    abortController.abort();
    abortController = null;
  }
  // 标记用户主动停止，阻止 SignalR 延迟完成事件触发自动播放
  userStoppedSending = true;
  // 停止流式 TTS
  streamingTtsActive = false;
  streamingTtsPlayedLength = 0;
  staticPlaybackGen++; // 使旧回调失效
  staticPlaybackMsgId = null;
  staticSentenceList = [];
  staticSentenceIndex = 0;
  window.speechSynthesis.cancel();
  resetSpeakingState();
  // 保存已接收的流式AI回复内容到消息列表（中断撤回时也需要展示）
  // 必须先取内容再停连接：stopAiMySignalRHubMsg 会把 aimessage2 清空，放在它后面等于永远存不下半截回复
  const streamedText = aimessage2.value;
  const streamedReasoning = aIReasoningContentMsg.value;
  const streamedTools = aIToolsContentMsg.value;
  const pendingAsk = lastSentMessageId.value !== null
    ? messages.value.find((m) => m.id === lastSentMessageId.value)
    : null;
  stopAiMySignalRHubMsg();
  if (streamedText || streamedReasoning || streamedTools) {
    const aiMessage = {
      id: Date.now(),
      conversationId: activeConversationId.value,
      isSend: false,
      content: streamedText || '',
      aiReasoningContent: streamedReasoning || '',
      aiToolsContent: streamedTools || '',
      createdAt: new Date().toISOString(),
      totalTokenCount: 0,
      dbId: null,
      sendStatus: 1,
      failReason: '',
      retryCount: 0,
    };
    if (currentReceivingMsgId.value) {
      aiMessage.id = currentReceivingMsgId.value;
    }
    messages.value.push(aiMessage);
    if (pendingAsk) {
      pendingAsk.aiMsgId = aiMessage.id;
    }
  }
  // 中止的提问不再从列表里抹掉、也不退回输入框：postChatMessage 的 catch 会把它标成失败态，
  // 直接点那条上的红色按钮原地重试，和刷新后从库里读到的状态保持一致
  lastSentMessageId.value = null;
  lastSentMessage.value = "";
  stopSendTimer();
  isSending.value = false;
  aimessage.value='';
  aimessage2.value='';
  aIToolsContentMsg.value='';
  aIReasoningContentMsg.value='';
}


const formatTime = (dateString) => {
  if (!dateString) return "";
  const date = new Date(dateString);
  return date.toLocaleTimeString("zh-CN", { hour: "2-digit", minute: "2-digit" });
};

const formatTokenCount = (count) => {
  if (!count || count === 0) return "";
  if (count >= 10000) {
    return (count / 10000).toFixed(2) + "万";
  }
  return count.toString();
};

// token 明细：推理、缓存命中按官方定义分别已计入输出、输入里，所以只在有值时作为“含…”补充，避免整行挂满 0
const tokenDetail = (msg) => {
  const parts = [];
  if (msg.inputTokenCount) parts.push(`输入 ${formatTokenCount(msg.inputTokenCount)}`);
  if (msg.outputTokenCount) parts.push(`输出 ${formatTokenCount(msg.outputTokenCount)}`);
  if (msg.reasoningTokenCount) parts.push(`含推理 ${formatTokenCount(msg.reasoningTokenCount)}`);
  if (msg.cachedInputTokenCount) parts.push(`含缓存命中 ${formatTokenCount(msg.cachedInputTokenCount)}`);
  return parts.length ? `（${parts.join(" / ")}）` : "";
};

// 耗时展示：后端单位是秒（含小数），保留 1 位小数
const formatDuration = (sec) => {
  const n = Number(sec);
  if (!Number.isFinite(n) || n <= 0) return "";
  return `${n.toFixed(1)} 秒`;
};

// 翻页加载历史消息时跳过自动滚底（滚动位置由 loadChatHistory 手动恢复）
let skipNextAutoScroll = false;

// 监听消息变化，自动滚动到底部
watch(messages, () => {
  if (skipNextAutoScroll) {
    skipNextAutoScroll = false;
    return;
  }
  scrollToBottom();
});

// 组件挂载时加载对话列表
onMounted(async () => {
  await loadConversations();
  await loadAIApps(); // 加载智能体列表

  // 从 AI 任务执行记录"查看对话"跳入：query.chatId 指定会话（含隐藏对话），readonly=1 时只读展示
  // 雪花ID为19位，超出 JS Number 安全整数范围，必须按字符串传递，禁止 Number() 转换
  const queryChatId = String(route.query.chatId || "");
  if (queryChatId && queryChatId !== "0") {
    await openReadonlyChat(queryChatId);
  }

  // 添加滚动事件监听器
  if (messagesContainer.value) {
    messagesContainer.value.addEventListener("scroll", handleScroll);
  }
});

// 组件卸载时移除事件监听器
onUnmounted(() => {
  if (messagesContainer.value) {
    messagesContainer.value.removeEventListener("scroll", handleScroll);
  }
  stopSendTimer(); // 清理发送耗时计时器
  if (pendingStopTimer) {
    clearTimeout(pendingStopTimer);
    pendingStopTimer = null;
  }
  if (phoneSubtitleScrollRaf) {
    cancelAnimationFrame(phoneSubtitleScrollRaf);
    phoneSubtitleScrollRaf = null;
  }
  stopPhoneCallTimer(); // 清理通话计时器
  stopPhoneSilenceTimer(); // 清理静默检测定时器
  stopSpeakingCheck(); // 清理轮询定时器
  staticPlaybackGen++; // 使旧回调失效
  staticPlaybackMsgId = null;
  window.speechSynthesis?.cancel();
  if (recognition.value) {
    const rec = recognition.value;
    try { rec.onend = null; rec.onerror = null; rec.onresult = null; rec.abort(); } catch (e) { /* ignore */ }
  }
  // 停止 SignalR 连接
  if (connectionTimeout) {
    clearTimeout(connectionTimeout);
    connectionTimeout = null;
  }
  connectionServer?.stop();
});

// ===== Octop 式交互扩展：等待队列 / 本地置顶重命名 / 重新生成 / 引用重发 =====

// 流式期间的等待队列（与 Octop CHAT_QUEUE_MAX_ITEMS 对齐，上限 10 条）
const QUEUE_MAX_ITEMS = 10;
const queuedMessages = ref([]);

const enqueueMessage = (text) => {
  if (queuedMessages.value.length >= QUEUE_MAX_ITEMS) {
    message.warning(`等待队列最多 ${QUEUE_MAX_ITEMS} 条，请等当前回复完成后再发`);
    return;
  }
  queuedMessages.value.push({
    id: Date.now(),
    content: text,
    files: [...uploadedFileList.value],
    fileNames: [...pendingFileNames.value],
    fileUrls: [...pendingFileUrls.value],
  });
  newMessage.value = "";
  clearUploadedFiles();
};

const removeQueued = (index) => {
  queuedMessages.value.splice(index, 1);
};

// 取回：队首项回到输入框与附件区，继续编辑
const reclaimQueued = (index) => {
  const [q] = queuedMessages.value.splice(index, 1);
  if (!q) return;
  newMessage.value = q.content;
  uploadedFileList.value = [...q.files];
  pendingFileNames.value = [...q.fileNames];
  pendingFileUrls.value = [...q.fileUrls];
};

// 当前回复结束（成功/失败/停止）后自动放行队首；用户正在编辑草稿时让位，等下一次空闲
watch(isSending, (sending) => {
  if (sending || !queuedMessages.value.length) return;
  if (newMessage.value.trim()) return;
  const [q] = queuedMessages.value.splice(0, 1);
  newMessage.value = q.content;
  uploadedFileList.value = [...q.files];
  pendingFileNames.value = [...q.fileNames];
  pendingFileUrls.value = [...q.fileUrls];
  sendMessage();
});

// 本地置顶（后端无 pin 接口，仅影响当前会话内的列表顺序，刷新后恢复）
const pinnedIds = ref([]);
const sortedConversations = computed(() =>
  [...conversations.value].sort((a, b) => {
    const pa = pinnedIds.value.includes(a.id) ? 1 : 0;
    const pb = pinnedIds.value.includes(b.id) ? 1 : 0;
    if (pa !== pb) return pb - pa;
    return new Date(b.updatedAt || 0).getTime() - new Date(a.updatedAt || 0).getTime();
  })
);
// 只显示普通对话会话（群聊会话由“我的群聊”页负责）
const visibleConversations = computed(() =>
  sortedConversations.value.filter((it) => !it.groupChatId)
);

// 按时间分组：置顶单独一组排最上，其余按 updatedAt 落在滚动窗口桶里
// 今天 / 昨天 / 过去 7 天 / 过去 30 天 / 更早
const DAY_MS = 24 * 60 * 60 * 1000;
const calendarDaysAgo = (iso) => {
  const d = new Date(iso || 0);
  if (Number.isNaN(d.getTime())) return Infinity; // 无效时间归入"更早"
  const now = new Date();
  const startToday = new Date(now.getFullYear(), now.getMonth(), now.getDate());
  const startThat = new Date(d.getFullYear(), d.getMonth(), d.getDate());
  return Math.round((startToday - startThat) / DAY_MS);
};
const bucketOf = (iso) => {
  const diff = calendarDaysAgo(iso);
  if (diff <= 0) return "今天";
  if (diff === 1) return "昨天";
  if (diff < 7) return "过去 7 天";
  if (diff < 30) return "过去 30 天";
  return "更早";
};
const GROUP_ORDER = ["置顶", "今天", "昨天", "过去 7 天", "过去 30 天", "更早"];
const groupedConversations = computed(() => {
  const buckets = {};
  for (const it of visibleConversations.value) {
    const key = pinnedIds.value.includes(it.id) ? "置顶" : bucketOf(it.updatedAt);
    (buckets[key] ||= []).push(it);
  }
  return GROUP_ORDER.filter((label) => buckets[label]?.length).map((label) => ({
    label,
    items: buckets[label],
  }));
});

const togglePin = (id) => {
  const i = pinnedIds.value.indexOf(id);
  if (i === -1) pinnedIds.value.push(id);
  else pinnedIds.value.splice(i, 1);
};

// 会话行内重命名（后端无 Update/rename 接口，仅本地生效，刷新后恢复服务端标题）
const renamingId = ref(null);
const renameDraft = ref("");

const commitSessionRename = () => {
  const target = conversations.value.find((c) => c.id === renamingId.value);
  const text = renameDraft.value.trim();
  if (target && text) target.title = text;
  renamingId.value = null;
};

const onSessionMenu = (key, item) => {
  if (key === "pin") togglePin(item.id);
  else if (key === "rename") {
    renamingId.value = item.id;
    renameDraft.value = item.title || "";
  } else if (key === "delete") deleteConversation(item.id);
};

// 标题栏重命名：与行内重命名同一套本地降级语义
const titleEditing = ref(false);
const titleDraft = ref("");
const titleInputRef = ref(null);

const startTitleEdit = () => {
  if (!activeConversation.value) return;
  titleDraft.value = activeConversation.value.title || "";
  titleEditing.value = true;
  nextTick(() => titleInputRef.value?.focus());
};

const cancelTitleRename = () => {
  titleEditing.value = false;
};

const commitTitleRename = () => {
  if (!titleEditing.value) return;
  const text = titleDraft.value.trim();
  if (text && activeConversation.value) {
    activeConversation.value.title = text;
    const c = conversations.value.find((x) => x.id === activeConversationId.value);
    if (c) c.title = text;
  }
  titleEditing.value = false;
};

// 重新生成：把最后一条提问之后的所有 AI 回复摘掉，再重试配对的那条提问
const regenerateLast = () => {
  if (isSending.value || retryingMsgId.value) return;
  // 从最后一条开始向前摘 AI 回复，直到遇到提问行为止
  let userIdx = -1;
  for (let i = messages.value.length - 1; i >= 0; i--) {
    if (messages.value[i].isSend === true) {
      userIdx = i;
      break;
    }
    messages.value.splice(i, 1);
  }
  if (userIdx === -1) return;
  const userMsg = messages.value[userIdx];
  retryMessage(userMsg);
};

// 引用重发：把用户提问回填输入框，作为新一轮发送（后端无编辑/fork 能力，不改历史）
const quoteMessage = (msg) => {
  if (msg.isSend !== true) return;
  newMessage.value = msg.content;
};

// 删除对话
const deleteConversation = async (conversationId, event) => {
  event?.stopPropagation?.(); // 阻止事件冒泡，避免触发选择对话（菜单入口无事件对象）

  try {
    await Modal.confirm({
      title: "确认删除",
      content: "确定要删除这个对话吗？此操作不可恢复。",
      okText: "确认",
      cancelText: "取消",
      onOk: async function () {
        const response = await deleteAIChats(conversationId);
        if (response.code === 200) {
          loadConversations(); // 重新加载对话列表
          message.success("删除成功");
        }
      },
    });
  } catch (error) {
    if (error?.message !== "取消") {
      console.error("删除对话失败:", error);
      message.error("删除对话失败: " + (error.message || error));
    }
  }
};
</script>

<style scoped src="../../css/MyAIChat.css"></style>

<!-- 本轮知识库/技能选择（chips 与触发按钮）：样式内联在本组件，避免改动白名单外的 MyAIChat.css -->
<style scoped>
/* 内联命令面板锚定：/ 面板绝对定位在输入框上方（组件内部 bottom:100%） */
.input-wrapper {
  position: relative;
}
.kms-skill-chips-bar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
  padding-bottom: 6px;
}
.kms-skill-chip {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 2px 8px;
  border-radius: 10px;
  font-size: 12px;
  line-height: 18px;
  border: 1px solid rgba(0, 0, 0, 0.08);
  background: rgba(0, 0, 0, 0.03);
}
.kms-skill-chip.kms-chip {
  color: #1677ff;
  border-color: rgba(22, 119, 255, 0.25);
  background: rgba(22, 119, 255, 0.06);
}
.kms-skill-chip.skill-chip {
  color: #722ed1;
  border-color: rgba(114, 46, 209, 0.25);
  background: rgba(114, 46, 209, 0.06);
}
.kms-skill-chip.mcp-chip {
  color: #13c2c2;
  border-color: rgba(19, 194, 194, 0.25);
  background: rgba(19, 194, 194, 0.06);
}
.kms-skill-chip.exclude-chip {
  color: #fa8c16;
  border-color: rgba(250, 140, 22, 0.25);
  background: rgba(250, 140, 22, 0.06);
}
.chip-remove {
  cursor: pointer;
  font-size: 10px;
  opacity: 0.6;
}
.chip-remove:hover {
  opacity: 1;
}
.chips-clear-all {
  font-size: 12px;
  color: #999;
}
.chips-clear-all:hover {
  color: #1677ff;
}
.kms-skill-trigger-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 32px;
  height: 32px;
  border: 1px solid rgba(0, 0, 0, 0.08);
  border-radius: 6px;
  background: transparent;
  cursor: pointer;
  font-size: 16px;
  color: inherit;
}
.kms-skill-trigger-btn:hover,
.kms-skill-trigger-btn.active {
  color: #1677ff;
  border-color: rgba(22, 119, 255, 0.4);
}

.modal-section-title {
  margin: 2px 0 6px;
  font-size: 12px;
  color: #999;
}
.modal-section-title:not(:first-child) {
  margin-top: 14px;
}

/* 站内预览/公开文件入口：消息体下方的文件条 */
.msg-file-previews {
  display: flex;
  flex-direction: column;
  gap: 6px;
  margin-top: 6px;
  max-width: min(85%, 720px);
}
.msg-file-preview-item {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  border: 1px solid rgba(15, 23, 42, 0.08);
  border-radius: 10px;
  background: rgba(15, 23, 42, 0.025);
  font-size: 13px;
}
.msg-file-preview-icon {
  flex: none;
  color: var(--chat-brand);
  font-size: 16px;
}
.msg-file-preview-name {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: rgba(0, 0, 0, 0.88);
}
.msg-file-preview-btn {
  flex: none;
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 2px 10px;
  border-radius: 12px;
  border: 1px solid rgba(0, 0, 0, 0.1);
  background: #fff;
  color: var(--chat-brand);
  font-size: 12px;
  line-height: 20px;
  cursor: pointer;
  text-decoration: none;
}
.msg-file-preview-btn:hover {
  border-color: var(--chat-brand);
  background: rgba(0, 0, 0, 0.02);
}
</style>