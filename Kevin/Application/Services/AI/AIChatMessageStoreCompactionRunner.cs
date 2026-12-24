using kevin.AI.AgentFramework.Agent.KevinChatMessageStore;
using kevin.AI.AgentFramework.TokenEstimation;
using kevin.Domain.Entities.AI;
using kevin.Domain.Share.Dtos.AI;
using Kevin.SnowflakeId.Service;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using Repository.Database;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text;
using System.Text.Json;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 聊天消息历史压缩执行器：按“未压缩历史估算 Token 占可用提问预算的比例”触发，
    /// 从最旧的完整用户轮开始压缩，直到占比降到目标比例；最近 ConversationTurnsExceed 轮保底不压缩。
    /// <para>
    /// 原为 <see cref="AIChatHistorysService"/> 的私有方法，抽离后由
    /// <see cref="kevin.Application.EventHandlers.TAIChatReplyCompletedEventHandler"/> 在聊天回复完成事件中异步触发，
    /// 并为 <see cref="AIChatHistorysService.GetContextUsage"/> 提供统一口径的消息 Token 估算。
    /// </para>
    /// </summary>
    internal static class AIChatMessageStoreCompactionRunner
    {
        /// <summary>
        /// 异步消息压缩入口
        /// </summary>
        public static async Task CompactAsync(AIAppsDto aiapp, AIModelsDto aIModels, string thread_id, string? systemPrompt = null)
        {
            //获取是否自动压缩
            if (string.IsNullOrEmpty(thread_id) || !aiapp.IsAIMessageCompaction)
            {
                return;
            }
            // 可用提问预算：提问上限 − 回答预留 − 系统提示词，≤0 时统一兜底为提问上限的60%
            var askBudget = TokenEstimator.ResolveAskBudget(aIModels.MaxAskPromptSize, aIModels.AnswerTokens, systemPrompt);
            if (askBudget <= 0)
            {
                // 模型不限制提问长度，无需压缩
                return;
            }
            var triggerRatio = Math.Clamp(aiapp.CompactionTriggerRatio <= 0 ? 70 : aiapp.CompactionTriggerRatio, 10, 95);
            // 压缩目标：最高降到可用预算的50%，且至少比触发比例低10个百分点，避免目标高于触发导致空压缩
            var targetRatio = Math.Min(50, Math.Max(10, triggerRatio - 10));
            using var db = new KevinDbContext();
            //获取未压缩的记录（按时间升序，便于按完整用户轮分组）
            var msgData = await db.Set<TAIChatMessageStore>().Where(t => t.IsDelete == false && t.ThreadId == thread_id && t.IsCompaction == false).OrderBy(t => t.Timestamp).ToListAsync();
            if (msgData.Count == 0)
            {
                return;
            }
            // 按完整用户轮分组：遇到 user 开启新的一轮，开头的非 user 消息归入第一轮
            var turns = new List<List<TAIChatMessageStore>>();
            foreach (var item in msgData)
            {
                if (turns.Count == 0 || item.Role == ChatRole.User.Value)
                {
                    turns.Add(new List<TAIChatMessageStore>());
                }
                turns[^1].Add(item);
            }
            // 最近 N 轮保底：不参与压缩
            var keepTurns = Math.Max(1, aiapp.ConversationTurnsExceed);
            var compactableTurns = Math.Max(0, turns.Count - keepTurns);
            if (compactableTurns == 0)
            {
                return;
            }
            // 估算未压缩历史总量：与回放侧同一套估算，避免 JSON 转义把中文体积放大
            var turnTokens = turns.Select(turn => turn.Sum(t => EstimateStoredMessageTokens(t.SerializedMessage, aiapp.ContentLengthLimit))).ToList();
            var totalTokens = turnTokens.Sum();
            var triggerTokens = (long)askBudget * triggerRatio / 100;
            if (totalTokens <= triggerTokens)
            {
                return;
            }
            var targetTokens = (long)askBudget * targetRatio / 100;
            // 从最旧的轮开始选择要压缩的轮，直到总量降到目标比例
            var selectedTurns = new List<List<TAIChatMessageStore>>();
            var remainTokens = totalTokens;
            for (var i = 0; i < compactableTurns && remainTokens > targetTokens; i++)
            {
                selectedTurns.Add(turns[i]);
                remainTokens -= turnTokens[i];
            }
            // 每轮生成一条摘要；只标记成功进入压缩列表的轮，避免压缩失败时消息被隐藏却没有摘要
            var comDataDic = new Dictionary<string, List<string>>();
            var compactedTurns = new List<List<TAIChatMessageStore>>();
            foreach (var turn in selectedTurns)
            {
                var serialized = turn.Where(t => !string.IsNullOrEmpty(t.SerializedMessage)).Select(t => t.SerializedMessage!).ToList();
                if (serialized.Count == 0) continue;
                var key = turn.FirstOrDefault(t => t.Role == ChatRole.User.Value)?.Timestamp?.ToString() ?? turn[0].Id.ToString();
                comDataDic[key] = serialized;
                compactedTurns.Add(turn);
            }
            if (comDataDic.Count == 0)
            {
                return;
            }

            #region 压缩

            OpenAIClientOptions openAIClientOptions = new OpenAIClientOptions()
            {
                Endpoint = new Uri(aIModels.EndPoint),
                NetworkTimeout = TimeSpan.FromMinutes(10),// 设置网络超时时间为10分钟，适用于可能需要较长时间处理的请求
                RetryPolicy = new ClientRetryPolicy(maxRetries: 2)//重试次数和延迟
                {
                    // 可自定义延迟，默认指数退避
                }
            };
            // 当无 keySecret（本地模型无鉴权）时，尝试使用不带凭据的客户端；若构造失败则给出明确异常提示  
            var ai = new OpenAIClient(new ApiKeyCredential(string.IsNullOrWhiteSpace(aIModels.ModelKey) ? "local" : aIModels.ModelKey), openAIClientOptions);
            var aiAgent = ai.GetChatClient(aIModels.ModelName).AsIChatClient().AsAIAgent(new ChatClientAgentOptions
            {
                Name = " 你是一款专业的压缩消息记录工具。",
                Description = aiapp.AIMessageCompactionPrompt,
                ChatOptions = AIAppsService.BuildChatOptions(aiapp, aIModels, aiapp.AIMessageCompactionPrompt)
            });
            var snowflakeIdService = new SnowflakeIdService();
            var addList = new List<TAIChatMessageStoreCompaction>();
            foreach (var item in comDataDic)
            {
                if (item.Value.Count > 0)
                {
                    var content = new StringBuilder();
                    content.Append("内容如下：\n");
                    foreach (var itemValue in item.Value)
                    {
                        JsonElement msg = JsonSerializer.Deserialize<JsonElement>(itemValue);
                        string role = msg.GetProperty("Role").GetString() ?? "";
                        JsonElement contents = msg.GetProperty("Contents");
                        if (role.Contains("assistant"))
                        {
                            foreach (JsonElement itemmsg in contents.EnumerateArray())
                            {
                                string type = itemmsg.GetProperty("$type").GetRawText() ?? "";
                                if (type.Contains("reasoning"))
                                {
                                    //  content.AppendLine("思考过程:" + itemmsg.GetProperty("Text").GetRawText());
                                }
                                else if (type.Contains("text"))
                                {
                                    content.AppendLine("AI回复:" + itemmsg.GetProperty("Text").GetRawText());
                                }
                            }
                        }
                        else if (role.Contains("user"))
                        {
                            foreach (JsonElement itemmsg in contents.EnumerateArray())
                            {
                                content.AppendLine("用户提问:" + itemmsg.GetProperty("Text").GetRawText());
                            }
                        }
                        else if (role.Contains("tool"))   // ✅ 新增
                        {
                            foreach (JsonElement itemmsg in contents.EnumerateArray())
                            {
                                if (itemmsg.GetProperty("$type").GetString() == "functionResult")
                                {
                                    string result = itemmsg.GetProperty("Result").GetRawText() ?? "";
                                    string callId = itemmsg.GetProperty("CallId").GetRawText() ?? "";
                                    content.AppendLine($"工具执行结果：[{callId}] {result}");
                                }
                            }
                        }
                    }

                    var reslut = await aiAgent.RunAsync(content.ToString());
                    addList.Add(new TAIChatMessageStoreCompaction
                    {
                        Id = snowflakeIdService.GetNextId(),
                        IsDelete = false,
                        CreateTime = DateTime.Now,
                        TenantId = aiapp.TenantId,
                        ThreadId = thread_id,
                        CompactionMessageText = item.Value.SerializeToJson(),
                        CompactionResultMessageText = reslut.Text.ToString(),
                    });
                }
            }
            if (addList.Count > 0)
            {
                db.Set<TAIChatMessageStoreCompaction>().AddRange(addList);
                // 整轮标记：被压缩的 user/assistant/tool 消息全部排除出后续回放，摘要由压缩表提供；
                // 只在这里标记并保存，模型调用中途异常时不会落库，下轮会重试
                foreach (var turn in compactedTurns)
                {
                    foreach (var item in turn)
                    {
                        item.IsCompaction = true;
                        item.UpdateTime = DateTime.Now;
                    }
                }
                db.SaveChanges();
            }
            #endregion
        }

        /// <summary>
        /// 估算入库消息占用的Token（与回放侧同一套估算：反序列化后按内容类型计算，避免JSON转义把中文体积放大；统一口径见 TokenEstimator）
        /// </summary>
        public static int EstimateStoredMessageTokens(string? serializedMessage, int toolResultLengthLimit)
        {
            if (string.IsNullOrEmpty(serializedMessage)) return 0;
            try
            {
                var message = JsonSerializer.Deserialize<ChatMessage>(serializedMessage);
                if (message == null) return TokenEstimator.EstimateTokens(serializedMessage);
                return KevinChatMessageStore.EstimateMessageSize(message, toolResultLengthLimit);
            }
            catch
            {
                // 反序列化失败时仍按统一口径折算，不用串本身的长度（那是转义后的体积，会虚高）
                return TokenEstimator.EstimateTokens(serializedMessage);
            }
        }
    }
}
