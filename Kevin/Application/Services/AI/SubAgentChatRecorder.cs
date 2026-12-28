using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.TextLimits;
using kevin.Domain.Entities.AI;
using kevin.Domain.EventBus;
using kevin.Domain.Events;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Share.Enums;
using Kevin.log4Net;
using Kevin.SnowflakeId.Service;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;
using Web.Global.User;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 子智能体一次工具调用的展示信息（挂载子智能体工具时填充）
    /// </summary>
    internal sealed class SubAgentCallDescriptor
    {
        /// <summary>子智能体应用 Id（写入隐藏对话 AppId 与回复行 AuthorAppId，token 统计据此归属到子智能体维度）</summary>
        public long AppId { get; init; }
        /// <summary>子智能体名称</summary>
        public string AppName { get; init; } = "";
        /// <summary>子智能体本次使用的模型名称（用于记录与实际计费单价）</summary>
        public string ModelName { get; init; } = "";
        /// <summary>调用方（父）智能体名称，仅用于隐藏对话标题便于辨认</summary>
        public string? CallerAppName { get; init; }
    }

    /// <summary>
    /// 子智能体一次调用的记录句柄（开始落库成功后返回，结束时凭 Id 回填回复行）
    /// </summary>
    internal sealed class SubAgentCallRecord
    {
        public long ChatId { get; init; }
        public long AnswerRowId { get; init; }
    }

    /// <summary>
    /// 子智能体调用记录器：把每次子智能体经工具调用执行的输入输出与 token 用量写成一条独立记录。
    /// <para>
    /// 复用“隐藏对话”范式（同 AI 任务执行）：每次调用新建一条 <see cref="TAIChats"/>（IsHidden=true，不进入会话列表、
    /// 不污染主会话 UI 与消息上限计数）+ 提问行 + 回复行（<see cref="TAIChatHistorys"/>）；
    /// 回复行带 token 用量、模型名称、耗时、AuthorAppId/AuthorName，落库前发布 <see cref="TAIChatHistorysCreatedEvent"/>，
    /// 由既有处理器写入使用明细并累加当月额度，覆盖子智能体的 Token 记账。
    /// </para>
    /// <para>
    /// 落库必须使用独立 DI 作用域（独立 DbContext）：同一子智能体实例可能被主模型并行多次调用，
    /// 复用请求作用域的 DbContext 会并发冲突，也可能被请求内其他残留的待提交状态牵连。
    /// </para>
    /// </summary>
    internal sealed class SubAgentChatRecorder
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAIShareInfoService _aIShareInfoService;
        private readonly ICurrentUser _currentUser;

        public SubAgentChatRecorder(IServiceScopeFactory scopeFactory, IAIShareInfoService aIShareInfoService, ICurrentUser currentUser)
        {
            _scopeFactory = scopeFactory;
            _aIShareInfoService = aIShareInfoService;
            _currentUser = currentUser;
        }

        /// <summary>
        /// 解析本次调用的归属用户/租户：HTTP 请求用 CurrentUser；后台任务（无 HttpContext）回退
        /// <see cref="IAIShareInfoService"/> 注入的会话身份（与定时任务 RunTask 同一做法）
        /// </summary>
        private (long UserId, int TenantId) ResolveIdentity()
        {
            var userId = _currentUser?.UserId ?? 0;
            var tenantId = _currentUser?.TenantId ?? 0;
            if (userId <= 0 || tenantId <= 0)
            {
                var share = _aIShareInfoService?.GetData();
                if (share != null)
                {
                    if (userId <= 0) userId = share.UserId;
                    if (tenantId <= 0) tenantId = share.TenantId;
                }
            }
            return (userId, tenantId);
        }

        /// <summary>
        /// 调用开始：新建隐藏对话 + 提问行 + 回复行（先以失败态落库，避免调用中断后留下无结果的空记录）。
        /// 归属用户无法确定时跳过记录（UserId 为 0 会撞 TUser 外键，也无法记账）。失败只记日志，不影响子智能体执行。
        /// </summary>
        public async Task<SubAgentCallRecord?> BeginCallAsync(SubAgentCallDescriptor descriptor, string askContent, CancellationToken cancellationToken = default)
        {
            try
            {
                var (userId, tenantId) = ResolveIdentity();
                if (userId <= 0)
                {
                    LogHelper.logger.Warn($"子智能体调用记录跳过：无法确定归属用户（子智能体 {descriptor.AppId}:{descriptor.AppName}）");
                    return null;
                }
                using var scope = _scopeFactory.CreateScope();
                var chatsRp = scope.ServiceProvider.GetRequiredService<IAIChatsRp>();
                var historiesRp = scope.ServiceProvider.GetRequiredService<IAIChatHistorysRp>();
                var snowflakeIdService = scope.ServiceProvider.GetRequiredService<ISnowflakeIdService>();
                var now = DateTime.Now;
                var chat = BuildHiddenChat(snowflakeIdService, descriptor, userId, tenantId, now);
                var askRow = new TAIChatHistorys
                {
                    Id = snowflakeIdService.GetNextId(),
                    IsDelete = false,
                    CreateTime = now,
                    CreateUserId = userId,
                    TenantId = tenantId,
                    AIChatsId = chat.Id,
                    Content = CharLimits.ShrinkForDb(askContent, CharLimits.AskContent),
                    IsSend = true,
                    SendStatus = AIChatHistorysSendStatusEnums.Success
                };
                var answerRow = new TAIChatHistorys
                {
                    Id = snowflakeIdService.GetNextId(),
                    IsDelete = false,
                    CreateTime = now,
                    CreateUserId = userId,
                    TenantId = tenantId,
                    AIChatsId = chat.Id,
                    Content = "",
                    IsSend = false,
                    SendStatus = AIChatHistorysSendStatusEnums.Fail,
                    FailReason = "子智能体调用中断",
                    AuthorAppId = descriptor.AppId,
                    AuthorName = CharLimits.Truncate(descriptor.AppName, 200)
                };
                chatsRp.Add(chat);
                historiesRp.Add(askRow);
                historiesRp.Add(answerRow);
                await historiesRp.SaveChangesAsync(CancellationToken.None);
                return new SubAgentCallRecord { ChatId = chat.Id, AnswerRowId = answerRow.Id };
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error($"子智能体调用记录（开始）落库失败（已忽略）：子智能体 {descriptor.AppId}:{descriptor.AppName}，{ex.Message}", ex);
                return null;
            }
        }

        /// <summary>
        /// 调用结束：回填回复内容、token 用量、模型、耗时与发送状态，并发布 <see cref="TAIChatHistorysCreatedEvent"/> 完成额度记账。
        /// 回复行先建后改（实体状态为 Modified，事件按 Modified 发布）；开始落库未成功时退化为一次性写入完整记录（事件按 Add 发布）。
        /// 失败只记日志，不影响子智能体返回值/异常原样传播。
        /// </summary>
        public async Task CompleteCallAsync(SubAgentCallRecord? record, SubAgentCallDescriptor descriptor, string askContent, string? answerContent, TokenUsageAccumulator usage, DateTime runStart, Exception? error)
        {
            try
            {
                var tokens = usage.Snapshot();
                var durationSeconds = Math.Round((DateTime.UtcNow - runStart).TotalSeconds, 1);
                var answerText = CharLimits.ShrinkForDb(answerContent ?? "", CharLimits.AnswerContent);
                var failReason = error == null ? null : CharLimits.Truncate(BuildFailReason(error), CharLimits.FailReason);
                var sendStatus = error == null ? AIChatHistorysSendStatusEnums.Success : AIChatHistorysSendStatusEnums.Fail;

                using var scope = _scopeFactory.CreateScope();
                var chatsRp = scope.ServiceProvider.GetRequiredService<IAIChatsRp>();
                var historiesRp = scope.ServiceProvider.GetRequiredService<IAIChatHistorysRp>();
                var snowflakeIdService = scope.ServiceProvider.GetRequiredService<ISnowflakeIdService>();

                if (record == null)
                {
                    // 开始落库未成功（或跨进程兜底）：一次性写入完整记录，实体为 Added，事件按 Add 发布
                    var (userId, tenantId) = ResolveIdentity();
                    if (userId <= 0)
                    {
                        LogHelper.logger.Warn($"子智能体调用记录跳过：无法确定归属用户（子智能体 {descriptor.AppId}:{descriptor.AppName}）");
                        return;
                    }
                    var now = DateTime.Now;
                    var fullChat = BuildHiddenChat(snowflakeIdService, descriptor, userId, tenantId, now);
                    var fullAskRow = new TAIChatHistorys
                    {
                        Id = snowflakeIdService.GetNextId(),
                        IsDelete = false,
                        CreateTime = now,
                        CreateUserId = userId,
                        TenantId = tenantId,
                        AIChatsId = fullChat.Id,
                        Content = CharLimits.ShrinkForDb(askContent, CharLimits.AskContent),
                        IsSend = true,
                        SendStatus = AIChatHistorysSendStatusEnums.Success
                    };
                    var fullAnswerRow = new TAIChatHistorys
                    {
                        Id = snowflakeIdService.GetNextId(),
                        IsDelete = false,
                        CreateTime = now,
                        CreateUserId = userId,
                        TenantId = tenantId,
                        AIChatsId = fullChat.Id,
                        Content = answerText,
                        IsSend = false,
                        SendStatus = sendStatus,
                        FailReason = failReason,
                        ModelName = CharLimits.Truncate(descriptor.ModelName, 50),
                        DurationSeconds = durationSeconds,
                        InputTokenCount = tokens.InputTokenCount,
                        OutputTokenCount = tokens.OutputTokenCount,
                        TotalTokenCount = tokens.TotalTokenCount,
                        CachedInputTokenCount = tokens.CachedInputTokenCount,
                        ReasoningTokenCount = tokens.ReasoningTokenCount,
                        AuthorAppId = descriptor.AppId,
                        AuthorName = CharLimits.Truncate(descriptor.AppName, 200)
                    };
                    if ((fullAnswerRow.InputTokenCount ?? 0) + (fullAnswerRow.OutputTokenCount ?? 0) > 0)
                    {
                        fullAnswerRow.AddDomainEvent(new TAIChatHistorysCreatedEvent(fullAnswerRow), EventBusEnums.Add);
                    }
                    fullChat.LastMessage = CharLimits.Truncate(answerText, CharLimits.ChatPreview, "...");
                    chatsRp.Add(fullChat);
                    historiesRp.Add(fullAskRow);
                    historiesRp.Add(fullAnswerRow);
                    await historiesRp.SaveChangesAsync(CancellationToken.None);
                    return;
                }

                var answer = await historiesRp.Query(isTenant: false, isDataPer: false)
                    .FirstOrDefaultAsync(t => t.Id == record.AnswerRowId && t.IsDelete == false);
                if (answer == null)
                {
                    // 回复行已被清理：无法回填，直接放弃（避免无谓报错）
                    return;
                }
                answer.Content = answerText;
                answer.SendStatus = sendStatus;
                answer.FailReason = failReason;
                answer.ModelName = CharLimits.Truncate(descriptor.ModelName, 50);
                answer.DurationSeconds = durationSeconds;
                answer.InputTokenCount = tokens.InputTokenCount;
                answer.OutputTokenCount = tokens.OutputTokenCount;
                answer.TotalTokenCount = tokens.TotalTokenCount;
                answer.CachedInputTokenCount = tokens.CachedInputTokenCount;
                answer.ReasoningTokenCount = tokens.ReasoningTokenCount;
                answer.AuthorAppId = descriptor.AppId;
                answer.AuthorName = CharLimits.Truncate(descriptor.AppName, 200);
                // 回复行先建后改，此处 SaveChanges 时实体状态为 Modified，需按 Modified 事件发布
                if ((answer.InputTokenCount ?? 0) + (answer.OutputTokenCount ?? 0) > 0)
                {
                    answer.AddDomainEvent(new TAIChatHistorysCreatedEvent(answer), EventBusEnums.Modified);
                }
                var chat = await chatsRp.Query(isTenant: false, isDataPer: false)
                    .FirstOrDefaultAsync(t => t.Id == record.ChatId && t.IsDelete == false);
                if (chat != null)
                {
                    chat.LastMessage = CharLimits.Truncate(answerText, CharLimits.ChatPreview, "...");
                }
                await historiesRp.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error($"子智能体调用记录（结束）落库失败（已忽略）：子智能体 {descriptor.AppId}:{descriptor.AppName}，{ex.Message}", ex);
            }
        }

        /// <summary>
        /// 构造本次子智能体调用的隐藏对话（IsHidden=true 不进会话列表；AppId=子智能体，token 统计按智能体维度归属）
        /// </summary>
        private static TAIChats BuildHiddenChat(ISnowflakeIdService snowflakeIdService, SubAgentCallDescriptor descriptor, long userId, int tenantId, DateTime now)
        {
            var name = string.IsNullOrWhiteSpace(descriptor.CallerAppName)
                ? "[子智能体] " + descriptor.AppName
                : "[子智能体] " + descriptor.CallerAppName + " → " + descriptor.AppName;
            return new TAIChats
            {
                Id = snowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = now,
                CreateUserId = userId,
                TenantId = tenantId,
                UserId = userId,
                AppId = descriptor.AppId,
                Name = CharLimits.Truncate(name, CharLimits.ChatName),
                IsHidden = true
            };
        }

        private static string BuildFailReason(Exception ex)
        {
            return $"{ex.GetType().Name}: {ex.GetBaseException().Message}";
        }
    }

    /// <summary>
    /// 子智能体记录代理：在不改变工具元数据（AsAIFunction 仍按子智能体名称/描述暴露）的前提下，
    /// 拦截每次工具调用（RunAsync/RunStreamingAsync），前后记录隐藏对话与 TAIChatHistorys，
    /// 并用 AsyncLocal 作用域把本次模型调用的 token 用量限定到本次调用自己的累加器上。
    /// </summary>
    internal sealed class SubAgentChatRecordingAgent : DelegatingAIAgent
    {
        private readonly SubAgentChatRecorder _recorder;
        private readonly SubAgentCallDescriptor _descriptor;

        public SubAgentChatRecordingAgent(AIAgent innerAgent, SubAgentChatRecorder recorder, SubAgentCallDescriptor descriptor) : base(innerAgent)
        {
            _recorder = recorder;
            _descriptor = descriptor;
        }

        protected override async Task<AgentResponse> RunCoreAsync(IEnumerable<ChatMessage> messages, AgentSession? session = null, AgentRunOptions? options = null, CancellationToken cancellationToken = default)
        {
            var runStart = DateTime.UtcNow;
            var messageList = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();
            var askContent = ExtractAskText(messageList);
            var usage = new TokenUsageAccumulator();
            var record = await _recorder.BeginCallAsync(_descriptor, askContent, cancellationToken);
            using (TokenUsageCollector.BeginScope(usage))
            {
                try
                {
                    var response = await base.RunCoreAsync(messageList, session, options, cancellationToken);
                    await _recorder.CompleteCallAsync(record, _descriptor, askContent, response?.Text, usage, runStart, null);
                    return response!;
                }
                catch (Exception ex)
                {
                    await _recorder.CompleteCallAsync(record, _descriptor, askContent, null, usage, runStart, ex);
                    throw;
                }
            }
        }

        protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(IEnumerable<ChatMessage> messages, AgentSession? session = null, AgentRunOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var runStart = DateTime.UtcNow;
            var messageList = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();
            var askContent = ExtractAskText(messageList);
            var usage = new TokenUsageAccumulator();
            var record = await _recorder.BeginCallAsync(_descriptor, askContent, cancellationToken);
            var answerBuilder = new StringBuilder();
            Exception? failure = null;
            var usageScope = TokenUsageCollector.BeginScope(usage);
            try
            {
                await using var enumerator = base.RunCoreStreamingAsync(messageList, session, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
                while (true)
                {
                    bool hasNext;
                    try
                    {
                        hasNext = await enumerator.MoveNextAsync();
                    }
                    catch (Exception ex)
                    {
                        failure = ex;
                        break;
                    }
                    if (!hasNext) break;
                    var update = enumerator.Current;
                    if (!string.IsNullOrEmpty(update?.Text))
                    {
                        answerBuilder.Append(update.Text);
                    }
                    yield return update!;
                }
            }
            finally
            {
                usageScope.Dispose();
            }
            if (failure != null)
            {
                await _recorder.CompleteCallAsync(record, _descriptor, askContent, answerBuilder.ToString(), usage, runStart, failure);
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
            else
            {
                await _recorder.CompleteCallAsync(record, _descriptor, askContent, answerBuilder.ToString(), usage, runStart, null);
            }
        }

        /// <summary>
        /// 取出主模型下发给子智能体的任务文本（即本次调用的提问内容）
        /// </summary>
        private static string ExtractAskText(IEnumerable<ChatMessage> messages)
        {
            var parts = new List<string>();
            foreach (var message in messages)
            {
                var text = message?.Text;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    parts.Add(text);
                }
            }
            return string.Join("\n", parts);
        }
    }
}
