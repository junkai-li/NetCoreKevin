
using Common;
using kevin.AI.AgentFramework.Agent.KevinChatMessageStore;
using kevin.AI.AgentFramework.Const;
using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.Interfaces.Safety;
using kevin.AI.AgentFramework.Modality;
using kevin.AI.AgentFramework.TextLimits;
using kevin.AI.AgentFramework.TokenEstimation;
using kevin.AI.AgentFramework.Tools;
using kevin.Domain.Entities.AI;
using kevin.Domain.EventBus;
using kevin.Domain.Events;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using Kevin.AI.Dto;
using Kevin.log4Net;
using Kevin.SignalR.Service;
using Microsoft.Agents.AI;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Repository.Database;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace kevin.Application.Services.AI
{

    public class AIChatHistorysService : BaseService, IAIChatHistorysService
    {
        public IAIChatHistorysRp aIChatHistorysRp { get; set; }
        public IAIAgentService aIAgentService { get; set; }
        public IAIModelsService aIModelsService { get; set; }

        public IAIPromptsService aIPromptsService { get; set; }
        public IAIChatsService aIChatsService { get; set; }
        public IAIAppsService aIAppsService { get; set; }
        public IKevinAIChatMessageStore kevinAIChatMessageStore { get; set; }
        public ISignalRMsgService signalRMsgService { get; set; }
        /// <summary>聊天室流式推送</summary>
        public IHubContext<ChatRoomHub> chatRoomHub { get; set; }

        public IHttpClientFactory httpClientFactory { get; set; }

        private readonly IAIChatHistorysBindLogService _aIChatHistorysBindLogService;

        private readonly IAIShareInfoService _aIShareInfoService;

        private readonly IAIInputOutputSafetyService _aIInputOutputSafetyService;

        /// <summary>多模态内容构造器（远程文件 → AIContent/文本）</summary>
        private readonly IModalityContentBuilder _modalityContentBuilder;

        /// <summary>用户月度 Token 额度校验</summary>
        private readonly IAITokenQuotaService _aITokenQuotaService;

        /// <summary>用户 AI 上下文</summary>
        private readonly IUserAIContextService _userAIContextService;

        /// <summary>会话规划/待办服务</summary>
        private readonly IAIChatPlanService _aIChatPlanService;

        /// <summary>智能体群聊服务</summary>
        private readonly IAIGroupChatsService _aIGroupChatsService;

        public AIChatHistorysService(IHttpContextAccessor _httpContextAccessor, IAIChatHistorysRp _aIChatHistorysRp,
            IAIAgentService _aIAgentService, IAIModelsService _aIModelsService, IAIPromptsService _aIPromptsService,
            IAIChatsService _aIChatsService, IAIAppsService _aIAppsService, IKevinAIChatMessageStore _kevinAIChatMessageStore,
            ISignalRMsgService _signalRMsgService,
            IHttpClientFactory _httpClientFactory, IAIChatHistorysBindLogService _aIChatHistorysBindLogService,
            IAIChatMessageStoreCompactionService _aIChatMessageStoreCompactionService, IAIShareInfoService aIShareInfoService, IAIInputOutputSafetyService aIInputOutputSafetyService,
            IModalityContentBuilder modalityContentBuilder, IHubContext<ChatRoomHub> _chatRoomHub, IAITokenQuotaService aITokenQuotaService,
            IUserAIContextService userAIContextService, IAIChatPlanService aIChatPlanService, IAIGroupChatsService aIGroupChatsService
            ) : base(_httpContextAccessor)
        {
            this.aIChatHistorysRp = _aIChatHistorysRp;
            this.aIChatsService = _aIChatsService;
            this.aIAgentService = _aIAgentService;
            this.aIModelsService = _aIModelsService;
            this.aIPromptsService = _aIPromptsService;
            this.aIAppsService = _aIAppsService;
            this.kevinAIChatMessageStore = _kevinAIChatMessageStore;
            this.signalRMsgService = _signalRMsgService;
            this.chatRoomHub = _chatRoomHub;
            this.httpClientFactory = _httpClientFactory;
            this._aIChatHistorysBindLogService = _aIChatHistorysBindLogService;
            this._aIShareInfoService = aIShareInfoService;
            this._aIInputOutputSafetyService = aIInputOutputSafetyService;
            this._modalityContentBuilder = modalityContentBuilder;
            this._aITokenQuotaService = aITokenQuotaService;
            this._userAIContextService = userAIContextService;
            this._aIChatPlanService = aIChatPlanService;
            this._aIGroupChatsService = aIGroupChatsService;
        }

        /// <summary>获取我的ai聊天列表</summary>
        public async Task<dtoPageData<AIChatHistorysDto>> GetPageData(dtoPagePar<string> dtoPage)
        {
            var result = new dtoPageData<AIChatHistorysDto>();
            int skip = dtoPage.GetSkip();
            var data = aIChatHistorysRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (dtoPage.whereId > 0)
            {
                data = data.Where(t => t.AIChatsId == dtoPage.whereId);
            }
            else
            {
                throw new UserFriendlyException("必须传入聊天Id");
            }
            result.total = await data.CountAsync();
            result.data = (await data.AsNoTracking().OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPage.pageSize).ToListAsync()).MapToList<TAIChatHistorys, AIChatHistorysDto>();
            var logdata = await _aIChatHistorysBindLogService.GetByIds(result.data.Select(t => t.Id).ToList());
            foreach (var item in result.data)
            {
                item.aIChatHistorysBindLogs = logdata.Where(t => t.AIChatHistorysId == item.Id).ToList();
            }
            // 思考过程/工具日志从消息存储还原
            await FillReasoningAndToolsFromMessageStoreAsync(result.data, dtoPage.whereId);
            return result;
        }

        /// <summary>从消息存储还原每条回复的思考过程与工具调用日志</summary>
        private async Task FillReasoningAndToolsFromMessageStoreAsync(List<AIChatHistorysDto> pageData, long aIChatsId)
        {
            var targets = pageData.Where(t => t.IsSend == false).ToList();
            if (targets.Count == 0) return;

            using var db = new KevinDbContext();
            // 先只查轻量字段，第二步再按主键批量取 SerializedMessage
            var turnRowsByTarget = new Dictionary<long, List<(string? Role, string? MessageText, long Id)>>();
            var neededIds = new HashSet<long>();

            void AddTurnRow(long targetId, string? role, string? messageText, long id)
            {
                if (!turnRowsByTarget.TryGetValue(targetId, out var rows))
                {
                    rows = new List<(string? Role, string? MessageText, long Id)>();
                    turnRowsByTarget[targetId] = rows;
                }
                rows.Add((role, messageText, id));
                if (IsLogSourceRole(role)) neededIds.Add(id);
            }

            // 按 AIChatHistorysId 关联还原
            var targetIds = targets.Select(t => t.Id).ToList();
            var linkedRows = await db.Set<TAIChatMessageStore>().AsNoTracking()
                .Where(t => t.IsDelete == false && t.AIChatHistorysId != null && targetIds.Contains(t.AIChatHistorysId.Value))
                .OrderBy(t => t.CreateTime).ThenBy(t => t.Id)
                .Select(t => new { t.Id, t.Role, t.MessageText, t.AIChatHistorysId })
                .ToListAsync();
            var linkedGroups = linkedRows.GroupBy(t => t.AIChatHistorysId!.Value).ToDictionary(g => g.Key, g => g.ToList());
            var legacyTargets = new List<AIChatHistorysDto>();
            foreach (var target in targets)
            {
                if (linkedGroups.TryGetValue(target.Id, out var turnRows))
                {
                    foreach (var row in turnRows) AddTurnRow(target.Id, row.Role, row.MessageText, row.Id);
                }
                else
                {
                    legacyTargets.Add(target);
                }
            }

            if (legacyTargets.Count > 0)
            {
                // 老数据无关联列，按提问时间窗还原
                var threadId = aIChatsId.ToString();
                // 取会话全部提问/回复行（含软删），确定时间窗边界
                var allRows = await aIChatHistorysRp.Query(isDataPer: true).AsNoTracking()
                    .Where(t => t.AIChatsId == aIChatsId && t.TenantId == CurrentUser.TenantId)
                    .Select(t => new { t.Id, t.IsSend, t.IsDelete, t.CreateTime })
                    .ToListAsync();
                var activeAsks = allRows.Where(t => !t.IsDelete && t.IsSend).OrderBy(t => t.CreateTime).ThenBy(t => t.Id).ToList();
                var askBoundaries = allRows.Where(t => t.IsSend).Select(t => t.CreateTime).Distinct().OrderBy(t => t).ToList();
                if (activeAsks.Count > 0)
                {
                    var targetWindows = new Dictionary<long, (DateTime Start, DateTime? End)>();
                    foreach (var target in legacyTargets)
                    {
                        var ask = activeAsks.LastOrDefault(a => a.CreateTime <= target.CreateTime);
                        if (ask == null) continue;
                        var nextAskTime = askBoundaries.FirstOrDefault(t => t > ask.CreateTime);
                        targetWindows[target.Id] = (ask.CreateTime, nextAskTime == default ? null : nextAskTime);
                    }
                    if (targetWindows.Count > 0)
                    {
                        var minStart = targetWindows.Values.Min(w => w.Start);
                        var maxEnd = targetWindows.Values.Any(w => w.End == null) ? (DateTime?)null : targetWindows.Values.Max(w => w.End!.Value);
                        var query = db.Set<TAIChatMessageStore>().AsNoTracking()
                            .Where(t => t.ThreadId == threadId && t.IsDelete == false && t.AIChatHistorysId == null && t.CreateTime >= minStart);
                        if (maxEnd.HasValue)
                        {
                            var upper = maxEnd.Value;
                            query = query.Where(t => t.CreateTime < upper);
                        }
                        var storeRows = await query
                            .OrderBy(t => t.CreateTime).ThenBy(t => t.Id)
                            .Select(t => new { t.Id, t.Role, t.MessageText, t.CreateTime })
                            .ToListAsync();
                        foreach (var target in legacyTargets)
                        {
                            if (!targetWindows.TryGetValue(target.Id, out var window)) continue;
                            foreach (var row in storeRows)
                            {
                                if (row.CreateTime < window.Start || (window.End != null && row.CreateTime >= window.End.Value)) continue;
                                AddTurnRow(target.Id, row.Role, row.MessageText, row.Id);
                            }
                        }
                    }
                }
            }
            if (turnRowsByTarget.Count == 0) return;

            // 批量取助手/工具消息的 SerializedMessage
            var serializedMap = new Dictionary<long, string?>();
            const int batchSize = 200;
            var idList = neededIds.ToList();
            for (var i = 0; i < idList.Count; i += batchSize)
            {
                var batch = idList.GetRange(i, Math.Min(batchSize, idList.Count - i));
                var serializedRows = await db.Set<TAIChatMessageStore>().AsNoTracking()
                    .Where(t => batch.Contains(t.Id))
                    .Select(t => new { t.Id, t.SerializedMessage })
                    .ToListAsync();
                foreach (var row in serializedRows) serializedMap[row.Id] = row.SerializedMessage;
            }

            foreach (var target in targets)
            {
                if (!turnRowsByTarget.TryGetValue(target.Id, out var turnRows)) continue;
                var extractMessages = turnRows.Select(r => new AIHistoryContentExtractor.ExtractMessage(r.Role, r.MessageText, serializedMap.GetValueOrDefault(r.Id))).ToList();
                var log = AIHistoryContentExtractor.Extract(extractMessages);
                if (!string.IsNullOrEmpty(log.Reasoning)) target.AIReasoningContent = log.Reasoning;
                if (!string.IsNullOrEmpty(log.Tools)) target.AIToolsContent = log.Tools;
            }
        }

        /// <summary>只有助手/工具消息会产出日志</summary>
        private static bool IsLogSourceRole(string? role)
        {
            return string.Equals(role, ChatRole.Assistant.Value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, ChatRole.Tool.Value, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>获取当前会话的上下文使用量（未压缩历史 + 压缩摘要估算 Token）</summary>
        public async Task<AIContextUsageDto> GetContextUsage(long aIChatsId)
        {
            var result = new AIContextUsageDto();
            using var db = new KevinDbContext();
            var chat = await db.Set<TAIChats>().Where(t => t.Id == aIChatsId && t.IsDelete == false && t.TenantId == CurrentUser.TenantId).FirstOrDefaultAsync();
            if (chat == default) return result;
            var aiapp = await db.Set<TAIApps>().Where(t => t.Id == chat.AppId && t.IsDelete == false).FirstOrDefaultAsync();
            if (aiapp == default) return result;
            var modelId = aiapp.ChatModelID.ToTryInt64();
            if (modelId <= 0)
            {
                // Auto 模式未落具体模型：取候选范围内第一个可用聊天模型
                var chatModelQuery = db.Set<TAIModels>()
                    .Where(t => t.IsDelete == false && t.AIModelType == AIModelType.Chat);
                var candidateModelIds = AIAppsService.GetAutoCandidateModelIds(aiapp.ChatModelID);
                if (candidateModelIds.Count > 0)
                {
                    modelId = await chatModelQuery
                        .Where(t => candidateModelIds.Contains(t.Id))
                        .OrderByDescending(t => t.CreateTime)
                        .Select(t => t.Id)
                        .FirstOrDefaultAsync();
                }
                if (modelId <= 0)
                {
                    modelId = await chatModelQuery
                        .OrderByDescending(t => t.CreateTime)
                        .Select(t => t.Id)
                        .FirstOrDefaultAsync();
                }
            }
            // 直接查库，模型缺失时静默降级为无上限
            var aiModel = modelId > 0
                ? await db.Set<TAIModels>().Where(t => t.Id == modelId && t.IsDelete == false).Select(t => new { t.MaxAskPromptSize, t.AnswerTokens }).FirstOrDefaultAsync()
                : null;
            if (aiModel != default && aiModel.MaxAskPromptSize > 0)
            {
                // 预算口径与压缩/裁剪一致
                result.MaxTokens = TokenEstimator.ResolveAskBudget(aiModel.MaxAskPromptSize, aiModel.AnswerTokens);
            }
            var threadId = aIChatsId.ToString();
            // 只统计未压缩历史
            var historyRows = await db.Set<TAIChatMessageStore>()
                .Where(t => t.ThreadId == threadId && t.IsDelete == false && t.IsCompaction == false)
                .Select(t => t.SerializedMessage)
                .ToListAsync();
            result.HistoryTokens = historyRows.Sum(t => AIChatMessageStoreCompactionRunner.EstimateStoredMessageTokens(t, aiapp.ContentLengthLimit));
            var compactionTexts = await db.Set<TAIChatMessageStoreCompaction>()
                .Where(t => t.ThreadId == threadId && t.IsDelete == false)
                .Select(t => t.CompactionResultMessageText)
                .ToListAsync();
            result.CompactionTokens = compactionTexts.Sum(t => TokenEstimator.EstimateTokens(t));
            result.UsedTokens = result.HistoryTokens + result.CompactionTokens;
            // 百分比按未压缩历史计算并向下取整
            result.Percent = result.MaxTokens > 0 ? (int)Math.Min(100, Math.Floor(result.HistoryTokens * 100d / result.MaxTokens)) : 0;
            result.TriggerRatio = aiapp.IsAIMessageCompaction ? Math.Clamp(aiapp.CompactionTriggerRatio <= 0 ? 70 : aiapp.CompactionTriggerRatio, 10, 95) : 0;
            var lastInput = await db.Set<TAIChatHistorys>()
                .Where(t => t.AIChatsId == aIChatsId && t.IsDelete == false && t.IsSend == false && t.InputTokenCount != null)
                .OrderByDescending(t => t.CreateTime)
                .Select(t => t.InputTokenCount)
                .FirstOrDefaultAsync();
            result.LastInputTokens = (int)(lastInput ?? 0);
            return result;
        }

        /// <summary>新建聊天（SignalR 流式输出）</summary>
        public Task<AIChatHistorysDto> Add(AIChatHistorysDto par, CancellationToken cancellationToken)
            => AddCoreAsync(par, identity => new SignalRChatStreamOutput(signalRMsgService, identity), cancellationToken);

        /// <summary>聊天室发送（房间分组流式输出）</summary>
        public Task<AIChatHistorysDto> AddToRoom(AIChatHistorysDto par, long roomId, CancellationToken cancellationToken)
            => AddCoreAsync(par, askId => new RoomChatStreamOutput(chatRoomHub, roomId.ToString(), askId), cancellationToken);

        /// <summary>使用调用方自备的流式输出通道</summary>
        public Task<AIChatHistorysDto> AddWithStreamOutput(AIChatHistorysDto par, Func<string, IChatStreamOutput> outputFactory, CancellationToken cancellationToken)
            => AddCoreAsync(par, outputFactory, cancellationToken);

        /// <summary>新建聊天（SSE 流式输出）</summary>
        public async Task AddSSE(AIChatHistorysDto par, CancellationToken cancellationToken)
        {
            var response = HttpContextAccessor.HttpContext?.Response;
            if (response == default)
            {
                throw new UserFriendlyException("SSE 输出需要在 HTTP 请求上下文中调用");
            }
            if (!response.HasStarted)
            {
                response.ContentType = "text/event-stream";
                response.Headers["Cache-Control"] = "no-cache";
                response.Headers["Connection"] = "keep-alive";
                // 关闭代理缓冲，保证分片实时下发
                response.Headers["X-Accel-Buffering"] = "no";
            }
            var sseOutput = new SseChatStreamOutput(response);
            try
            {
                var result = await AddCoreAsync(par, _ => sseOutput, cancellationToken);
                await sseOutput.WriteAsync("done", SerializeForClient(result));
            }
            catch (UserFriendlyException ex)
            {
                // 响应头已下发，改以 SSE error 事件回传提示
                await sseOutput.WriteAsync("error", ex.Message);
            }
            // 显式结束响应，避免前端误判为未完整关闭；客户端已断开时忽略异常
            try
            {
                await response.CompleteAsync();
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn($"[会话Id:{par.AIChatsId}] SSE 响应收尾失败（可能客户端已断开）:", ex);
            }
        }

        /// <summary>序列化为 done 事件体（复用 MVC JsonSerializerOptions）</summary>
        private string SerializeForClient(AIChatHistorysDto result)
        {
            var jsonOptions = _serviceProvider
                ?.GetService<IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>>()?.Value?.JsonSerializerOptions;
            return JsonSerializer.Serialize(result, jsonOptions);
        }

        /// <summary>聊天处理主流程入口：补齐带会话Id的日志后继续上抛</summary>
        private async Task<AIChatHistorysDto> AddCoreAsync(AIChatHistorysDto par, Func<string, IChatStreamOutput> outputFactory, CancellationToken cancellationToken)
        {
            var logTag = $"[会话Id:{par?.AIChatsId ?? 0}]";
            try
            {
                return await AddCoreInternalAsync(par, outputFactory, cancellationToken, logTag);
            }
            catch (UserFriendlyException ex)
            {
                // 业务校验中断：接口返回 code=400
                LogHelper.logger.Warn($"{logTag} 发送被业务校验中断（返回 code=400）：{ex.Message}");
                throw;
            }
            catch (OperationCanceledException)
            {
                // 客户端中止/超时属正常行为
                throw;
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error($"{logTag} 发送发生未处理异常：{ex.Message}", ex);
                throw;
            }
        }

        /// <summary>聊天处理主流程（SignalR / SSE 共用）</summary>
        private async Task<AIChatHistorysDto> AddCoreInternalAsync(AIChatHistorysDto par, Func<string, IChatStreamOutput> outputFactory, CancellationToken cancellationToken, string logTag)
        {
            await _aITokenQuotaService.EnsureQuotaAvailableAsync();
            var reslutUserCheck = await _aIInputOutputSafetyService.CheckUserInput(par.Content);
            if (!reslutUserCheck.Item1)
            {
                throw new UserFriendlyException($"输入内容非法：{reslutUserCheck.Item2?.SafetyMessage}");
            }
            var aichas = await aIChatsService.GetDetails(par.AIChatsId);
            // 群聊会话交由群聊协调引擎处理
            if (aichas.GroupChatId.HasValue)
            {
                return await _aIGroupChatsService.SendToGroupAsync(par, outputFactory, cancellationToken);
            }
            var aiapp = await aIAppsService.GetDetails(aichas.AppId);
            logTag += $"[智能体Id:{aiapp.Id}]";

            var retryCount = await DiscardRetriedTurnAsync(par, cancellationToken);

            var count = await aIChatHistorysRp.Query().Where(t => t.IsDelete == false && t.AIChatsId == par.AIChatsId).CountAsync(cancellationToken);
            if (count >= aiapp.ChatMessageLimit)
            {
                throw new UserFriendlyException($"聊天记录已达上限{aiapp.ChatMessageLimit}条，为了更好的体验，建议新建聊天对话噢！");
            }
            // 超过上限的提问整行 INSERT 会超 max_allowed_packet，提前拦截
            var askLength = par.Content?.Length ?? 0;
            var askLimit = CharLimits.AskContent;
            if (askLength > askLimit)
            {
                throw new UserFriendlyException($"单条消息内容过长（{askLength} 字符，上限 {askLimit} 字符），请精简或分批发送。");
            }
            if ((await aIAppsService.GetMyALLList()).Any(t => t.Id == aichas.AppId) == false)
            {
                throw new UserFriendlyException("智能体权限不足，无法使用");
            }
            // 计划轮只做规划不执行，关闭执行类能力
            if (par.AgentMode == 1)
            {
                aiapp.IsAITools = false;
                aiapp.IsSkill = false;
                aiapp.IsMcp = false;
                aiapp.IsMemory = false;
                aiapp.IsImageGeneration = false;
            }
            var fallbackModels = await ResolveAutoModelAndFallbacksAsync(aiapp, par.AIChatsId);
            var aIModels = await aIModelsService.GetDetails(aiapp.ChatModelID.ToTryInt64());
            var aIPrompts = await aIPromptsService.GetDetails(aiapp.AIPromptID);
            var add = par.MapTo<TAIChatHistorys>();
            add.Id = par.Id == default ? SnowflakeIdService.GetNextId() : par.Id;
            logTag += $"[提问记录Id:{add.Id}]";
            // 按提问记录 Id 构建本次请求的流式输出通道
            var output = outputFactory(add.Id.ToString());
            add.IsDelete = false;
            add.CreateTime = DateTime.Now;
            add.CreateUserId = CurrentUser.UserId;
            add.TenantId = CurrentUser.TenantId;
            add.IsSend = true;
            add.RetryCount = retryCount;
            //回复消息
            var addAi = new TAIChatHistorys
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = CurrentUser.UserId,
                TenantId = CurrentUser.TenantId,
                IsSend = false,
                AIChatsId = par.AIChatsId
            };
            // 先按失败落库，成功后改回，任一环节异常都留下可重试记录
            var initialStatus = retryCount > 0 ? AIChatHistorysSendStatusEnums.Retrying : AIChatHistorysSendStatusEnums.Fail;
            add.SendStatus = initialStatus;
            add.FailReason = SendInterruptedReason;
            addAi.SendStatus = initialStatus;
            addAi.FailReason = SendInterruptedReason;
            // 思考过程/工具调用日志仅用于当次返回，不回写数据库
            string? toolsLogBuffer = null;
            string? reasoningLogBuffer = null;
            aIChatHistorysRp.Add(add);
            await aIChatHistorysRp.SaveChangesAsync(cancellationToken);
            // 推荐问题并行任务（try 外收割）
            Task<string?>? recommendTask = null;
            AISetting? aiSetting = default;
            // 本轮耗时起点
            var turnStart = DateTime.UtcNow;
            // 规划/待办状态（提到 try 外，暂停时也能落库）
            AIAgent? runAgent = null;
            AgentSession? runSession = null;
            IReadOnlyList<TodoItem>? runTodos = null;
            string? planCurrentMode = null;
            // 已输出文本累积（暂停时随失败记录落库）
            string? partialReplyText = null;
            // 中止快照（暂停收尾时落库恢复）
            string? abortSessionJson = null;
            IReadOnlyList<TodoItem>? abortTodos = null;
            try
            {
                string systemPrompt = SystemPrompt.SystemPromptText;
                // 用户 AI 上下文
                var userContextPrompt = await _userAIContextService.BuildUserContextPromptAsync(CurrentUser.UserId);
                if (!string.IsNullOrWhiteSpace(userContextPrompt)) systemPrompt += "\n" + userContextPrompt;
                systemPrompt += "\n 智能体提示词规则：\n" + aIPrompts.Prompt;
                await _aIChatHistorysBindLogService.AddEdit(new TAIChatHistorysBindLog() { AIChatHistorysId = addAi.Id, LogContent = systemPrompt, LogType = AIChatHistorysBindLogEnums.SystemPrompt });
                List<string> OtherContents = new List<string>();

                // 模型是否支持音频输入
                var enableAudioInput = aIModels.AIModelType.HasFlag(AIModelType.AudioUnderstanding);

                _aIShareInfoService.InitData(new AIShareInfoDto
                {
                    AIAppsId = aiapp.Id,
                    AIChatsId = add.AIChatsId,
                    AIChatHistorysId = addAi.Id,
                    UserId = CurrentUser.UserId,
                    UserName = CurrentUser.UserName,
                    TenantId = CurrentUser.TenantId,
                    AuthorizedDomains = aiapp.AuthorizedDomains,
                    ContentLengthLimit = aiapp.ContentLengthLimit,
                    IsSecurityIntercept = aiapp.IsSecurityIntercept,
                    ChatMessageLimit = aiapp.ChatMessageLimit,
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    EnableAudioInput = enableAudioInput
                });
                #region 文件处理

                var aiFilData = await AIFileUrlsHandle(add, aiapp, addAi, enableAudioInput, output, cancellationToken);
                if (aiFilData.ExtractedTexts.Count > 0)
                    OtherContents.AddRange(aiFilData.ExtractedTexts);

                #endregion

                #region 联网搜索
                await AppendOnlineSearchContextAsync(par, add, aiapp, addAi, aIModels, output, OtherContents);
                #endregion

                // 上一轮推荐问题（供本轮指代理解）
                var lastRecommendContext = await BuildLastRecommendQuestionsContextAsync(par.AIChatsId, add.CreateTime, cancellationToken);

                // 按模型上下文窗口裁剪补充上下文（预留召回/摘要空间）
                var tailReserveTokens = 0;
                if (par.ExternalMessages is not { Count: > 0 })
                {
                    if (aiapp.IsMemory)
                        tailReserveTokens += TokenEstimator.EstimateTokensByCharCount(CharLimits.AutoRecallReserve);
                    if (aiapp.IsAutoGetAIMessageCompaction && aiapp.IsAIMessageCompaction)
                        tailReserveTokens += TokenEstimator.EstimateTokensByCharCount(AIAppsService.GetCompactionMaxLength(aIModels.MaxAskPromptSize, aIModels.AnswerTokens, systemPrompt));
                }
                OtherContents = TrimContentsByAskTokenBudget(OtherContents, systemPrompt, add.Content, aIModels.MaxAskPromptSize, aIModels.AnswerTokens, tailReserveTokens);

                // 空输入保护
                if (string.IsNullOrWhiteSpace(add.Content) && OtherContents.Count == 0 && aiFilData.MediaContents.Count == 0)
                {
                    throw new UserFriendlyException("请输入要咨询的内容（或上传可解析的文件）后再发送。");
                }
                // 须在空输入校验之后追加
                if (!string.IsNullOrEmpty(lastRecommendContext)) OtherContents.Add(lastRecommendContext);

                var userContents = new List<AIContent>(1 + OtherContents.Count + aiFilData.MediaContents.Count)
                {
                    new TextContent(add.Content ?? "")
                };

                foreach (var text in OtherContents)
                {
                    if (!string.IsNullOrEmpty(text)) userContents.Add(new TextContent(text));
                }
                userContents.AddRange(aiFilData.MediaContents);
                ChatMessage mgs = new(ChatRole.User, userContents);
                var chatAgOs = await aIAppsService.GetAppAIAgentOptions(aiapp, aIPrompts, systemPrompt, par, userQuery: par.ExternalMessages is { Count: > 0 } ? null : add.Content, perRound: AIPerRoundOverride.From(par), aIChatHistorysId: addAi.Id);
                // 推荐问题与主回答并行生成，结束后收割
                if (par.IsRecommendQuestion)
                {
                    recommendTask = GenerateRecommendedQuestionsAsync(aiapp, aIPrompts, aIModels, systemPrompt, par, add.Content ?? "", cancellationToken);
                }
                // 轮初待办快照（供实时推送分配批次）
                var planTodoSnapshot = await _aIChatPlanService.GetTodoRowsAsync(add.AIChatsId);
                switch (aIModels.AIType)
                {
                    case Domain.Share.Enums.AIType.OpenAI:
                    case Domain.Share.Enums.AIType.ZhiPuAI:
                    case Domain.Share.Enums.AIType.AzureOpenAI:
                    default:
                        await output.WriteAsync("processmsg", "正在结合相关信息思考....");
                        aiSetting = new AISetting
                        {
                            AIUrl = aIModels.EndPoint,
                            AIKeySecret = aIModels.ModelKey,
                            AIDefaultModel = aIModels.ModelName,
                            IsStreame = aiapp.MsgType == 2,
                            IsHttpLog = aiapp.IsHttpLog,
                            MaxRetries = aiapp.MaxRetries,
                            NetworkTimeout = aiapp.NetworkTimeout,
                            IsAISkills = aiapp.IsSkill,
                            IsAITools = aiapp.IsAITools,
                            IsMcpTools = aiapp.IsMcp,
                            IsMemory = aiapp.IsMemory,
                            IsKnowledgeBase = aiapp.KmsId.HasValue && aiapp.KmsId.Value > 0,
                            EnableAudioInput = enableAudioInput,
                            FallbackModels = fallbackModels,
                            StreameCallback = async (msg) =>
                            {
                                await output.WriteAsync("aimsg", msg);
                                // 累积已输出文本
                                partialReplyText = CharLimits.AppendWithCap(partialReplyText, msg, CharLimits.AnswerContent);
                            },
                            ToolStreameCallback = async (msg) =>
                            {
                                // 工具日志截断后累加，总量封顶
                                var toolLog = CharLimits.Truncate(msg, aiapp.ContentLengthLimit);
                                toolsLogBuffer = CharLimits.AppendWithCap(toolsLogBuffer, toolLog, CharLimits.ToolsLog);
                                if (aiapp.IsToolLog)
                                {
                                    await output.WriteAsync("aIToolsContentMsg", toolLog);
                                }
                            },
                            ReasoningStreameCallback = async (msg) =>
                            {
                                var reasoningLog = CharLimits.Truncate(msg, aiapp.ContentLengthLimit);
                                reasoningLogBuffer = CharLimits.AppendWithCap(reasoningLogBuffer, reasoningLog, CharLimits.ReasoningLog);
                                if (aiapp.IsThinkingLog)
                                {
                                    await output.WriteAsync("aIReasoningContentMsg", reasoningLog);
                                }
                            },
                            // 待办实时推送
                            PlanTodosStreameCallback = async (todos) =>
                            {
                                var assigned = AIChatPlanService.AssignTodoBatchIds(todos, planTodoSnapshot);
                                var todoJson = System.Text.Json.JsonSerializer.Serialize(assigned.Select(a => new
                                {
                                    todoId = a.Item.Id,
                                    title = a.Item.Title ?? "",
                                    description = a.Item.Description,
                                    isComplete = a.Item.IsComplete,
                                    batchId = a.BatchId
                                }));
                                await output.WriteAsync("plantodosmsg", todoJson);
                            },
                            // 中止快照回调
                            PlanAbortSessionCallback = async (sessionJson, todos) =>
                            {
                                abortSessionJson = sessionJson;
                                abortTodos = todos;
                                await Task.CompletedTask;
                            },
                        };
                        var turnMessages = BuildTurnMessages(par, mgs, aiapp.ContentLengthLimit);
                        // 恢复规划会话状态
                        string? planSessionJson;
                        (planSessionJson, planCurrentMode) = await _aIChatPlanService.GetPlanStateAsync(add.AIChatsId);
                        var targetMode = par.AgentMode == 1 ? "plan"
                            : (par.AgentMode == 0 && planCurrentMode == "plan" ? "execute" : null);
                        string runText;
                        TokenConsumptionInfo? runToken;
                        (runAgent, runSession, runTodos, runText, runToken) = await aIAgentService.CreateOpenAIAgentAndSendMSG(aiSetting, chatAgOs, turnMessages, planSessionJson, targetMode, withSession: true, cancellationToken: cancellationToken);
                        var reslutAiCheck = await _aIInputOutputSafetyService.CheckAIOutput(runText);
                        if (!reslutAiCheck.Item1)
                        {
                            throw new UserFriendlyException($"AI输出内容非法：{reslutAiCheck.Item2?.SafetyMessage}");
                        }
                        addAi.Content = CharLimits.ShrinkForDb(runText, CharLimits.AnswerContent);
                        addAi.ModelName = aiSetting.AIDefaultModel;
                        if (runToken != default)
                        {
                            addAi.CachedInputTokenCount = runToken.CachedInputTokenCount;
                            addAi.InputTokenCount = runToken.InputTokenCount;
                            addAi.OutputTokenCount = runToken.OutputTokenCount;
                            addAi.TotalTokenCount = runToken.TotalTokenCount;
                            addAi.ReasoningTokenCount = runToken.ReasoningTokenCount;
                        }
                        // 模型报错以正文返回，用 LastError 判定本轮失败
                        var sendFail = aiSetting.LastError != default;
                        addAi.FailReason = sendFail ? BuildFailReason(aiSetting.LastError!, aiSetting, add.RetryCount) : null;
                        SetSendStatus(add, addAi, sendFail, addAi.FailReason);
                        addAi.DurationSeconds = Math.Round((DateTime.UtcNow - turnStart).TotalSeconds, 1);
                        // 写回规划会话状态与待办
                        await TrySavePlanStateAsync(runAgent, runSession, add.AIChatsId, targetMode ?? planCurrentMode, runTodos);
                        break;
                }
            }
            catch (UserFriendlyException)
            {
                // 业务错误：软删提前落库的提问后按 400 上抛
                await DropEarlyMessages(add);
                throw;
            }
            catch (Exception ex)
            {
                // 非业务异常：以失败态收尾并正常返回
                var failReason = BuildFailReason(ex, aiSetting, add.RetryCount);
                if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested)
                {
                    LogHelper.logger.Info($"{logTag} 发送被客户端中止：{failReason}");
                }
                else
                {
                    LogHelper.logger.Error($"{logTag} 发送失败：{failReason}", ex);
                }
                await output.WriteAsync("processmsg", "发送失败，可点红色按钮重试");
                SetSendStatus(add, addAi, true, failReason);
                // 客户端暂停时补落库规划状态，供刷新/继续执行
                if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested && !string.IsNullOrEmpty(abortSessionJson))
                {
                    try
                    {
                        await _aIChatPlanService.SaveAsync(add.AIChatsId, abortSessionJson, planCurrentMode ?? "execute", abortTodos ?? []);
                    }
                    catch (Exception planEx)
                    {
                        LogHelper.logger.Warn($"{logTag} 暂停轮规划状态落库失败（不影响暂停收尾）：", planEx);
                    }
                }
                // 已输出文本随失败记录落库
                if (!string.IsNullOrEmpty(partialReplyText))
                {
                    addAi.Content = CharLimits.ShrinkForDb(partialReplyText, CharLimits.AnswerContent);
                }
                addAi.DurationSeconds = Math.Round((DateTime.UtcNow - turnStart).TotalSeconds, 1);
                aIChatHistorysRp.Add(addAi);
                // 客户端中止时 token 已取消，不能用于写库
                await aIChatHistorysRp.SaveChangesAsync(CancellationToken.None);
                var failData = addAi.MapTo<AIChatHistorysDto>();
                failData.AIReasoningContent = reasoningLogBuffer;
                failData.AIToolsContent = toolsLogBuffer;
                failData.aIChatHistorysBindLogs = await _aIChatHistorysBindLogService.GetByIds(new List<long> { addAi.Id });
                return failData;
            }
            // 收割并下发推荐问题
            await HarvestRecommendQuestionsAsync(recommendTask, addAi, output);
            var logdata = await PersistCompletedReplyAsync(addAi, par.AIChatsId, aiapp.Id, par.Content, count, cancellationToken);
            var data = addAi.MapTo<AIChatHistorysDto>();
            data.AIReasoningContent = reasoningLogBuffer;
            data.AIToolsContent = toolsLogBuffer;
            data.aIChatHistorysBindLogs = logdata;
            return data;
        }

        /// <summary>重试场景：软删上次失败的问答，返回本次尝试轮次</summary>
        private async Task<int> DiscardRetriedTurnAsync(AIChatHistorysDto par, CancellationToken cancellationToken)
        {
            var retryCount = 0;
            if (par.RetryOfId != default)
            {
                var oldAsk = await aIChatHistorysRp.Query().FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId
                    && t.AIChatsId == par.AIChatsId && t.Id == par.RetryOfId && t.IsSend == true, cancellationToken);
                // 旧记录未落库时按普通发送处理
                if (oldAsk != default)
                {
                    // 提问之后的回复行一并软删
                    var oldAnswers = await aIChatHistorysRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId
                            && t.AIChatsId == par.AIChatsId && t.IsSend == false && t.CreateTime >= oldAsk.CreateTime).ToListAsync(cancellationToken);
                    oldAsk.IsDelete = true;
                    oldAsk.DeleteTime = DateTime.Now;
                    foreach (var oldAnswer in oldAnswers)
                    {
                        oldAnswer.IsDelete = true;
                        oldAnswer.DeleteTime = DateTime.Now;
                    }
                    retryCount = oldAsk.RetryCount + 1;
                    await aIChatHistorysRp.SaveChangesAsync(cancellationToken);
                }
            }
            return retryCount;
        }

        /// <summary>Auto 模式：按会话稳定解析主模型与备选模型</summary>
        private async Task<List<AIFallbackModel>> ResolveAutoModelAndFallbacksAsync(AIAppsDto aiapp, long aIChatsId)
        {
            var fallbackModels = new List<AIFallbackModel>();
            if (!AIAppsService.IsAutoChatModel(aiapp.ChatModelID))
            {
                return fallbackModels;
            }
            var allModels = await aIModelsService.GetNoPerALLList(1);
            if (allModels.Count == 0)
            {
                throw new UserFriendlyException("当前没有可用的聊天模型，请联系管理员配置模型。");
            }
            // 自选模型 Auto 只从选中的模型中解析
            allModels = AIAppsService.FilterAutoChatModels(allModels, aiapp.ChatModelID);
            var random = new Random(AIAppsService.StableSeed(aIChatsId.ToString()));
            allModels = allModels.OrderBy(_ => random.Next()).ToList();
            // 第一个模型作为主模型
            aiapp.ChatModelID = allModels[0].Id.ToString();
            return allModels.Skip(1).Select(m => new AIFallbackModel
            {
                AIUrl = m.EndPoint,
                AIKeySecret = m.ModelKey,
                AIDefaultModel = m.ModelName,
                MaxAskPromptSize = m.MaxAskPromptSize,
                AnswerTokens = m.AnswerTokens
            }).ToList();
        }

        /// <summary>联网搜索：结果写入绑定日志并追加到补充上下文</summary>
        private async Task AppendOnlineSearchContextAsync(AIChatHistorysDto par, TAIChatHistorys add, AIAppsDto aiapp, TAIChatHistorys addAi, AIModelsDto aIModels, IChatStreamOutput output, List<string> otherContents)
        {
            if (!par.IsOnlineSearch)
            {
                return;
            }
            await output.WriteAsync("processmsg", "正在联网搜索....");
            var http = new HttpClientFunction(aIAgentService, _serviceProvider);
            var webseoData = await http.GetSeoAsync(add.Content, aIModels.EndPoint, aIModels.ModelName, aIModels.ModelKey);
            await _aIChatHistorysBindLogService.AddEdit(new TAIChatHistorysBindLog() { AIChatHistorysId = addAi.Id, LogContent = webseoData, LogType = AIChatHistorysBindLogEnums.WebSeo });
            otherContents.Add(CharLimits.Truncate(webseoData, aiapp.ContentLengthLimit));
        }

        /// <summary>写回会话规划状态与待办（失败只记日志）</summary>
        private async Task TrySavePlanStateAsync(AIAgent? runAgent, AgentSession? runSession, long aIChatsId, string? currentMode, IReadOnlyList<TodoItem>? runTodos)
        {
            if (runAgent == null || runSession == null)
            {
                return;
            }
            try
            {
                var serializedSession = await runAgent.SerializeSessionAsync(runSession);
                await _aIChatPlanService.SaveAsync(aIChatsId, serializedSession.GetRawText(), currentMode, runTodos ?? []);
            }
            catch (Exception planEx)
            {
                LogHelper.logger.Warn($"[会话Id:{aIChatsId}] 会话规划状态落库失败（不影响本轮回答）：", planEx);
            }
        }

        /// <summary>收割并行发起的推荐问题：回答成功才下发并入库</summary>
        private async Task HarvestRecommendQuestionsAsync(Task<string?>? recommendTask, TAIChatHistorys addAi, IChatStreamOutput output)
        {
            if (recommendTask == null || addAi.SendStatus != AIChatHistorysSendStatusEnums.Success || string.IsNullOrWhiteSpace(addAi.Content))
            {
                return;
            }
            try
            {
                var questionsJson = await recommendTask;
                if (!string.IsNullOrEmpty(questionsJson))
                {
                    try
                    {
                        await _aIChatHistorysBindLogService.AddEdit(new TAIChatHistorysBindLog
                        {
                            AIChatHistorysId = addAi.Id,
                            LogType = AIChatHistorysBindLogEnums.RecommendQuestions,
                            LogContent = questionsJson,
                        });
                    }
                    catch (Exception ex)
                    {
                        LogHelper.logger.Info($"[会话Id:{addAi.AIChatsId}][提问记录Id:{addAi.Id}] 推荐问题入库失败（已忽略）:{ex.Message}");
                    }
                    await output.WriteAsync("recommendmsg", questionsJson);
                }
            }
            catch (Exception ex)
            {
                LogHelper.logger.Info($"[会话Id:{addAi.AIChatsId}][提问记录Id:{addAi.Id}] 推荐问题下发失败（已忽略）:{ex.Message}");
            }
        }

        /// <summary>回复完成落库：发布事件、保存回复并更新会话摘要</summary>
        private async Task<List<AIChatHistorysBindLogDto>> PersistCompletedReplyAsync(TAIChatHistorys addAi, long aIChatsId, long aIAppsId, string? firstAskContent, int chatMessageCount, CancellationToken cancellationToken)
        {
            var logdata = await _aIChatHistorysBindLogService.GetByIds(new List<long> { addAi.Id });
            // 发布 Token 记账事件
            if ((addAi.InputTokenCount ?? 0) + (addAi.OutputTokenCount ?? 0) > 0)
            {
                addAi.AddDomainEvent(new TAIChatHistorysCreatedEvent(addAi), EventBusEnums.Add);
            }
            // 发布消息压缩事件
            addAi.AddDomainEvent(new TAIChatReplyCompletedEvent(aIChatsId, aIAppsId), EventBusEnums.Add);
            aIChatHistorysRp.Add(addAi);
            await aIChatHistorysRp.SaveChangesAsync(cancellationToken);
            await aIChatsService.UpdateNameAndMsg(aIChatsId, chatMessageCount == 1 ? firstAskContent ?? "" : "", addAi.Content);
            return logdata;
        }

        /// <summary>提问落库时的默认失败原因</summary>
        private const string SendInterruptedReason = "发送中断：未收到模型回复，可点击重试";

        /// <summary>同步设置一轮问答（提问行 + 回复行）的发送状态</summary>
        private static void SetSendStatus(TAIChatHistorys add, TAIChatHistorys addAi, bool isFail, string? failReason)
        {
            var status = isFail ? AIChatHistorysSendStatusEnums.Fail : AIChatHistorysSendStatusEnums.Success;
            add.SendStatus = status;
            add.FailReason = failReason;
            addAi.SendStatus = status;
            addAi.FailReason = failReason;
        }

        /// <summary>组装失败原因：异常 + 模型 + 尝试次数</summary>
        private static string BuildFailReason(Exception ex, AISetting? aiSetting, int retryCount)
        {
            if (ex is OperationCanceledException)
            {
                return "发送已中止（客户端取消或请求超时）";
            }
            var detail = $"{ex.GetType().Name}: {ex.InnerException?.Message ?? ex.Message}";
            if (aiSetting != default)
            {
                detail += $"｜模型：{aiSetting.AIDefaultModel}｜本次尝试 {aiSetting.AttemptCount} 次";
            }
            if (retryCount > 0)
            {
                detail += $"｜已是第 {retryCount + 1} 次发送";
            }
            return CharLimits.Truncate(detail, CharLimits.FailReason, "...");
        }

        /// <summary>构建本轮发送给模型的消息（工具结果回传时替代用户消息）</summary>
        private static List<ChatMessage> BuildTurnMessages(AIChatHistorysDto par, ChatMessage userMessage, int contentLengthLimit)
        {
            if (par.ExternalMessages == null || par.ExternalMessages.Count == 0) return new List<ChatMessage> { userMessage };
            var messages = new List<ChatMessage>(par.ExternalMessages.Count);
            foreach (var item in par.ExternalMessages)
            {
                if (item == default || string.IsNullOrEmpty(item.ToolCallId)) continue;
                // 工具结果按内容上限截断
                var content = CharLimits.TruncateToolResult(item.Content, contentLengthLimit);
                messages.Add(new ChatMessage(ChatRole.Tool, new List<AIContent> { new FunctionResultContent(item.ToolCallId, content) }));
            }
            return messages.Count > 0 ? messages : new List<ChatMessage> { userMessage };
        }

        /// <summary>软删提前落库的提问（业务异常回滚用）</summary>
        private async Task DropEarlyMessages(TAIChatHistorys add)
        {
            try
            {
                add.IsDelete = true;
                add.DeleteTime = DateTime.Now;
                add.FailReason = null;
                await aIChatHistorysRp.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error($"[会话Id:{add.AIChatsId}][提问记录Id:{add.Id}] 回滚提前落库的聊天提问记录失败:", ex);
            }
        }

        /// <summary>文件处理结果：文档文本片段与多媒体附件</summary>
        private sealed record FileHandleResult(List<string> ExtractedTexts, List<AIContent> MediaContents, int MediaCount);

        /// <summary>处理上传文件：文档转文本、图片/音频转多模态内容</summary>
        private async Task<FileHandleResult> AIFileUrlsHandle(TAIChatHistorys add, AIAppsDto aiapp, TAIChatHistorys addAi, bool enableAudioInput, IChatStreamOutput output, CancellationToken ct)
        {
            var extractedTexts = new List<string>();
            var mediaContents = new List<AIContent>();
            if (string.IsNullOrWhiteSpace(add.ContentFileUrls))
            {
                return new FileHandleResult(extractedTexts, mediaContents, 0);
            }

            var fileUrls = add.ContentFileUrls.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var fileNames = !string.IsNullOrWhiteSpace(add.FileNames)
                ? add.FileNames.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : new string[fileUrls.Length];

            await output.WriteAsync("processmsg", $"正在处理 {fileUrls.Length} 个上传文件...");

            // 并发处理，单个失败转为 Error 不打断整批
            var tasks = new List<Task<ModalityContentResult>>(fileUrls.Length);
            for (int i = 0; i < fileUrls.Length; i++)
            {
                var url = fileUrls[i].Trim();
                var name = i < fileNames.Length ? fileNames[i].Trim() : null;
                tasks.Add(_modalityContentBuilder.BuildAsync(url, string.IsNullOrWhiteSpace(name) ? null : name, ct));
            }
            ModalityContentResult[] results;
            try
            {
                results = await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
                throw; // 客户端中止向上冒泡
            }

            var options = ModalityOptions.Current;
            var fileContents = new StringBuilder();
            var mediaCount = 0;
            var headerWritten = false;

            for (int i = 0; i < results.Length; i++)
            {
                var r = results[i];
                var originalUrl = fileUrls[i].Trim();
                var originalName = i < fileNames.Length && !string.IsNullOrWhiteSpace(fileNames[i])
                    ? fileNames[i].Trim()
                    : r.FileName;

                // 模型不支持音频时转文本提示
                if (r.Kind == ModalityKind.Audio && !enableAudioInput)
                {
                    EnsureHeader();
                    fileContents.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】\n(当前对话模型不支持音频输入，请管理员在模型配置上勾选 AudioUnderstanding 能力后重试)");
                    continue;
                }

                // 媒体附件（受数量上限约束）
                if (r.Content != null)
                {
                    if (mediaCount >= options.MaxMediaAttachmentsPerMessage)
                    {
                        EnsureHeader();
                        fileContents.AppendLine($"\n文件名：【{originalName}】\n(超出单条消息媒体附件上限 {options.MaxMediaAttachmentsPerMessage}，已忽略)");
                        continue;
                    }
                    mediaContents.Add(r.Content);
                    mediaCount++;
                    EnsureHeader();
                    fileContents.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】\n({r.Kind} 附件，已作为多模态内容直接送入模型)");
                    continue;
                }

                // 文档/错误拼进文本上下文，文档内嵌图片归集为媒体附件
                EnsureHeader();
                if (!string.IsNullOrEmpty(r.Error))
                {
                    fileContents.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】\n({r.Error})");
                }
                else
                {
                    if (r.Images is { Count: > 0 })
                    {
                        foreach (var docImage in r.Images)
                        {
                            if (mediaCount >= options.MaxMediaAttachmentsPerMessage) break;
                            mediaContents.Add(docImage);
                            mediaCount++;
                        }
                    }
                    if (!string.IsNullOrEmpty(r.ExtractedText))
                    {
                        fileContents.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】\n文件内容如下：");
                        fileContents.AppendLine(r.ExtractedText);
                    }
                    if (r.Images is { Count: > 0 })
                    {
                        fileContents.AppendLine($"(文档内提取 {r.Images.Count} 张图片，已作为多模态内容直接送入模型)");
                    }
                }
            }

            void EnsureHeader()
            {
                if (headerWritten) return;
                fileContents.AppendLine("\n" + SystemPrompt.UploadedFileContextHeader);
                headerWritten = true;
            }

            if (fileContents.Length > 0)
            {
                await _aIChatHistorysBindLogService.AddEdit(new TAIChatHistorysBindLog()
                {
                    AIChatHistorysId = addAi.Id,
                    LogContent = fileContents.ToString(),
                    LogType = AIChatHistorysBindLogEnums.FileContent
                });
                extractedTexts.Add(CharLimits.Truncate(fileContents.ToString(), aiapp.ContentLengthLimit));
            }
            return new FileHandleResult(extractedTexts, mediaContents, mediaCount);
        }

        /// <summary>删除聊天记录</summary>
        public async Task<bool> Delete(long id)
        {
            var like = await aIChatHistorysRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == id).FirstOrDefaultAsync();

            if (like != null)
            {
                like.IsDelete = true;
                like.DeleteTime = DateTime.Now;
                aIChatHistorysRp.SaveChangesWithSaveLog();
            }
            else
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            return true;
        }

        /// <summary>按提问 Token 预算裁剪补充上下文（RAG/文件/联网结果）</summary>
        private static List<string> TrimContentsByAskTokenBudget(List<string> contents, string systemPrompt, string userContent, int maxAskPromptSize, int answerTokens, int reserveTokens = 0)
        {
            reserveTokens = Math.Max(reserveTokens, 0);
            var result = new List<string>();
            if (contents == null || contents.Count == 0)
            {
                return result;
            }
            // 未配置提问 Token 上限时不裁剪
            if (maxAskPromptSize <= 0)
            {
                return contents;
            }
            // 原始差值预算，不足即截断
            var budget = TokenEstimator.ComputeAskBudget(maxAskPromptSize, answerTokens, systemPrompt) - TokenEstimator.EstimateTokens(userContent) - reserveTokens;
            foreach (var content in contents)
            {
                if (string.IsNullOrEmpty(content) || budget <= 0)
                {
                    continue;
                }
                var tokens = TokenEstimator.EstimateTokens(content);
                if (tokens <= budget)
                {
                    result.Add(content);
                    budget -= tokens;
                }
                else
                {
                    // 放不下时截断保留，后续内容不再纳入
                    result.Add(CharLimits.Truncate(content, TokenEstimator.ToCharCount(budget)));
                    break;
                }
            }
            return result;
        }
        /// <summary>匹配模型输出中的 JSON 数组</summary>
        private static readonly Regex RecommendJsonArrayRegex = new(@"\[[\s\S]*\]", RegexOptions.Compiled);

        /// <summary>把上一轮推荐问题拼成本轮上下文（供指代理解）</summary>
        private async Task<string?> BuildLastRecommendQuestionsContextAsync(long aiChatsId, DateTime currentAskTime, CancellationToken cancellationToken)
        {
            // 取本次提问之前最近一条回复
            var prevAnswer = await aIChatHistorysRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId
                    && t.AIChatsId == aiChatsId && t.IsSend == false && t.CreateTime < currentAskTime)
                .OrderByDescending(t => t.CreateTime)
                .FirstOrDefaultAsync(cancellationToken);
            if (prevAnswer == default) return null;
            var prevLogs = await _aIChatHistorysBindLogService.GetByIds(new List<long> { prevAnswer.Id }, cancellationToken);
            var raw = prevLogs.FirstOrDefault(t => t.LogType == (int)AIChatHistorysBindLogEnums.RecommendQuestions)?.LogContent;
            if (string.IsNullOrWhiteSpace(raw)) return null;
            List<string>? questions;
            try
            {
                questions = JsonSerializer.Deserialize<List<string>>(raw);
            }
            catch (JsonException)
            {
                return null; // 日志内容不是预期数组，当没有推荐处理
            }
            var valid = (questions ?? new List<string>()).Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => q.Trim()).ToList();
            if (valid.Count == 0) return null;
            var sb = new StringBuilder();
            sb.Append("【上一轮你给用户的推荐追问（按序号）】\n");
            for (var i = 0; i < valid.Count; i++)
            {
                sb.Append(i + 1).Append(". ").Append(valid[i]).Append('\n');
            }
            sb.Append("用户本轮可能用“第一个/第二个问题”“就用你推荐的那个”等指代上面某条；若是，请直接按对应原文理解并回答。这些推荐只是候选，不是用户已经问过的问题。");
            return sb.ToString();
        }

        /// <summary>生成推荐问题的元指令</summary>
        private static string BuildRecommendedQuestionsPrompt(string ask)
        {
            var sb = new StringBuilder();
            sb.Append("【系统任务：生成追问推荐，不要回答用户】\n")
              .Append("用户接下来会问下面这个问题。请结合已进行的对话，预测他问完之后最可能继续追问的 3 个问题。要求：\n")
              .Append("1. 每个问题不超过 30 字，是围绕该主题的延伸追问，彼此不重复；\n")
              .Append("2. 不要复述原问题，不要写成对回答的评价；\n")
              .Append("3. 只输出一个 JSON 字符串数组，不要任何解释、markdown 代码块或其他文字。\n\n")
              .Append("【用户问题】\n").Append(CharLimits.Truncate(ask, CharLimits.RecommendQuestionAsk)).Append("\n\n")
              .Append("示例输出：[\"问题一\", \"问题二\", \"问题三\"]");
            return sb.ToString();
        }

        /// <summary>用当前智能体生成推荐问题（独立 DI 作用域，异常内部消化）</summary>
        private async Task<string?> GenerateRecommendedQuestionsAsync(AIAppsDto aiapp, AIPromptsDto aIPrompts, AIModelsDto aIModels, string systemPrompt, AIChatHistorysDto par, string ask, CancellationToken cancellationToken)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(ask)) return null;
                using var scope = _serviceProvider.CreateScope();
                var appsService = scope.ServiceProvider.GetRequiredService<IAIAppsService>();
                var agentService = scope.ServiceProvider.GetRequiredService<IAIAgentService>();
                var recommendOptions = await appsService.GetOneShotAIAgentOptions(aiapp, aIPrompts, systemPrompt, par, cancellationToken);
                if (recommendOptions.ChatOptions != default)
                {
                    // 只约束输出为 JSON
                    recommendOptions.ChatOptions.ResponseFormat = ChatResponseFormat.Json;
                }
                var recommendSetting = new AISetting
                {
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    // 不走流式，避免混入回答气泡
                    IsStreame = false,
                    // 不开 HTTP 日志
                    IsHttpLog = false,
                    MaxRetries = 1,
                    // 超时 1 分钟
                    NetworkTimeout = 1,
                    IsAISkills = aiapp.IsSkill,
                    IsAITools = aiapp.IsAITools,
                    IsMcpTools = aiapp.IsMcp, 
                    IsMemory = aiapp.IsMemory,
                    IsKnowledgeBase = aiapp.KmsId.HasValue && aiapp.KmsId.Value > 0,
                };
                var result = await agentService.CreateOpenAIAgentAndSendMSG(recommendSetting, recommendOptions,
                    new ChatMessage(ChatRole.User, BuildRecommendedQuestionsPrompt(ask)), cancellationToken: cancellationToken);
                return ExtractRecommendedQuestionsJson(result.Item4);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Info($"[会话Id:{par.AIChatsId}] 生成推荐问题失败（已忽略）:{ex.Message}");
                return null;
            }
        }

        /// <summary>从模型输出中提取推荐问题 JSON 数组（去重最多 3 条）</summary>
        private static string? ExtractRecommendedQuestionsJson(string? text)
        {
            var match = RecommendJsonArrayRegex.Match(text ?? "");
            if (!match.Success) return null;
            var questions = (JsonSerializer.Deserialize<List<string>>(match.Value) ?? new List<string>())
                .Select(t => t?.Trim() ?? "")
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .Take(3)
                .ToList();
            return questions.Count == 0 ? null : JsonSerializer.Serialize(questions);
        }

    }
}
