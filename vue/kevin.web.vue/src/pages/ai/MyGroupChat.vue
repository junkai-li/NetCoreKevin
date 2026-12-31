<template>
  <div class="ai-chat-container">
    <div class="chat-page">
      <!-- 左侧对话列表（Octop 侧栏式：紧凑行 + hover ⋮ 菜单） -->
      <div class="chat-sidebar">
        <div class="session-header">
          <h3 class="session-title">我的群聊</h3>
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
                  <TeamOutlined v-if="item.groupChatId" class="session-row-group" title="群聊会话" />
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
            <template v-if="!titleEditing">
              <h1 class="chat-title-text">{{ activeConversation.title || "新对话" }}</h1>
              <button v-if="!isReadonly" class="chat-title-edit-btn" title="重命名（仅本地生效，刷新后恢复服务端标题）" @click="startTitleEdit">
                <EditOutlined />
              </button>
              <span v-if="activeConversation.groupChatId" class="chat-title-agent group-chat-agent"><TeamOutlined /> {{ activeConversation.groupChatName || '智能体群聊' }}</span>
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
                新建群聊对话
              </a-button>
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
                :class="[message.isSend === true ? 'row-user' : 'row-ai', message.gateNotice ? 'row-gate-notice' : '']"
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
                  <!-- 群聊发言人标签：非空时说明这条 AI 回复由某位成员智能体发出 -->
                  <div v-if="!message.isSend && message.authorName" class="msg-author">
                    <TeamOutlined class="msg-author-icon" />
                    <span class="msg-author-name">{{ message.authorName }}</span>
                    <span v-if="message.isGroupFinal" class="msg-author-tag">总结</span>
                    <span v-else-if="message.groupRound" class="msg-author-tag">第 {{ message.groupRound }} 轮</span>
                  </div>
                  <div class="msg-bubble" :class="message.isSend === true ? 'bubble-user' : 'bubble-ai'">
                    <!-- AI 消息 content 是原始 markdown（含 ![generated](url) 文生图链接），走 renderMarkdown 转 HTML 后 v-html 渲染；用户消息保持原样 -->
                    <div class="msg-text" v-if="message.isSend === false" v-html="renderMarkdown(message.content)"></div>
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
                  <!-- 成员待办面板：该智能体发言产生的官方待办（plantodosmsg 实时推送 + 轮末落库，刷新后按发言人回显） -->
                  <div v-if="message.isSend === false && message.planTodos && message.planTodos.length" class="plan-todos">
                    <div class="plan-todos-title" :title="message.todosCollapsed ? '展开待办清单' : '收起待办清单'" @click="message.todosCollapsed = !message.todosCollapsed">
                      <DownOutlined :class="['plan-todos-arrow', { collapsed: message.todosCollapsed }]" />
                      执行计划（{{ message.planTodos.filter(t => t.isComplete).length }}/{{ message.planTodos.length }}）
                    </div>
                    <div v-show="!message.todosCollapsed" class="plan-todos-body">
                      <div v-for="todo in message.planTodos" :key="todo.todoId" :class="['plan-todo-item', { done: todo.isComplete }]">
                        <span class="plan-todo-check">{{ todo.isComplete ? '✓' : '○' }}</span>
                        <span class="plan-todo-text">{{ todo.title }}</span>
                      </div>
                    </div>
                  </div>
                  <!-- 思考过程/工具调用面板：与单聊同构，展示每位群聊成员发言背后的推理与工具轨迹 -->
                  <a-collapse v-if="message.aiReasoningContent" class="message-collapse" ghost>
                    <a-collapse-panel key="reasoning" header="思考过程">
                      <div class="collapse-content">
                        <div v-if="message.aiReasoningContent.length > 350">{{ truncateContent(message.aiReasoningContent) }}<a @click="showDetailModal('思考过程详情', message.aiReasoningContent)">点击查看详情</a></div>
                        <div v-else>{{ message.aiReasoningContent }}</div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <a-collapse v-if="message.aiToolsContent" class="message-collapse" ghost>
                    <a-collapse-panel key="tools" header="工具调用">
                      <div class="collapse-content">
                        <template v-if="toolLogs(message.aiToolsContent).length">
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
                        <div v-for="(log, index) in message.aIChatHistorysBindLogs.filter(l => l.logType !== 6 && l.logType !== 7)" :key="index" class="log-item">
                          <span class="log-type-tag">{{ getLogTypeName(log.logType) }}</span>
                          <template v-if="log.logContent && log.logContent.length > 200">
                            {{ truncateContent(log.logContent) }}<a @click="showDetailModal('AI相关日志详情', log.logContent)">点击查看详情</a>
                          </template>
                          <template v-else>{{ log.logContent }}</template>
                        </div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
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
                  <!-- 群聊当前发言人标签：显示正在发言的成员名，多智能体协作过程实时可见 -->
                  <div v-if="groupCurrentSpeaker" class="msg-author stream-author">
                    <TeamOutlined class="msg-author-icon" />
                    <span class="msg-author-name">{{ groupCurrentSpeaker.authorName }}</span>
                    <span class="msg-author-tag speaking">正在发言</span>
                  </div>
                  <div class="thinking-dots">
                    <span></span><span></span><span></span>
                  </div>
                  <!-- 流式期间也走 renderMarkdown，让文生图 markdown 链接一到达就能实时渲染成 <img>，不用等流结束 -->
                  <div v-if="isSending && aimessage2" class="msg-bubble bubble-ai">
                    <div class="msg-text msg-text-stream" v-html="renderMarkdown(aimessage2)"></div>
                  </div>
                  <!-- 流式期间站内预览/公开文件入口：工具返回固定 JSON 后立即出现在流式气泡下方 -->
                  <div v-if="messageFilePreviews(groupCurrentToolLog).length" class="msg-file-previews">
                    <div v-for="(pf, pi) in messageFilePreviews(groupCurrentToolLog)" :key="'spf-' + pi" class="msg-file-preview-item">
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
                  <!-- 流式期间的实时思考过程/工具调用面板：chunk_reason/chunk_tool 增量刷新，发言结束后随消息气泡入列展示 -->
                  <a-collapse v-if="groupCurrentReasonLog" class="message-collapse" ghost>
                    <a-collapse-panel key="reasoning" header="思考过程">
                      <div class="collapse-content">
                        <div v-if="groupCurrentReasonLog.length > 350">{{ truncateContent(groupCurrentReasonLog) }}<a @click="showDetailModal('思考过程详情', groupCurrentReasonLog)">点击查看详情</a></div>
                        <div v-else>{{ groupCurrentReasonLog }}</div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <a-collapse v-if="groupCurrentToolLog" class="message-collapse" ghost>
                    <a-collapse-panel key="tools" header="工具调用">
                      <div class="collapse-content">
                        <template v-if="toolLogs(groupCurrentToolLog).length">
                          <div v-for="(item, i) in visibleToolLogs(groupCurrentToolLog)" :key="'st-tool-' + i">
                            <div v-if="item.type === 'call'" class="tool-log-row">
                              <span class="tool-log-label">{{ item.order }}. {{ item.name }}</span>
                              <span v-if="item.result !== null" class="tool-log-status ok">已返回</span>
                              <span v-else-if="item.error" class="tool-log-status error">调用异常</span>
                              <span v-else class="tool-log-status running">执行中…</span>
                            </div>
                            <div v-else class="tool-log-text">{{ item.content }}</div>
                          </div>
                        </template>
                        <div v-else>{{ groupCurrentToolLog }}</div>
                      </div>
                    </a-collapse-panel>
                  </a-collapse>
                  <div v-if="groupStreamTodos.length" class="plan-todos plan-todos-stream">
                    <div class="plan-todos-title" :title="groupTodosCollapsed ? '展开待办清单' : '收起待办清单'" @click="groupTodosCollapsed = !groupTodosCollapsed">
                      <DownOutlined :class="['plan-todos-arrow', { collapsed: groupTodosCollapsed }]" />
                      执行计划（{{ groupStreamTodos.filter(t => t.isComplete).length }}/{{ groupStreamTodos.length }}）
                    </div>
                    <div v-show="!groupTodosCollapsed" class="plan-todos-body">
                      <div v-for="todo in groupStreamTodos" :key="todo.todoId" :class="['plan-todo-item', { done: todo.isComplete }]">
                        <span class="plan-todo-check">{{ todo.isComplete ? '✓' : '○' }}</span>
                        <span class="plan-todo-text">{{ todo.title }}</span>
                      </div>
                    </div>
                  </div>
                  <div class="msg-meta stream-status">{{ aimessage }}<span v-if="sendElapsedSeconds" class="token-count">已耗时: {{ sendElapsedSeconds }} 秒</span></div>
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
            <!-- 点名直答标签：选中成员后显示，可删除取消点名；发送时后端跳过主持人规划与总结 -->
            <div v-if="atTarget" class="at-target-bar">
              <a-tag closable class="at-target-tag" @close="clearAtTarget">
                <TeamOutlined /> @{{ atTarget.appName }} · 点名直答（跳过主持人与总结）
              </a-tag>
            </div>
            <!-- @ 成员选择面板：输入 @ 触发，实时按成员名过滤 -->
            <div v-if="atPicking && currentGroupMembers.length" class="at-member-popup">
              <div class="at-member-header">选择要 @ 的成员（直接回复，跳过主持人规划与总结）</div>
              <div v-for="m in atFilteredMembers" :key="'at-' + m.appId" class="at-member-item" @mousedown.prevent @click="pickAtMember(m)">
                <span class="at-member-name">{{ m.appName }}</span>
                <span v-if="m.isTerminator" class="at-member-role">主持人</span>
              </div>
              <div v-if="!atFilteredMembers.length" class="at-member-empty">没有匹配的成员</div>
            </div>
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
              <!-- 文字输入框；流式期间不再锁定，回车入队 -->
              <a-textarea
                v-model:value="newMessage"
                :placeholder="isSending ? '输入消息…（生成中，回车加入等待队列）' : '输入消息…'"
                class="msg-input"
                @pressEnter="handlePressEnter"
                :auto-size="{ minRows: 2, maxRows: 6 }"
                allow-clear
              />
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
                <!-- 流式输出方式选择：SSE（默认）/ SignalR，药丸分段切换，和左侧开关同高 -->
                <div class="stream-mode-selector">
                  <span
                    v-for="m in streamModeOptions"
                    :key="m.value"
                    :class="['stream-mode-option', { active: streamMode === m.value }]"
                    @click="streamMode = m.value"
                  >{{ m.label }}</span>
                </div>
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
          <div class="detail-modal-body">{{ detailModalContent }}</div>
        </a-modal>
      </div>
    </div>

    </div>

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
  SoundOutlined,
  RedoOutlined,
  ExclamationCircleFilled,
  EditOutlined,
  MoreOutlined,
  PushpinFilled,
  CloseOutlined,
  TeamOutlined,
  DownOutlined,
  EyeOutlined,
  ExportOutlined,
} from "@ant-design/icons-vue";
import FileUpload from "../../components/FileUpload.vue";
import ChatFilePreviewDrawer from "../../components/ai/ChatFilePreviewDrawer.vue";
import { uploadFile, getFileInfoById } from "../../api/file";
import { message, Modal, Select } from "ant-design-vue";
import { getAIChatsMyPageData, deleteAIChats, getAIChatsDetail } from "../../api/ai/aichats.js";
import { getMyGroupChats, addAIGroupChatChat, getGroupChatGateLogs } from "../../api/ai/aigroupchats.js";
import { useRoute, useRouter } from "vue-router";
import {
  getAIChatHistorysPageData,
  addAIChatHistorys,
  getChatPlan,
} from "../../api/ai/aichathistorys.js";
import * as signalR from '@microsoft/signalr';
import { GetSnowflakeId } from '../../api/baseapi';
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
// 本页为群聊专用页：只展示群聊会话，只创建群聊对话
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
// 只给最后一条 AI 回复留“重新生成”按钮（群聊一轮可能有多位发言人回复，取最后一条）
const lastAiReplyId = computed(() => {
  for (let i = messages.value.length - 1; i >= 0; i--) {
    if (messages.value[i].isSend === false) return messages.value[i].id;
  }
  return null;
});
const currentReceivingMsgId = ref(null);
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

const detailModalVisible = ref(false);
const detailModalContent = ref("");
const detailModalTitle = ref("");
// 流式输出方式：'sse'（默认，直连 AddSSE 接口读 HTTP 流）| 'signalr'（走 /api/MySignalRHub 旁路推送 + Add 接口）
const streamMode = ref('sse');
// 分段切换项：value 与上面发送逻辑里的 streamMode 判断保持一致
const streamModeOptions = [
  { value: 'sse', label: 'SSE 流式' },
  { value: 'signalr', label: 'SignalR' },
];

// 分页相关变量
const currentPage = ref(1);
const hasMoreMessages = ref(true);
const loadingMessages = ref(false);
const pageSize = ref(100); // 每页消息数量

// ===== 智能体群聊 =====
const groupChats = ref([]); // 可用的群聊列表 [{ id, name, icon, describe, members }]
const selectedGroupChat = ref(null); // 新建对话弹窗里选中的群聊 Id
// 群聊选择下拉选项：名称带成员数提示，方便用户区分
const groupChatOptions = computed(() =>
  groupChats.value.map((g) => ({
    value: g.id,
    label: `${g.name}（${(g.members || []).length} 位成员）`,
  }))
);
// 群聊流式状态：start 事件重置，逐位发言人 turn_start/chunk/turn_end 驱动多气泡渲染
const groupChatFlow = ref(null); // { groupChatId, groupChatName, turns: [{ key, authorAppId, authorName, round, isFinal, content, status }] }
const groupCurrentSpeaker = ref(null); // { authorAppId, authorName }：当前正在发言的成员（流式占位区显示）
const groupCurrentToolLog = ref(''); // 当前发言人的工具调用流式日志
const groupCurrentReasonLog = ref(''); // 当前发言人的思考过程流式日志
const groupStreamTodos = ref([]); // 当前发言人的官方待办实时快照（plantodosmsg 推送，流式占位区展示）
const groupTodosCollapsed = ref(false); // 流式待办面板折叠状态，新发言人开始发言时重置为展开

// ===== @点名直答 =====
// 输入 @ 弹出成员选择，选中后本轮只让被点名成员回复（后端跳过主持人规划与总结）
const atTarget = ref(null); // { appId, appName }：本轮 @ 的成员
const atPicking = ref(false); // 成员选择面板是否打开
// 当前群聊成员（按优先级排序，@ 面板候选列表）
const currentGroupMembers = computed(() => {
  const g = groupChats.value.find((it) => String(it.id) === String(activeConversation.value?.groupChatId || ''));
  const list = g && Array.isArray(g.members) ? g.members : [];
  return [...list].sort((a, b) => (a.priority || 0) - (b.priority || 0));
});
// @ 面板候选过滤：取最后一个 @ 后的关键字按成员名包含匹配
const atFilteredMembers = computed(() => {
  const kw = newMessage.value.slice(newMessage.value.lastIndexOf('@') + 1).trim().toLowerCase();
  if (!kw) return currentGroupMembers.value;
  return currentGroupMembers.value.filter((m) => (m.appName || '').toLowerCase().includes(kw));
});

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
          // 群聊会话：groupChatId 非空表示由多智能体群聊驱动（appId 为 0，标题栏显示群聊名）
          groupChatId: item.groupChatId || null,
          groupChatName: item.groupChatName || '',
        }));
        // 带 chatId 跳入（查看对话）时由 openReadonlyChat 接管选中，这里不再默认选第一条
        if (!route.query.chatId) {
          // 本页只展示群聊会话，默认选中第一条可见会话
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

// 加载群聊列表（新建对话弹窗里的群聊选项；GetMyGroupChats 返回有成员、可用的群聊）
const loadGroupChats = async () => {
  try {
    const response = await getMyGroupChats();
    if (response && response.code === 200 && response.data) {
      groupChats.value = response.data;
    }
  } catch (error) {
    // 群聊只是可选入口，加载失败不阻塞智能体对话
    console.error("加载群聊列表失败:", error);
  }
};

// 新建群聊对话弹窗：本页只建群聊会话（成员轮流发言，共享上下文）
const showAgentSelectionModal = () => {
  // 默认选中第一个群聊（无可用群聊时保持空）
  selectedGroupChat.value = groupChatOptions.value.length ? groupChatOptions.value[0].value : null;

  // 创建模态框
  const modal = Modal.confirm({
    title: "新建群聊对话",
    content: () =>
      h("div", { class: "agent-selection-modal" }, [
        h("div", { class: "modal-section-title" }, "选择群聊（成员轮流发言，共享上下文）"),
        h(Select, {
          placeholder: groupChatOptions.value.length ? "请选择群聊" : "暂无可用群聊，请先在群聊管理页创建",
          options: groupChatOptions.value,
          value: selectedGroupChat.value,
          showSearch: true,
          optionFilterProp: "label",
          disabled: groupChatOptions.value.length === 0,
          "onUpdate:value": (value) => {
            selectedGroupChat.value = value;
          },
          style: { width: "100%" },
        }),
        h("div", { class: "modal-group-link" }, [
          h("a", {
            href: "javascript:void(0)",
            onClick: () => {
              modal.destroy();
              router.push("/home/aimanagement/aigroupchatmg");
            },
          }, "管理群聊（新建/编辑/删除） →"),
        ]),
      ]),
    okText: "确认",
    cancelText: "取消",
    onOk: async () => {
      if (!selectedGroupChat.value) {
        message.warning("请选择群聊");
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
        await createGroupConversation(selectedGroupChat.value);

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

// 创建群聊会话（后端按群聊配置生成会话与欢迎语，返回新会话记录），创建后直接选中
const createGroupConversation = async (groupChatId) => {
  try {
    const response = await addAIGroupChatChat(groupChatId);
    if (response && response.code === 200 && response.data) {
      await loadConversations();
      // 后端返回的会话记录里带 id，直接选中；雪花Id按字符串传递避免精度丢失
      const conv = conversations.value.find((c) => c.id === response.data.id);
      if (conv) {
        await selectConversation(conv);
      } else {
        message.error("群聊会话创建成功，但未在会话列表中找到，请刷新后重试");
      }
    } else {
      throw new Error(response?.msg || "创建群聊会话失败");
    }
  } catch (error) {
    console.error("创建群聊会话失败:", error);
    // 异常向上抛给弹窗 onOk 展示提示，这里不再重复弹 message
    throw error;
  }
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

  // 重置分页参数
  currentPage.value = 1;
  hasMoreMessages.value = true;
  messages.value = [];

  // 加载聊天记录
  await loadChatHistory(conversation.id, 1);

  // 等待DOM更新后滚动到底部
  nextTick(() => {
    scrollToBottom();
  });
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

// 群聊历史轮次标注：后端不落库轮次字段，按成员固定发言顺序（Priority 升序 + 主持人收尾）推导
// “第 N 轮”标签、总结标签与“提前终止”提示条，保证刷新后与流式输出时展示一致
const annotateGroupMessages = async (list, groupChatId) => {
  let groupChat = groupChats.value.find((g) => String(g.id) === String(groupChatId));
  if (!groupChat) {
    await loadGroupChats();
    groupChat = groupChats.value.find((g) => String(g.id) === String(groupChatId));
  }
  if (!groupChat || !Array.isArray(groupChat.members) || groupChat.members.length === 0) return;
  const ordered = [...groupChat.members].sort((a, b) => (a.priority || 0) - (b.priority || 0));
  const terminator = ordered.find((m) => m.isTerminator) || null;
  const firstSpeaker = ordered.find((m) => !m.isTerminator) || ordered[0];
  const maxRounds = Math.max(1, groupChat.maxRounds || 1);
  // 时间正序下所有 AI 成员消息的索引
  const aiIdx = [];
  list.forEach((m, i) => {
    if (m.isSend !== true && m.authorAppId) aiIdx.push(i);
  });
  if (aiIdx.length === 0) return;
  let round = 0;
  let lastMemberRound = 0;
  const lastIdx = aiIdx[aiIdx.length - 1];
  // 总结识别优先用后端落库硬标志（IsGroupFinal 列），旧数据无标志时退回“最后一条由主持人发出”的推导
  const markedFinal = aiIdx.find((i) => list[i].isGroupFinal === true);
  let finalIdx = markedFinal !== undefined ? markedFinal : -1;
  if (finalIdx < 0 && terminator && String(list[lastIdx].authorAppId) === String(terminator.appId)) {
    finalIdx = lastIdx;
  }
  aiIdx.forEach((i) => {
    const m = list[i];
    if (i === finalIdx) {
      m.isGroupFinal = true;
      return;
    }
    if (String(m.authorAppId) === String(firstSpeaker.appId)) round += 1;
    m.groupRound = round;
    lastMemberRound = round;
  });
  // 总结前最后一轮 < maxRounds 说明门控提前终止：在总结消息前插入提示条（与流式 gate 事件一致）；
  // 若已有落库的 FINALIZE 轨迹提示条（GateLog 回显），不再重复插入
  const hasFinalizeLog = list.some((m) => m.gateDecision === 'FINALIZE');
  if (finalIdx >= 0 && lastMemberRound > 0 && lastMemberRound < maxRounds && !hasFinalizeLog) {
    const finalCreatedAt = list[finalIdx] ? list[finalIdx].createdAt : new Date().toISOString();
    list.splice(finalIdx, 0, {
      id: `gate-history-${groupChatId}-${finalIdx}`,
      conversationId: activeConversationId.value,
      isSend: false,
      content: '讨论已充分，主持人开始总结',
      gateNotice: true,
      createdAt: finalCreatedAt,
    });
  }
};

// 群聊协调流转轨迹回显：GateLog 已落库（主持人规划/门控决策/依赖交接/@点名直答），
// 刷新后按时间插入提示条，与流式展示一致（谁转给谁、指派给谁不再丢失）
const gateLogText = (log) => {
  if (log.summary) return log.summary;
  switch (log.decision) {
    case 'FINALIZE': return '讨论已充分，主持人开始总结';
    case 'CONTINUE': return log.nominatedName ? `主持人点名【${log.nominatedName}】优先发言` : '主持人判断：需要继续讨论';
    case 'HANDOFF': return log.nominatedName ? `已完成，交付给 @${log.nominatedName}` : '成员完成接力交接';
    default: return log.decision || '';
  }
};

const attachGroupGateLogs = async (list, chatId) => {
  try {
    const response = await getGroupChatGateLogs(chatId);
    if (!(response && response.code === 200 && Array.isArray(response.data)) || !response.data.length) return;
    const gateItems = response.data.map((log) => ({
      id: `gate-log-${log.id}`,
      conversationId: chatId,
      isSend: false,
      content: gateLogText(log),
      gateNotice: true,
      gateDecision: log.decision || '',
      createdAt: log.createTime || new Date().toISOString(),
    }));
    // 与消息列表合并后按时间升序重排，提示条插到流转发生的真实位置
    const merged = [...list, ...gateItems].sort((a, b) => new Date(a.createdAt) - new Date(b.createdAt));
    list.splice(0, list.length, ...merged);
  } catch (error) {
    // 轨迹回显失败不影响消息展示
    console.error('加载群聊协调流转轨迹失败:', error);
  }
};

// 群聊历史待办回显：GetChatPlan 按会话读待办明细（群聊不落主表 Session，主表无记录时后端也返回明细），
// 按 authorAppId 分组挂到对应发言人消息的 planTodos，刷新/翻页后气泡下方同流式一致展示执行计划进度
const attachGroupTodos = async (list, chatId) => {
  try {
    const response = await getChatPlan(chatId);
    if (response && response.code === 200 && response.data && Array.isArray(response.data.todos)) {
      const byApp = {};
      response.data.todos.forEach((todo) => {
        const key = String(todo.authorAppId || '');
        (byApp[key] = byApp[key] || []).push(todo);
      });
      list.forEach((m) => {
        if (m.isSend === false && m.authorAppId) {
          m.planTodos = byApp[String(m.authorAppId)] || [];
        }
      });
    }
  } catch (error) {
    // 待办回显失败不影响消息展示
    console.error('加载群聊成员待办失败:', error);
  }
};

// 加载聊天记录
const loadChatHistory = async (chatId, page) => {
  if (loadingMessages.value || !hasMoreMessages.value) return;

  loadingMessages.value = true;
  try {
    const response = await getAIChatHistorysPageData({
      whereId: chatId,
      pageNum: page,
      pageSize: pageSize.value,
    });

    if (response && response.code === 200 && response.data) {
      const historyData = response.data.data || [];

      // 处理消息格式
      const historyMessages = historyData.map((item) => {
        return {
          id: item.id,
          conversationId: item.aIChatsId,
          isSend: item.isSend,
          content: item.content,
          // 群聊工具/思考日志不落实体字段：历史回看从绑定日志（LogType 6/7）合成面板内容
          aiReasoningContent: extractBindLog(item, 7),
          aiToolsContent: extractBindLog(item, 6),
          fileNames: item.fileNames || '',
          contentFileUrls: item.contentFileUrls || '',
          aIChatHistorysBindLogs: item.aIChatHistorysBindLogs || [],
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
          // 群聊发言人：非空表示这条 AI 回复由某位成员智能体发出，气泡上方显示发言人名
          authorAppId: item.authorAppId || null,
          authorName: item.authorName || '',
          // 后端落库的总结硬标志：直接识别哪条是主持人总结，不再依赖成员顺序推导
          isGroupFinal: item.isGroupFinal === true,
          todosCollapsed: false, // 待办面板默认展开，可点击标题收起
        };
      });

      // 历史为时间倒序，转正序后做群聊轮次标注（成员发言顺序固定，可推导“第 N 轮/总结/提前终止提示条”）
      historyMessages.reverse();
      if (activeConversation.value && activeConversation.value.groupChatId) {
        // 流转轨迹回显：先插入 GateLog 提示条（谁转给谁、指派给谁），再做轮次标注与待办回显
        await attachGroupGateLogs(historyMessages, activeConversationId.value);
        await annotateGroupMessages(historyMessages, activeConversation.value.groupChatId);
        // 成员待办回显：GetChatPlan 读落库明细（含归属智能体），按发言人 ID 分组挂到对应消息气泡
        await attachGroupTodos(historyMessages, activeConversationId.value);
      }

      // 如果是第一页，直接替换消息列表，否则添加到列表开头（历史消息在前）
      if (page === 1) {
        messages.value = historyMessages;
      } else {
        // 翻页插入历史消息：跳过 messages watch 的自动滚底，滚动位置在下面手动恢复
        skipNextAutoScroll = true;

        // 保存当前滚动位置
        const container = messagesContainer.value;
        const beforeScrollHeight = container.scrollHeight;
        const beforeScrollTop = container.scrollTop;

        // 将新消息添加到列表开头
        messages.value = [...historyMessages, ...messages.value];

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
    console.error("加载聊天记录失败:", error);
    message.error("加载聊天记录失败: " + (error.message || error));
  } finally {
    loadingMessages.value = false;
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

// 输入 @ 弹出成员选择面板：检测到“新增一个 @ 字符”即打开；面板打开期间持续按关键字过滤，
// 仅当最后一个未闭合 @ 被删除（或其后输入了空格）才关闭
watch(newMessage, (val, oldVal) => {
  const atIdx = val.lastIndexOf('@');
  const open = atIdx >= 0 && !val.slice(atIdx + 1).includes(' ');
  if (!open) { atPicking.value = false; return; }
  if (val.endsWith('@') && (oldVal || '').length === val.length - 1) atPicking.value = true;
});

// @ 面板选中成员：把触发面板的 @ 替换为“@成员名 ”，记录点名目标，本轮发送时带上
const pickAtMember = (m) => {
  const val = newMessage.value;
  const atIdx = val.lastIndexOf('@');
  newMessage.value = (atIdx >= 0 ? val.slice(0, atIdx) : val) + `@${m.appName || ''} `;
  atTarget.value = { appId: m.appId, appName: m.appName };
  atPicking.value = false;
  focusMsgInput();
};

// 取消点名：只清目标与标记，文本里的“@成员名 ”留给用户自行删除
const clearAtTarget = () => {
  atTarget.value = null;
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
  const atAppId = atTarget.value?.appId || 0; // 本轮 @ 点名成员（0=未点名，走主持人规划+总结）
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
    atAppId, // 记录本轮点名目标：重试时沿用（@ 直答语义保持一致）
  };
  messages.value.push(userMessage);
  await postChatMessage(userMessage, {
    content: messageToSend,
    fileNames: currentFileNames,
    contentFileUrls: currentFileUrls,
    atAppId,
  });
  atTarget.value = null; // 发送后清除点名标记，下一条恢复全员流程
};

// 重试：仍走 Add 接口，靠 retryOfId 让服务端废弃上次失败的问答并累加重试次数，链路和首发完全一致
const retryMessage = async (failed) => {
  if (isSending.value || retryingMsgId.value) return;
  const target = messages.value.find((m) => m.id === failed.id);
  if (!target) return;
  // 先本地占位成“重试中”，挡住连点；最终状态以服务端返回为准
  target.sendStatus = 2;
  target.failReason = '';
  // 上次失败留下的回复全部摘掉（单聊一条 / 群聊可能多位发言人多条），避免同一个问题下挂着旧回复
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
      atAppId: target.atAppId || 0,
    });
  } finally {
    retryingMsgId.value = null;
  }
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
  // 本轮动态挂载参数：调用方（含重试链路）不显式传入时自动取当前内存态（跨消息保留）
  const {
    content, fileNames = [], contentFileUrls = [], retryOfId = 0, atAppId = 0,
  } = par;
  isSending.value = true;
  userMessage.atAppId = atAppId || 0; // 记录到消息上供重试沿用
  startSendTimer();
  currentReceivingMsgId.value = null;
  // 群聊流状态随新一轮发送重置（start 事件到达前不残留上轮的发言人）
  groupChatFlow.value = null;
  groupCurrentSpeaker.value = null;
  aimessage.value='正在思考....'
  aimessage2.value='';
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
    // 按选择的流式方式下发：SSE 直连 AddSSE 读响应流；SignalR 先建连接再走 Add 接口
    if (streamMode.value === 'sse') {
      const data = await sendViaSSE(snowflakeId, {
        content,
        fileNames,
        contentFileUrls,
        retryOfId,
        atAppId,
      }, abortController.signal);
      finalizeAiReply(data, userMessage, content, snowflakeId);
    } else {
      // 必须 await：连接没建立就发提问，这一轮的流式输出会全部推空
      await getAiMySignalRHubMsg(snowflakeId);
      const reulst = await addAIChatHistorys({
        aIChatsId: activeConversationId.value,
        id: snowflakeId,
        content: content,
        // 群聊不支持联网搜索与推荐问题，固定关闭
        isOnlineSearch: false,
        isRecommendQuestion: false,
        fileNames: fileNames.join(','),
        contentFileUrls: contentFileUrls.join(','),
        retryOfId: retryOfId,
        atAppId: atAppId,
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
            showAgentSelectionModal();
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
    4: '文件内容',
    5: '推荐问题'
  };
  return types[logType] || '未知';
};

// 从绑定日志提取群聊工具调用（LogType 6）/思考过程（LogType 7）文本，供“工具调用/思考过程”面板展示
const extractBindLog = (item, logType) => {
  const logs = (item.aIChatHistorysBindLogs || []).filter((l) => l.logType === logType);
  return logs.map((l) => l.logContent || '').join('\n');
};

// ==== 流式分片 handler：SignalR 推送与 SSE 解析共用，保证两种模式的展示行为完全一致 ====
const handleAiChunk = (msg) => {
  // 使用nextTick确保DOM更新
  nextTick(() => {
    // 实现逐字显示效果
    aimessage2.value += msg;
    // 滚动到底部以显示最新内容
    scrollToBottom();
  });
};
const handleProcessMsg = (msg) => {
  aimessage.value = msg;
};

// ==== 群聊流式事件（groupchatmsg 通道）：start / turn_start / chunk / turn_end ====
// 后端群聊协调引擎按成员优先级轮流广播，前端据此把每个发言人的回复渲染成独立气泡，
// 实时看到“哪位智能体在发言、各自说了什么”；发言人回复随 turn_end 逐条入列，done 不再重复入列。
const handleGroupChatMsg = (raw) => {
  let evt = null;
  try {
    evt = JSON.parse(raw);
  } catch (e) {
    return; // 非法 payload 直接丢弃
  }
  if (!evt || !evt.type) return;

  // start：新一轮群聊开始，重置流状态
  if (evt.type === 'start') {
    groupChatFlow.value = {
      groupChatId: evt.groupChatId,
      groupChatName: evt.groupChatName || '',
      turns: [],
    };
    groupCurrentSpeaker.value = null;
    groupCurrentToolLog.value = '';
    groupCurrentReasonLog.value = '';
    groupStreamTodos.value = [];
    aimessage.value = '群聊开始...';
    aimessage2.value = '';
    return;
  }

  const flow = groupChatFlow.value;
  if (!flow) return; // 没收到 start 的零星事件忽略

  if (evt.type === 'turn_start') {
    // 新发言人开始：流式占位区切到该发言人，文本/工具/思考累积清零（并行发言按发言人 ID 各自维护）
    groupCurrentSpeaker.value = { authorAppId: evt.authorAppId, authorName: evt.authorName || '' };
    aimessage2.value = '';
    groupStreamTodos.value = []; // 新发言人从零开始累积待办
    groupTodosCollapsed.value = false; // 新发言人默认展开待办面板
    groupCurrentToolLog.value = ''; // 新发言人从零开始累积工具/思考日志
    groupCurrentReasonLog.value = '';
    flow.turns.push({
      key: `${evt.authorAppId}-${evt.round}-${flow.turns.length}`,
      authorAppId: evt.authorAppId,
      authorName: evt.authorName || '',
      round: evt.round || 1,
      isFinal: !!evt.isFinal,
      content: '',
      toolLog: '',
      reasonLog: '',
      todos: [], // 该发言人的官方待办实时快照（plantodosmsg 推送，turn_end 随消息入列）
      status: 'speaking',
    });
    const speakingCount = flow.turns.filter((t) => t.status === 'speaking').length;
    aimessage.value = speakingCount > 1
      ? `${speakingCount} 位成员并行发言中...`
      : `${groupCurrentSpeaker.value.authorName || '成员'} 正在发言...`;
    scrollToBottom();
    return;
  }

  if (evt.type === 'chunk') {
    const delta = evt.delta || '';
    // 按发言人 ID 找对应流式轮次累积（并行发言时各自气泡互不串扰，turn_end 时以服务端 content 为准）
    const turn = flow.turns.find((t) => t.authorAppId === evt.authorAppId && t.status === 'speaking');
    if (turn) turn.content += delta;
    // 流式占位区逐字显示最新发言人的文本
    if (groupCurrentSpeaker.value && evt.authorAppId === groupCurrentSpeaker.value.authorAppId) {
      aimessage2.value += delta;
    }
    scrollToBottom();
    return;
  }

  if (evt.type === 'chunk_tool') {
    // 工具调用日志累积到对应发言人的轮次（turn_end 时随该消息入列展示），当前发言人同步刷新流式面板
    const turn = flow.turns.find((t) => t.authorAppId === evt.authorAppId && t.status === 'speaking');
    if (turn) turn.toolLog = (turn.toolLog || '') + (evt.delta || '');
    if (groupCurrentSpeaker.value && evt.authorAppId === groupCurrentSpeaker.value.authorAppId) {
      groupCurrentToolLog.value += evt.delta || '';
    }
    return;
  }

  if (evt.type === 'chunk_reason') {
    // 思考过程累积到对应发言人的轮次，当前发言人同步刷新流式面板
    const turn = flow.turns.find((t) => t.authorAppId === evt.authorAppId && t.status === 'speaking');
    if (turn) turn.reasonLog = (turn.reasonLog || '') + (evt.delta || '');
    if (groupCurrentSpeaker.value && evt.authorAppId === groupCurrentSpeaker.value.authorAppId) {
      groupCurrentReasonLog.value += evt.delta || '';
    }
    return;
  }

  if (evt.type === 'plantodosmsg') {
    // 发言人每完成一个 todos_* 工具调用即推送最新待办清单（带归属智能体标识），挂到对应轮次；
    // 若该发言人占据流式占位区，同步刷新流式面板的实时进度
    const turn = flow.turns.find((t) => t.authorAppId === evt.authorAppId && t.status === 'speaking');
    if (turn) turn.todos = evt.todos || [];
    if (groupCurrentSpeaker.value && evt.authorAppId === groupCurrentSpeaker.value.authorAppId) {
      groupStreamTodos.value = evt.todos || [];
    }
    return;
  }

  if (evt.type === 'turn_end') {
    // 发言人结束：按发言人 ID 找到对应轮次定稿（并行发言完成顺序不定，不能用最后一个 turn）
    const turn = flow.turns.find((t) => t.authorAppId === evt.authorAppId && t.status === 'speaking');
    if (turn) {
      turn.status = evt.isSuccess ? 'done' : 'failed';
      turn.content = evt.content || turn.content || '';
      turn.dbId = evt.dbId || null;
    }
    const aiMessage = {
      id: evt.dbId || Date.now(),
      conversationId: activeConversationId.value,
      isSend: false,
      content: evt.content || '',
      aiToolsContent: turn ? (turn.toolLog || '') : '',
      aiReasoningContent: turn ? (turn.reasonLog || '') : '',
      createdAt: new Date().toISOString(),
      cachedInputTokenCount: evt.cachedInputTokenCount || 0,
      inputTokenCount: evt.inputTokenCount || 0,
      outputTokenCount: evt.outputTokenCount || 0,
      totalTokenCount: evt.totalTokenCount || 0,
      reasoningTokenCount: evt.reasoningTokenCount || 0,
      dbId: evt.dbId || null,
      sendStatus: evt.isSuccess ? 0 : 1,
      failReason: evt.isSuccess ? '' : '该成员发言失败',
      retryCount: 0,
      authorAppId: evt.authorAppId || null,
      authorName: evt.authorName || '',
      // 群聊轮次信息：消息元信息行展示“第 N 轮 / 总结发言”
      isGroupFinal: turn ? turn.isFinal : false,
      groupRound: evt.round || (turn ? turn.round : 0),
      // 该发言人产生的官方待办（plantodosmsg 实时推送快照），气泡下方展示进度
      planTodos: turn ? (turn.todos || []) : [],
      todosCollapsed: false, // 待办面板默认展开，可点击标题收起
    };
    messages.value.push(aiMessage);
    // 该发言人若占据流式占位区则切到剩余并行发言人，否则等待下一位
    if (groupCurrentSpeaker.value && groupCurrentSpeaker.value.authorAppId === evt.authorAppId) {
      const speaking = flow.turns.filter((t) => t.status === 'speaking');
      if (speaking.length) {
        groupCurrentSpeaker.value = { authorAppId: speaking[0].authorAppId, authorName: speaking[0].authorName };
        aimessage2.value = '';
        // 并行发言时新发言人可能已推送过待办/日志（先于 turn_end 到达），恢复其已有快照
        groupStreamTodos.value = speaking[0].todos || [];
        groupCurrentToolLog.value = speaking[0].toolLog || '';
        groupCurrentReasonLog.value = speaking[0].reasonLog || '';
        aimessage.value = speaking.length > 1 ? `${speaking.length} 位成员并行发言中...` : `${speaking[0].authorName || '成员'} 正在发言...`;
      } else {
        groupCurrentSpeaker.value = null;
        aimessage2.value = '';
        groupStreamTodos.value = [];
        groupCurrentToolLog.value = '';
        groupCurrentReasonLog.value = '';
        aimessage.value = '等待成员发言...';
      }
    }
    scrollToBottom();
    return;
  }

  if (evt.type === 'gate') {
    // 主持人门控判断：总结收尾 / 点名下一位优先发言成员 / 继续按序讨论；以轻量提示行入列
    const gateText = evt.finalize
      ? (evt.summarizerName ? `讨论已充分，由【${evt.summarizerName}】进行总结` : '讨论已充分，主持人开始总结')
      : evt.nominatedName
        ? `主持人点名【${evt.nominatedName}】优先发言`
        : '主持人判断：需要继续讨论';
    messages.value.push({
      id: `gate-${evt.round || 0}-${Date.now()}`,
      conversationId: activeConversationId.value,
      isSend: false,
      content: gateText,
      gateNotice: true,
      createdAt: new Date().toISOString(),
    });
    aimessage.value = evt.finalize ? '讨论已充分，准备总结...' : '等待下一轮讨论...';
    scrollToBottom();
    return;
  }

  if (evt.type === 'handoff') {
    // 依赖接力交接：上游成员完成，交付给下一位成员（主持人给定执行顺序的阶段间交接），以轻量提示行入列
    messages.value.push({
      id: `handoff-${evt.round || 0}-${Date.now()}`,
      conversationId: activeConversationId.value,
      isSend: false,
      content: `【${evt.fromNames || ''}】已完成，交付给 @${evt.toNames || ''}`,
      gateNotice: true,
      createdAt: new Date().toISOString(),
    });
    aimessage.value = `等待 @${evt.toNames || ''} 接力...`;
    scrollToBottom();
    return;
  }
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
    case 'groupchatmsg': handleGroupChatMsg(data); break;
  }
};

/**
 * SSE 发送实现：POST /api/AIChatHistorys/AddSSE，边读流边把分片喂给共用 handler，
 * 收到 done（携带与 Add 的 reulst.data 同构的最终记录）后返回它；error 事件则抛业务异常。
 */
const sendViaSSE = async (snowflakeId, par, signal) => {
  const {
    content, fileNames = [], contentFileUrls = [], retryOfId = 0, atAppId = 0,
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
      // 群聊不支持联网搜索与推荐问题，固定关闭
      isOnlineSearch: false,
      isRecommendQuestion: false,
      fileNames: fileNames.join(','),
      contentFileUrls: contentFileUrls.join(','),
      retryOfId,
      atAppId,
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

  // ===== 群聊收尾：每位发言人的回复已随 turn_end 事件逐条入列，done（携带 authorAppId）只做状态收尾不重复入列；
  // 兜底：事件层丢失（如 SignalR 未连上）时列表里没有该回复，按下方单聊路径补一条最终回复 =====
  const isGroupDone = data.authorAppId != null;
  const groupReplyInList = isGroupDone && messages.value.some((m) => m.isSend === false && m.dbId && m.dbId === data.id);
  if (groupReplyInList) {
    const lastAiMsg = messages.value[messages.value.length - 1];
    userMessage.aiMsgId = lastAiMsg?.id;
    currentReceivingMsgId.value = lastAiMsg?.id || null;
    stopSendTimer();
    isSending.value = false;
    // 群聊多发言人逐条入列，done 只做状态收尾
    groupChatFlow.value = null;
    groupCurrentSpeaker.value = null;
    stopAiMySignalRHubMsg(snowflakeId);
    scrollToBottom();
    return;
  }

  const aiMessage = {
    id: data.id,
    conversationId: activeConversationId.value,
    isSend: data.isSend,
    content: data.content,
    aiToolsContent: extractBindLog(data, 6),
    aiReasoningContent: extractBindLog(data, 7),
    createdAt: data.createTime,
    durationSeconds: data.durationSeconds || 0,
    aIChatHistorysBindLogs: data.aIChatHistorysBindLogs || [],
    cachedInputTokenCount: data.cachedInputTokenCount || 0,
    inputTokenCount: data.inputTokenCount || 0,
    outputTokenCount: data.outputTokenCount || 0,
    totalTokenCount: data.totalTokenCount || 0,
    reasoningTokenCount: data.reasoningTokenCount || 0,
    dbId: data.id,
    sendStatus: sendFail ? 1 : 0,
    failReason: data.failReason || '',
    retryCount: data.retryCount || 0,
    // 群聊发言人（单聊为 null）；事件丢失时这里兜底补发的最终回复也能显示发言人名
    authorAppId: data.authorAppId || null,
    authorName: data.authorName || '',
  };
  messages.value.push(aiMessage);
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
connectionServer.on('groupchatmsg', handleGroupChatMsg)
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
  // 群聊流状态随停止重置，避免残留“正在发言”标签
  groupChatFlow.value = null;
  groupCurrentSpeaker.value = null;
  // 保存已接收的流式AI回复内容到消息列表（中断撤回时也需要展示）
  // 必须先取内容再停连接：stopAiMySignalRHubMsg 会把 aimessage2 清空，放在它后面等于永远存不下半截回复
  const streamedText = aimessage2.value;
  const pendingAsk = lastSentMessageId.value !== null
    ? messages.value.find((m) => m.id === lastSentMessageId.value)
    : null;
  stopAiMySignalRHubMsg();
  if (streamedText) {
    const aiMessage = {
      id: Date.now(),
      conversationId: activeConversationId.value,
      isSend: false,
      content: streamedText || '',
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
  await loadGroupChats(); // 加载群聊列表（新建对话弹窗选项）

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
    atTarget: atTarget.value ? { ...atTarget.value } : null, // 排队保留点名目标
    files: [...uploadedFileList.value],
    fileNames: [...pendingFileNames.value],
    fileUrls: [...pendingFileUrls.value],
  });
  newMessage.value = "";
  atTarget.value = null;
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
  atTarget.value = q.atTarget || null;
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
  atTarget.value = q.atTarget || null;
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
// 本页只展示群聊会话（groupChatId 非空），普通对话会话由“我的AI对话”页负责
const visibleConversations = computed(() =>
  sortedConversations.value.filter((it) => !!it.groupChatId)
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

// 重新生成：把最后一条提问之后的所有 AI 回复摘掉（群聊一轮可能多位发言人），再重试配对的那条提问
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

<style scoped>
.input-wrapper {
  position: relative;
}

/* ===== 群聊：发言人标签 / 会话行与标题栏群聊标识 / 新建弹窗选择区 ===== */
.msg-author {
  display: flex;
  align-items: center;
  gap: 5px;
  margin-bottom: 4px;
  padding-left: 2px;
  font-size: 12px;
  line-height: 16px;
  color: #722ed1;
}
.msg-author-icon {
  font-size: 12px;
}
.msg-author-name {
  font-weight: 600;
  max-width: 220px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.msg-author-tag {
  padding: 0 6px;
  border-radius: 8px;
  font-size: 10px;
  line-height: 16px;
  color: #722ed1;
  background: rgba(114, 46, 209, 0.08);
}
.msg-author-tag.speaking {
  color: #13c2c2;
  background: rgba(19, 194, 194, 0.1);
}
/* 群聊门控提示行：主持人判断讨论是否充分的轻量提示（无头像、无气泡底色，居中灰字） */
.row-gate-notice {
  display: flex;
  justify-content: center;
  margin: 2px 0;
}
.row-gate-notice .msg-avatar {
  display: none;
}
.row-gate-notice .msg-col {
  flex: none;
  align-items: center;
}
.row-gate-notice .msg-bubble {
  max-width: none;
}
.row-gate-notice .msg-text {
  padding: 2px 12px;
  border-radius: 10px;
  background: rgba(114, 46, 209, 0.06);
  color: #999;
  font-size: 12px;
  text-align: center;
}
.stream-author {
  margin-bottom: 6px;
}
.session-row-group {
  flex: none;
  font-size: 12px;
  color: #722ed1;
}
.group-chat-agent {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  color: #722ed1;
}
.modal-section-title {
  margin: 2px 0 6px;
  font-size: 12px;
  color: #999;
}
.modal-section-title:not(:first-child) {
  margin-top: 14px;
}
.modal-group-link {
  margin-top: 8px;
  text-align: right;
}
.modal-group-link a {
  font-size: 12px;
  color: #1677ff;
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