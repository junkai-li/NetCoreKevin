using kevin.Domain.Entities.AI;
using MediatR;

namespace kevin.Domain.Events
{
    /// <summary>
    /// 智能体记忆删除事件（软删除后发布，用于异步删除 Qdrant 向量）
    /// </summary>
    public record TAIAgentMemoryDeletedEvent(TAIAgentMemory Value) : INotification;
}
