using kevin.AI.AgentFramework.TextLimits;
using kevin.Domain.Entities.AI;
using Microsoft.Extensions.AI;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 从消息存储 TAIChatMessageStore 的序列化消息还原某一轮问答的思考过程与工具调用日志。
    /// <para>
    /// 输出文本与流式回调（AIAgentService 的 ToolStreameCallback / ReasoningStreameCallback）产生的日志格式完全一致，
    /// 前端 parseToolCalls 可直接解析；用于替代 TAIChatHistorys 上两份冗余落库的日志字段。
    /// </para>
    /// </summary>
    public static class AIHistoryContentExtractor
    {
        /// <summary>
        /// 异步加载智能体的预热提问前缀：预热与真实对话共用同一个 ThreadId，但不落 TAIChatHistorys，
        /// 还原时跳过该轮消息，避免把预热产生的工具调用算到第一次真实提问头上。
        /// </summary>
        private const string WarmupPromptPrefix = "系统初始化预热";

        /// <summary>
        /// 展示用序列化选项：必须关闭中文转义（默认编码器会把每个非 ASCII 字符写成 \uXXXX，直接展示会变成乱码串）
        /// </summary>
        private static readonly JsonSerializerOptions DisplayJsonOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = false,
        };

        /// <summary>一轮问答还原出的日志（无内容时为 null）</summary>
        public sealed record TurnLog(string? Reasoning, string? Tools);

        /// <summary>
        /// 从同一轮的存储消息中还原思考过程与工具调用日志。
        /// </summary>
        /// <param name="messages">该轮的存储消息（按时间、Id 升序）</param>
        public static TurnLog Extract(IEnumerable<TAIChatMessageStore> messages)
        {
            string? reasoning = null;
            string? tools = null;
            var inWarmupTurn = false;
            foreach (var item in messages)
            {
                var role = item.Role ?? "";
                if (string.Equals(role, ChatRole.User.Value, StringComparison.OrdinalIgnoreCase))
                {
                    inWarmupTurn = item.MessageText?.StartsWith(WarmupPromptPrefix, StringComparison.Ordinal) == true;
                    continue;
                }
                if (inWarmupTurn) continue;
                // 只有助手消息（思考内容/工具调用）和工具消息（工具结果）会产出这两份日志，user/system 不做反序列化
                if (!string.Equals(role, ChatRole.Assistant.Value, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(role, ChatRole.Tool.Value, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                ChatMessage? message;
                try
                {
                    message = JsonSerializer.Deserialize<ChatMessage>(item.SerializedMessage ?? "");
                }
                catch
                {
                    // 单条历史脏数据反序列化失败不影响其它消息还原
                    continue;
                }
                if (message?.Contents == null) continue;
                foreach (var content in message.Contents)
                {
                    switch (content)
                    {
                        case TextReasoningContent reasoningContent when !string.IsNullOrEmpty(reasoningContent.Text):
                            reasoning = CharLimits.AppendWithCap(reasoning, reasoningContent.Text, CharLimits.ReasoningLog);
                            break;
                        case FunctionCallContent funcCall:
                            {
                                var err = funcCall.Exception != null ? "异常信息：" + funcCall.Exception.Message : "";
                                var args = funcCall.Arguments == null
                                    ? ""
                                    : string.Join(", ", funcCall.Arguments.Select(a => $"{a.Key}: {FormatValue(a.Value)}"));
                                var log = $"\n [工具调用] 名称：{funcCall.Name}，调用ID：{funcCall.CallId}，参数：（ {args}） {err}";
                                tools = CharLimits.AppendWithCap(tools, log, CharLimits.ToolsLog);
                                break;
                            }
                        case FunctionResultContent funcResult:
                            {
                                var errr = funcResult.Exception != null ? "异常信息：" + funcResult.Exception.Message : "";
                                var log = $"\n [工具返回] 调用ID：{funcResult.CallId}，结果：{FormatValue(funcResult.Result)} {errr} ";
                                tools = CharLimits.AppendWithCap(tools, log, CharLimits.ToolsLog);
                                break;
                            }
                    }
                }
            }
            return new TurnLog(reasoning, tools);
        }

        /// <summary>
        /// 把反序列化后的载荷还原成展示文本：字符串直接取原文；对象/数组用关闭中文转义的选项重写一遍
        /// （JsonElement.GetRawText() 拿到的是库里的 \uXXXX 转义串，直接展示会把中文变成乱码串）。
        /// </summary>
        private static string FormatValue(object? value)
        {
            if (value == null) return "";
            if (value is string s) return s;
            if (value is JsonElement element)
            {
                return element.ValueKind switch
                {
                    JsonValueKind.String => element.GetString() ?? "",
                    JsonValueKind.Null or JsonValueKind.Undefined => "",
                    JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => element.GetRawText(),
                    _ => JsonSerializer.Serialize(element, DisplayJsonOptions),
                };
            }
            return value.ToString() ?? "";
        }
    }
}
