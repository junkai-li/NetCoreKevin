using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;

namespace kevin.AI.AgentFramework.Agent
{
    /// <summary>
    /// 模型调用用量上报装饰器：包在 OpenAI 客户端外层（工具调用循环之下），
    /// 每次模型请求（含子智能体自身工具循环的多轮请求）返回的 usage 都上报给回调，
    /// 由子智能体调用记录器累加到本次调用的 TAIChatHistorys 记录上。
    /// </summary>
    internal sealed class UsageReportingChatClient : DelegatingChatClient
    {
        private readonly Action<UsageDetails> _onUsage;

        public UsageReportingChatClient(IChatClient innerClient, Action<UsageDetails> onUsage) : base(innerClient)
        {
            _onUsage = onUsage;
        }

        public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var response = await base.GetResponseAsync(messages, options, cancellationToken);
            if (response.Usage != null)
            {
                _onUsage(response.Usage);
            }
            return response;
        }

        public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            // 部分兼容服务会在每个分片重复携带累计 usage，这里单次流只取最后一次上报，避免重复累加
            UsageDetails? lastUsage = null;
            await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
            {
                foreach (var content in update.Contents)
                {
                    if (content is UsageContent usage && usage.Details != null)
                    {
                        lastUsage = usage.Details;
                    }
                }
                yield return update;
            }
            if (lastUsage != null)
            {
                _onUsage(lastUsage);
            }
        }
    }
}
