using kevin.Domain.Entities.AI;
using MediatR;

namespace kevin.Domain.Events
{
    /// <summary>
    /// 智能体记忆保存事件（新增/更新后发布，用于异步同步向量到 Qdrant）
    /// </summary>
    public record TAIAgentMemorySavedEvent(TAIAgentMemory Value) : INotification;
}
