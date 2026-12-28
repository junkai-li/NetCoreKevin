using Microsoft.Extensions.AI;

namespace kevin.AI.AgentFramework.Dto
{
    /// <summary>
    /// 单次子智能体调用的 token 用量累加器：该次运行期间每次模型请求（含子智能体自身工具循环的多轮请求）
    /// 返回的 usage 都累加到本实例，调用结束时由子智能体调用记录器写入 TAIChatHistorys 并发布记账事件。
    /// </summary>
    public sealed class TokenUsageAccumulator
    {
        private readonly object _lock = new();
        private long _inputTokenCount;
        private long _outputTokenCount;
        private long _totalTokenCount;
        private long _cachedInputTokenCount;
        private long _reasoningTokenCount;

        /// <summary>累加一次模型请求返回的用量；usage 为空时忽略</summary>
        public void Add(UsageDetails? usage)
        {
            if (usage == null) return;
            lock (_lock)
            {
                _inputTokenCount += usage.InputTokenCount ?? 0;
                _outputTokenCount += usage.OutputTokenCount ?? 0;
                _totalTokenCount += usage.TotalTokenCount ?? ((usage.InputTokenCount ?? 0) + (usage.OutputTokenCount ?? 0));
                _cachedInputTokenCount += usage.CachedInputTokenCount ?? 0;
                _reasoningTokenCount += usage.ReasoningTokenCount ?? 0;
            }
        }

        /// <summary>取当前累计快照（线程安全）</summary>
        public TokenConsumptionInfo Snapshot()
        {
            lock (_lock)
            {
                return new TokenConsumptionInfo
                {
                    InputTokenCount = _inputTokenCount,
                    OutputTokenCount = _outputTokenCount,
                    TotalTokenCount = _totalTokenCount,
                    CachedInputTokenCount = _cachedInputTokenCount,
                    ReasoningTokenCount = _reasoningTokenCount
                };
            }
        }
    }

    /// <summary>
    /// 当前异步调用链上的子智能体用量累加器（AsyncLocal 按次隔离）：
    /// 同一子智能体实例可能被主模型并行/多次调用，每次调用在 <see cref="BeginScope"/> 中挂入自己的累加器；
    /// 嵌套子智能体进入时压入自己的累加器、退出后自动恢复外层的累加器，用量始终记到各自的调用记录上。
    /// </summary>
    public static class TokenUsageCollector
    {
        private static readonly AsyncLocal<TokenUsageAccumulator?> _currentAccumulator = new();

        /// <summary>
        /// 模型调用用量上报入口（挂到 AISetting.TokenUsageCallback）：把 usage 累加到当前异步上下文的累加器，无作用域时忽略
        /// </summary>
        public static void Report(UsageDetails usage)
        {
            _currentAccumulator.Value?.Add(usage);
        }

        /// <summary>
        /// 开启本次调用的用量采集作用域：Dispose 时恢复进入前的累加器（嵌套调用互不干扰）
        /// </summary>
        public static IDisposable BeginScope(TokenUsageAccumulator accumulator)
        {
            var previous = _currentAccumulator.Value;
            _currentAccumulator.Value = accumulator;
            return new Scope(previous);
        }

        private sealed class Scope : IDisposable
        {
            private readonly TokenUsageAccumulator? _previous;

            public Scope(TokenUsageAccumulator? previous) => _previous = previous;

            public void Dispose() => _currentAccumulator.Value = _previous;
        }
    }
}
