using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.TextLimits;
using kevin.Cache.Service;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using Kevin.Web.Basics.Extensions;
using Kevin.log4Net;
using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.IO;
using System.Threading.Channels;
using Web.Global.Exceptions;
using Web.Global.User;

namespace Kevin.Web.Basics.Controllers.AI.OpenAI
{
    /// <summary>
    /// 官方 OpenAI 协议托管端点的网关智能体：
    /// 官方协议处理器把请求转成 ChatMessage 列表调用 <see cref="RunCoreAsync"/> / <see cref="RunCoreStreamingAsync"/>，
    /// 本类按请求里的 model 动态解析目标智能体，复用网页端同款处理管线（<see cref="IAIChatHistorysService.AddWithStreamOutput"/>）产出回答。
    /// <para>
    /// 官方协议无状态（客户端每次携带完整 messages），会话衔接沿用 Redis 映射 + 隐藏会话方案。
    /// 鉴权由端点过滤器换发内部 JWT，本类执行时 <see cref="ICurrentUser"/> 已是密钥绑定用户的身份。
    /// </para>
    /// </summary>
    public class KevinOpenAIHostingAgent : AIAgent
    {
        /// <summary>官方 MapOpenAIChatCompletions 要求 agent.Name 合法且非空；路径已显式指定，Name 仅作标识</summary>
        public override string? Name => "kevin-openai-gateway";

        protected override string? IdCore => "kevin-openai-gateway";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public KevinOpenAIHostingAgent(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        /// <summary>非流式：聚合管线的最终回复组装成完整响应返回给官方协议处理器</summary>
        protected override async Task<AgentResponse> RunCoreAsync(
            IEnumerable<ChatMessage> messages,
            AgentSession? session = null,
            AgentRunOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var par = await PrepareAsync(messages, cancellationToken);
                var output = new AggregateStreamOutput();
                var result = await GetAIChatHistorysService().AddWithStreamOutput(par, _ => output, cancellationToken);
                var content = result?.Content ?? "";
                if (string.IsNullOrWhiteSpace(content) && !string.IsNullOrWhiteSpace(result?.FailReason))
                {
                    // 失败路径没有可展示的正文：把失败原因作为回复内容返回，客户端至少能看到原因
                    return BuildResponse(result!.FailReason!);
                }
                var response = new AgentResponse(new ChatMessage(ChatRole.Assistant, content));
                if (result != null)
                {
                    response.Usage = new UsageDetails
                    {
                        InputTokenCount = result.InputTokenCount,
                        OutputTokenCount = result.OutputTokenCount,
                        TotalTokenCount = result.TotalTokenCount,
                    };
                }
                return response;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // 官方协议处理器不把执行异常翻译成 OpenAI 错误 JSON：把失败信息作为回复内容返回
                LogHelper.logger.Error("OpenAI协议端点处理异常:" + ex.Message, ex);
                return BuildResponse("服务内部异常：" + ex.Message);
            }
        }

        /// <summary>流式：管线分片经内存管道逐条产出 AgentResponseUpdate，由官方处理器翻译成 SSE chunk 帧</summary>
        protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
            IEnumerable<ChatMessage> messages,
            AgentSession? session = null,
            AgentRunOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            AIChatHistorysDto? prepared = null;
            string? prepareError = null;
            try
            {
                prepared = await PrepareAsync(messages, cancellationToken);
            }
            catch (Exception ex)
            {
                prepareError = "服务内部异常：" + ex.Message;
            }

            // yield 不能出现在 catch 块里：把异常信息转为普通流程分支再产出错误分片
            if (prepareError != null || prepared == null)
            {
                yield return new AgentResponseUpdate(ChatRole.Assistant, prepareError ?? "服务内部异常");
                yield break;
            }

            var channel = Channel.CreateBounded<AgentResponseUpdate>(new BoundedChannelOptions(2)
            {
                SingleReader = true,
                SingleWriter = true,
            });
            var pipelineTask = RunPipelineToChannelAsync(prepared, channel.Writer, cancellationToken);

            await foreach (var update in channel.Reader.ReadAllAsync(cancellationToken))
            {
                yield return update;
            }

            await pipelineTask;
        }

        /// <summary>把管线分片写入内存管道：完成/失败都由本任务收尾，保证读取端能收到结束信号</summary>
        private async Task RunPipelineToChannelAsync(AIChatHistorysDto par, ChannelWriter<AgentResponseUpdate> writer, CancellationToken cancellationToken)
        {
            try
            {
                var output = new StreamingOutput(writer);
                var result = await GetAIChatHistorysService().AddWithStreamOutput(par, _ => output, cancellationToken);
                var content = result?.Content ?? "";
                if (string.IsNullOrWhiteSpace(content) && !string.IsNullOrWhiteSpace(result?.FailReason))
                {
                    await writer.WriteAsync(new AgentResponseUpdate(ChatRole.Assistant, result!.FailReason!), cancellationToken);
                }
                writer.TryComplete();
            }
            catch (OperationCanceledException)
            {
                // 客户端主动断开：流已无意义，静默结束
                writer.TryComplete();
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("OpenAI协议端点流式处理异常:" + ex.Message, ex);
                try
                {
                    await writer.WriteAsync(new AgentResponseUpdate(ChatRole.Assistant, "服务内部异常：" + ex.Message), cancellationToken);
                }
                catch
                {
                    // 客户端已断开：错误分片送不到就算了
                }
                writer.TryComplete();
            }
        }

        /// <summary>
        /// 请求准备：提取本轮提问 → 智能体定位（model 字段）→ 会话衔接，产出与网页端同构的聊天入参。
        /// model 由端点映射的 RunOptionsFactory 写入请求作用域（HttpContext.Items）。
        /// </summary>
        private async Task<AIChatHistorysDto> PrepareAsync(IEnumerable<ChatMessage> messages, CancellationToken cancellationToken)
        {
            var http = _httpContextAccessor.HttpContext
                ?? throw new UserFriendlyException("OpenAI 协议端点需要在 HTTP 请求上下文中调用");
            var requestServices = http.RequestServices;
            var messageList = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();

            var model = http.Items[OpenAIHostingExtensions.ModelItemsKey] as string;
            if (string.IsNullOrWhiteSpace(model))
            {
                throw new UserFriendlyException("model 不能为空：请传智能体名称或 Id（可从 GET /v1/models 获取）");
            }

            // 最后一条 user 消息即本轮提问（历史由会话落库加载，官方处理器传入的完整 messages 只用于提取提问）
            var lastUser = messageList.LastOrDefault(t => t.Role == ChatRole.User);
            var text = lastUser == null ? "" : ExtractUserText(lastUser);
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new UserFriendlyException("messages 中未找到有效的 user 消息内容");
            }
            var firstUser = messageList.FirstOrDefault(t => t.Role == ChatRole.User);
            var firstUserText = firstUser == null ? "" : ExtractUserText(firstUser);

            // 智能体定位 + 当前身份可用性校验（密钥绑定用户的权限范围）
            var aIAppsService = requestServices.GetRequiredService<IAIAppsService>();
            var myApps = await aIAppsService.GetMyALLList();
            var app = ResolveAgent(myApps, model);
            if (app == null)
            {
                throw new UserFriendlyException($"模型 {model} 不存在或当前身份无权使用（可用列表见 GET /v1/models）");
            }

            // 会话衔接：命中已有会话则续聊，否则自动新建（API 会话对网页端隐藏）
            var aiChatsId = await ResolveOrCreateSessionAsync(requestServices, app, http, firstUserText);

            var par = new AIChatHistorysDto
            {
                AIChatsId = aiChatsId,
                Content = text,
                IsSend = true,
                IsRecommendQuestion = false,
            };

            // 图片附件（官方包已解析：data URI 图片为 DataContent、远程 URL 图片为 UriContent）转成管线附件参数，
            // 与网页端上传图片同路径：管线按类型下载/解码后作为多模态内容直接送模型
            CollectMediaAttachments(lastUser, par);

            // 官方解析好的 tools/tool_choice（RunOptionsFactory 写入）：声明的工具名作为本轮白名单，
            // 管线只保留智能体已配置工具中命中声明的部分并自行执行；tool_choice 映射为工具选择策略
            if (http.Items[OpenAIHostingExtensions.ToolNamesItemsKey] is List<string> toolNames)
            {
                par.ExternalTools = toolNames.Select(n => new AIExternalToolDto { Name = n }).ToList();
            }
            if (http.Items[OpenAIHostingExtensions.ToolModeItemsKey] is OpenAIHostingExtensions.ToolModeSetting toolMode)
            {
                par.ToolMode = toolMode.Mode;
                par.ToolModeFunctionName = toolMode.FunctionName;
            }

            return par;
        }

        /// <summary>取管线服务（网关是单例，服务按请求作用域解析）</summary>
        private IAIChatHistorysService GetAIChatHistorysService()
        {
            var requestServices = _httpContextAccessor.HttpContext?.RequestServices
                ?? throw new UserFriendlyException("OpenAI 协议端点需要在 HTTP 请求上下文中调用");
            return requestServices.GetRequiredService<IAIChatHistorysService>();
        }

        /// <summary>提取 ChatMessage 的文本（TextContent 拼接；图片等其他内容协议暂不支持，忽略）</summary>
        private static string ExtractUserText(ChatMessage message)
        {
            var text = message.Text ?? "";
            if (!string.IsNullOrWhiteSpace(text)) return text;
            // Text 只拼 TextContent：部分客户端以内容块数组传文本，逐个合并兜底
            var builder = new StringBuilder();
            foreach (var content in message.Contents)
            {
                if (content is TextContent textContent && !string.IsNullOrEmpty(textContent.Text))
                {
                    builder.Append(textContent.Text);
                }
            }
            return builder.ToString();
        }

        /// <summary>
        /// 提取 user 消息里的图片内容（DataContent 内嵌 / UriContent 远程 URL），填入管线附件参数；
        /// 只有图片内容被接受：官方包对 file/audio 内容块直接 400，到达不了这里
        /// </summary>
        private static void CollectMediaAttachments(ChatMessage? userMessage, AIChatHistorysDto par)
        {
            if (userMessage == null) return;
            var urls = new List<string>();
            var names = new List<string>();
            foreach (var content in userMessage.Contents)
            {
                switch (content)
                {
                    case DataContent dc when dc.HasTopLevelMediaType("image") && !string.IsNullOrWhiteSpace(dc.Uri):
                        urls.Add(dc.Uri);
                        names.Add("image.png");
                        break;
                    case UriContent uc when uc.Uri is { Scheme: "http" or "https" }:
                        urls.Add(uc.Uri.AbsoluteUri);
                        names.Add(GetFileNameFromUri(uc.Uri) ?? "image.png");
                        break;
                }
            }
            if (urls.Count == 0) return;
            par.ContentFileUrls = string.Join(",", urls);
            par.FileNames = string.Join(",", names);
        }

        /// <summary>从图片 URL 提取文件名（失败或为空返回 null，由调用方回退占位名）</summary>
        private static string? GetFileNameFromUri(Uri uri)
        {
            try
            {
                var name = Path.GetFileName(uri.LocalPath);
                return string.IsNullOrWhiteSpace(name) ? null : name;
            }
            catch
            {
                return null;
            }
        }

        #region 会话衔接

        /// <summary>
        /// 会话解析：按会话键查 Redis 映射 → 校验会话存在则续期复用；否则新建隐藏会话并写入映射。
        /// 请求头 X-Conversation-Id 优先，缺省时用首条 user 消息指纹（同一窗口恒定识别同一会话）。
        /// Redis 抖动只退化为"本轮新建会话"，不打断对话。
        /// </summary>
        private async Task<long> ResolveOrCreateSessionAsync(IServiceProvider requestServices, AIAppsDto app, HttpContext http, string firstUserText)
        {
            var cacheService = requestServices.GetRequiredService<ICacheService>();
            var aiChatsService = requestServices.GetRequiredService<IAIChatsService>();
            var currentUser = requestServices.GetRequiredService<ICurrentUser>();

            var headerConversationId = http.Request.Headers["X-Conversation-Id"].ToString();
            var conversationKeyRaw = !string.IsNullOrWhiteSpace(headerConversationId)
                ? "hdr:" + headerConversationId.Trim()
                : "fp:" + Sha256Hex(firstUserText);
            var cacheKey = $"openai_compatible:chat:{currentUser.UserId}:{app.Id}:{Sha256Hex(conversationKeyRaw)}";

            var cachedChatId = await TryGetSessionAsync(cacheService, cacheKey);
            if (cachedChatId > 0)
            {
                try
                {
                    // 校验会话仍存在且属于当前租户；失效（被删除/跨租户/Redis 脏数据）则删映射走新建
                    await aiChatsService.GetDetails(cachedChatId);
                    TouchSession(cacheService, cacheKey, cachedChatId);
                    return cachedChatId;
                }
                catch (Exception ex)
                {
                    LogHelper.logger.Info($"OpenAI协议端点会话映射已失效（chatId={cachedChatId}，按新会话处理）：{ex.Message}");
                    TryRemoveSession(cacheService, cacheKey);
                }
            }

            var created = await aiChatsService.Add(new AIChatsDto
            {
                AppId = app.Id,
                Name = BuildSessionName(firstUserText),
                IsHidden = OpenAICompatibleSetting.Current.AIChatIsHidden,
                // 新建后同请求内立刻发首条消息：不做后台预热，避免预热与首条消息并发重复加载 MCP/技能
                IsAsyncLoadAgent = false,
            });
            var chatId = created.AIChatsId;
            TouchSession(cacheService, cacheKey, chatId);
            return chatId;
        }

        private static async Task<long> TryGetSessionAsync(ICacheService cacheService, string cacheKey)
        {
            try
            {
                var cached = await cacheService.GetStringAsync(cacheKey);
                return long.TryParse(cached, out var chatId) ? chatId : 0;
            }
            catch (Exception ex)
            {
                LogHelper.logger.Info("OpenAI协议端点读取会话映射失败（按新会话处理）：" + ex.Message);
                return 0;
            }
        }

        /// <summary>写入/续期会话映射（滑动过期：每次命中都按配置时长重新计时）</summary>
        private static void TouchSession(ICacheService cacheService, string cacheKey, long chatId)
        {
            try
            {
                var ttl = TimeSpan.FromHours(Math.Max(1, OpenAICompatibleSetting.Current.SessionExpirationHours));
                cacheService.SetString(cacheKey, chatId.ToString(), ttl);
            }
            catch (Exception ex)
            {
                // 写映射失败只影响下次能否复用会话，不影响本轮对话
                LogHelper.logger.Info("OpenAI协议端点写入会话映射失败（不影响本轮对话）：" + ex.Message);
            }
        }

        private static void TryRemoveSession(ICacheService cacheService, string cacheKey)
        {
            try
            {
                cacheService.Remove(cacheKey);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Info("OpenAI协议端点删除会话映射失败：" + ex.Message);
            }
        }

        private static string BuildSessionName(string firstUserText)
        {
            var name = (firstUserText ?? "").Trim().ReplaceLineEndings(" ");
            if (string.IsNullOrEmpty(name)) return "API对话";
            return name.Length <= CharLimits.OpenAISessionName ? name : name.Substring(0, CharLimits.OpenAISessionName);
        }

        private static string Sha256Hex(string text)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? ""));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        #endregion

        /// <summary>智能体解析：model 默认即智能体名称；兼容智能体 Id 与 agent-{id} 历史写法（名称先区分大小写、再忽略大小写）</summary>
        private static AIAppsDto? ResolveAgent(List<AIAppsDto> myApps, string model)
        {
            var name = model.Trim();
            var byName = myApps.FirstOrDefault(t => string.Equals(t.Name?.Trim(), name, StringComparison.Ordinal))
                ?? myApps.FirstOrDefault(t => string.Equals(t.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (byName != null) return byName;
            var idText = name.StartsWith("agent-", StringComparison.OrdinalIgnoreCase) ? name.Substring("agent-".Length) : name;
            if (long.TryParse(idText, out var agentId))
            {
                return myApps.FirstOrDefault(t => t.Id == agentId);
            }
            return null;
        }

        private static AgentResponse BuildResponse(string content)
            => new(new ChatMessage(ChatRole.Assistant, content ?? ""));

        /// <summary>流式适配器：aimsg（正文分片）经内存管道产出；思考/工具过程等内部通道不进入 OpenAI 协议输出</summary>
        private sealed class StreamingOutput : IChatStreamOutput
        {
            private readonly ChannelWriter<AgentResponseUpdate> _writer;

            public StreamingOutput(ChannelWriter<AgentResponseUpdate> writer)
            {
                _writer = writer;
            }

            public async Task WriteAsync(string channel, string message)
            {
                if (string.IsNullOrEmpty(message)) return;
                if (channel == "aimsg")
                {
                    await _writer.WriteAsync(new AgentResponseUpdate(ChatRole.Assistant, message));
                }
            }
        }

        /// <summary>非流式聚合收集器：忽略全部分片，最终回复从管线落库结果取</summary>
        private sealed class AggregateStreamOutput : IChatStreamOutput
        {
            public Task WriteAsync(string channel, string message) => Task.CompletedTask;
        }

        #region 会话序列化（官方 ChatCompletions 协议无状态，不支持会话序列化）

        protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException("官方 ChatCompletions 协议无状态，不支持会话创建");

        protected override ValueTask<JsonElement> SerializeSessionCoreAsync(AgentSession session, JsonSerializerOptions? jsonSerializerOptions = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("官方 ChatCompletions 协议无状态，不支持会话序列化");

        protected override ValueTask<AgentSession> DeserializeSessionCoreAsync(JsonElement serializedState, JsonSerializerOptions? jsonSerializerOptions = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("官方 ChatCompletions 协议无状态，不支持会话反序列化");

        #endregion
    }
}
