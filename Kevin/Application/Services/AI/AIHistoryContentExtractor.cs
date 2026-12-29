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

        /// <summary>还原所需的轻量消息字段：调用方只投影这些列，避免把整行消息实体（含其它大列）拉进内存</summary>
        public sealed record ExtractMessage(string? Role, string? MessageText, string? SerializedMessage);

        /// <summary>
        /// 从同一轮的存储消息中还原思考过程与工具调用日志。
        /// </summary>
        /// <param name="messages">该轮的存储消息（按时间、Id 升序）</param>
        public static TurnLog Extract(IEnumerable<TAIChatMessageStore> messages)
        {
            return Extract(messages.Select(m => new ExtractMessage(m.Role, m.MessageText, m.SerializedMessage)));
        }

        /// <summary>
        /// 从同一轮的轻量消息字段中还原思考过程与工具调用日志。
        /// </summary>
        /// <param name="messages">该轮的存储消息字段（按时间、Id 升序）</param>
        public static TurnLog Extract(IEnumerable<ExtractMessage> messages)
        {
            string? reasoning = null;
            string? tools = null;
            var inWarmupTurn = false;
            var reasoningCap = CharLimits.ReasoningLog;
            var toolsCap = CharLimits.ToolsLog;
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
                if (!IsLogSourceRole(role))
                {
                    continue;
                }
                // 两份日志均已达到上限后不再可能产出新内容，直接结束，避免无意义地反序列化后续消息
                if (IsLogFull(reasoning, reasoningCap) && IsLogFull(tools, toolsCap))
                {
                    break;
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
                            if (!IsLogFull(reasoning, reasoningCap))
                            {
                                reasoning = CharLimits.AppendWithCap(reasoning, reasoningContent.Text, reasoningCap);
                            }
                            break;
                        case FunctionCallContent funcCall:
                            if (!IsLogFull(tools, toolsCap))
                            {
                                var room = RemainingRoom(tools, toolsCap);
                                var err = funcCall.Exception != null ? "异常信息：" + funcCall.Exception.Message : "";
                                var args = funcCall.Arguments == null
                                    ? ""
                                    : string.Join(", ", funcCall.Arguments.Select(a => $"{a.Key}: {FormatValue(a.Value, room)}"));
                                // 参数拼接后可能超过剩余额度：先裁到剩余额度，避免把超大字符串再交给 AppendWithCap
                                if (args.Length > room) args = args.Substring(0, room);
                                var log = $"\n [工具调用] 名称：{funcCall.Name}，调用ID：{funcCall.CallId}，参数：（ {args}） {err}";
                                tools = CharLimits.AppendWithCap(tools, log, toolsCap);
                            }
                            break;
                        case FunctionResultContent funcResult:
                            if (!IsLogFull(tools, toolsCap))
                            {
                                var room = RemainingRoom(tools, toolsCap);
                                var errr = funcResult.Exception != null ? "异常信息：" + funcResult.Exception.Message : "";
                                // 结果文本按剩余额度截断后再拼接：日志上限只有几万字符，没必要把超大工具结果整段格式化
                                var resultText = FormatValue(funcResult.Result, room);
                                var log = $"\n [工具返回] 调用ID：{funcResult.CallId}，结果：{resultText} {errr} ";
                                tools = CharLimits.AppendWithCap(tools, log, toolsCap);
                            }
                            break;
                    }
                }
            }
            return new TurnLog(reasoning, tools);
        }

        private static bool IsLogSourceRole(string? role)
        {
            return string.Equals(role, ChatRole.Assistant.Value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, ChatRole.Tool.Value, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLogFull(string? current, int cap) => cap > 0 && (current?.Length ?? 0) >= cap;

        private static int RemainingRoom(string? current, int cap) => cap > 0 ? Math.Max(0, cap - (current?.Length ?? 0)) : int.MaxValue;

        /// <summary>
        /// 把反序列化后的载荷还原成展示文本：字符串直接取原文；对象/数组用关闭中文转义的选项重写一遍
        /// （JsonElement.GetRawText() 拿到的是库里的 \uXXXX 转义串，直接展示会把中文变成乱码串）。
        /// <para>
        /// 字符串先剥离截断提示词：存量历史里可能存了多份同段提示词，展示层不需要把它回显给用户，
        /// 正文尾部的“...(输出已截断，超过 N 上限)”后缀仍能看出内容不全。
        /// </para>
        /// </summary>
        private static string FormatValue(object? value, int maxChars = int.MaxValue)
        {
            if (value == null) return "";
            if (value is string s) return TruncateToRoom(CharLimits.StripContentLimitPrompt(s), maxChars);
            if (value is JsonElement element)
            {
                return element.ValueKind switch
                {
                    JsonValueKind.String => TruncateToRoom(CharLimits.StripContentLimitPrompt(element.GetString() ?? ""), maxChars),
                    JsonValueKind.Null or JsonValueKind.Undefined => "",
                    JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => TruncateToRoom(element.GetRawText(), maxChars),
                    _ => TruncateToRoom(JsonSerializer.Serialize(element, DisplayJsonOptions), maxChars),
                };
            }
            return TruncateToRoom(value.ToString() ?? "", maxChars);
        }

        private static string TruncateToRoom(string text, int maxChars)
        {
            if (maxChars <= 0) return "";
            return text.Length <= maxChars ? text : text.Substring(0, maxChars);
        }
    }
}
