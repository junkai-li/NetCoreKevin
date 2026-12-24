using kevin.Domain.Events;
using kevin.Domain.Interfaces.IServices.AI;
using Kevin.log4Net;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace kevin.Application.EventHandlers
{
    /// <summary>
    /// 智能体记忆保存事件处理器：把记忆向量异步同步到 Qdrant（失败静默降级，不影响数据库主流程）。
    /// <para>
    /// 领域事件由 DbContext 在落库前发布且框架未 await（fire-and-forget），
    /// 处理器必须使用独立的 DI 作用域解析 Qdrant 服务，不能复用发布方的请求作用域服务。
    /// </para>
    /// </summary>
    public class TAIAgentMemorySavedEventHandler : INotificationHandler<TAIAgentMemorySavedEvent>
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public TAIAgentMemorySavedEventHandler(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public async Task Handle(TAIAgentMemorySavedEvent notification, CancellationToken cancellationToken)
        {
            var memory = notification.Value;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var qdrant = scope.ServiceProvider.GetService<IAIQdrantAgentMemoryService>();
                if (qdrant?.IsAvailable != true)
                {
                    return;
                }
                await qdrant.UpsertMemoryVectorAsync(memory);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn($"[AIAgentMemory] Qdrant 向量同步失败（记忆Id：{memory.Id}），已降级到数据库模式: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 智能体记忆删除事件处理器：把已软删除的记忆向量从 Qdrant 移除（失败静默降级）。
    /// </summary>
    public class TAIAgentMemoryDeletedEventHandler : INotificationHandler<TAIAgentMemoryDeletedEvent>
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public TAIAgentMemoryDeletedEventHandler(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public async Task Handle(TAIAgentMemoryDeletedEvent notification, CancellationToken cancellationToken)
        {
            var memory = notification.Value;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var qdrant = scope.ServiceProvider.GetService<IAIQdrantAgentMemoryService>();
                if (qdrant?.IsAvailable != true)
                {
                    return;
                }
                await qdrant.DeleteMemoryVectorAsync(memory.Id, memory.TenantId, memory.AIAppsId, memory.UserId);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn($"[AIAgentMemory] Qdrant 向量删除失败（记忆Id：{memory.Id}），已降级到数据库模式: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 智能体记忆确认状态变更事件处理器：仅更新 Qdrant 向量 payload 中的确认状态字段（失败静默降级）。
    /// </summary>
    public class TAIAgentMemoryMetadataChangedEventHandler : INotificationHandler<TAIAgentMemoryMetadataChangedEvent>
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public TAIAgentMemoryMetadataChangedEventHandler(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public async Task Handle(TAIAgentMemoryMetadataChangedEvent notification, CancellationToken cancellationToken)
        {
            var memory = notification.Value;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var qdrant = scope.ServiceProvider.GetService<IAIQdrantAgentMemoryService>();
                if (qdrant?.IsAvailable != true)
                {
                    return;
                }
                await qdrant.UpdateMemoryMetadataAsync(memory);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn($"[AIAgentMemory] Qdrant 元数据同步失败（记忆Id：{memory.Id}），已降级到数据库模式: {ex.Message}");
            }
        }
    }
}
