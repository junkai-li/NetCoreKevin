using kevin.Domain.Entities.AI;
using MediatR;

namespace kevin.Domain.Events
{
    /// <summary>
    /// 智能体记忆确认状态变更事件（仅确认状态/最近确认时间变化时发布，用于异步更新 Qdrant 向量 payload，不重算 embedding）
    /// </summary>
    public record TAIAgentMemoryMetadataChangedEvent(TAIAgentMemory Value) : INotification;
}
