using kevin.Application.Services.AI;
using kevin.Domain.Entities.AI;
using kevin.Domain.Events;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using Kevin.log4Net;
using MediatR;
using Repository.Database;

namespace kevin.Application.EventHandlers
{
    /// <summary>
    /// 聊天回复完成事件处理器：异步压缩主智能体与绑定子智能体的会话消息历史。
    /// <para>
    /// 领域事件由 <see cref="KevinDbContext"/> 在落库前发布且框架未 await（fire-and-forget），
    /// 因此这里必须使用独立的 DbContext，不能复用请求作用域的 DbContext。
    /// 压缩失败只记日志，不影响聊天主流程。
    /// </para>
    /// </summary>
    public class TAIChatReplyCompletedEventHandler : INotificationHandler<TAIChatReplyCompletedEvent>
    {
        public async Task Handle(TAIChatReplyCompletedEvent notification, CancellationToken cancellationToken)
        {
            try
            {
                using var db = new KevinDbContext();
                var appEntity = await db.Set<TAIApps>()
                    .Where(t => t.IsDelete == false && t.Id == notification.AIAppsId)
                    .FirstOrDefaultAsync(CancellationToken.None);
                if (appEntity == default)
                {
                    return;
                }
                var aiapp = appEntity.MapTo<AIAppsDto>();
                var chatIdText = notification.AIChatsId.ToString();

                // 压缩主智能体聊天记录
                var aIModels = await ResolveChatModelAsync(db, aiapp, chatIdText);
                if (aIModels != default)
                {
                    await AIChatMessageStoreCompactionRunner.CompactAsync(aiapp, aIModels, chatIdText);
                }

                // 压缩绑定智能体聊天记录
                var bindIds = await db.Set<TAIAppsBindId>()
                    .Where(t => t.IsDelete == false && t.TAIAppsId == appEntity.Id)
                    .Select(t => t.BindId)
                    .ToListAsync(CancellationToken.None);
                var agentIds = bindIds
                    .Where(t => !string.IsNullOrEmpty(t) && t.Contains("agent_"))
                    .Select(t => t.Replace("agent_", ""))
                    .Distinct()
                    .ToList();
                foreach (var agentId in agentIds)
                {
                    await CompactBoundAgentAsync(db, notification.AIChatsId, agentId);
                }
            }
            catch (Exception ex)
            {
                // 压缩只是优化上下文占用，失败不能影响聊天主流程
                LogHelper.logger.Error("聊天消息历史异步压缩失败（已忽略）：" + ex.Message);
            }
        }

        /// <summary>
        /// 压缩单个绑定子智能体的会话历史（失败只记日志并跳过，不影响其他子智能体）
        /// </summary>
        private static async Task CompactBoundAgentAsync(KevinDbContext db, long aIChatsId, string agentId)
        {
            try
            {
                var agentAppId = agentId.ToTryInt64();
                if (agentAppId <= 0)
                {
                    return;
                }
                var agentEntity = await db.Set<TAIApps>()
                    .Where(t => t.IsDelete == false && t.Id == agentAppId)
                    .FirstOrDefaultAsync(CancellationToken.None);
                if (agentEntity == default)
                {
                    return;
                }
                var agentApp = agentEntity.MapTo<AIAppsDto>();
                var threadId = aIChatsId.ToString() + "_agent_" + agentApp.Id.ToString();
                var agentModel = await ResolveChatModelAsync(db, agentApp, threadId);
                if (agentModel == default)
                {
                    return;
                }
                await AIChatMessageStoreCompactionRunner.CompactAsync(agentApp, agentModel, threadId);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn($"绑定智能体 {agentId} 聊天消息历史异步压缩失败（已忽略）：{ex.Message}");
            }
        }

        /// <summary>
        /// 解析压缩使用的模型配置：auto 模式按 scopeId 稳定解析（与主对话同口径），否则按 ChatModelID 查库
        /// </summary>
        private static async Task<AIModelsDto?> ResolveChatModelAsync(KevinDbContext db, AIAppsDto aiapp, string scopeId)
        {
            if (AIAppsService.IsAutoChatModel(aiapp.ChatModelID))
            {
                var allModels = (await db.Set<TAIModels>()
                    .Where(t => t.IsDelete == false && t.AIModelType == AIModelType.Chat)
                    .OrderByDescending(t => t.CreateTime)
                    .ToListAsync(CancellationToken.None))
                    .MapToList<TAIModels, AIModelsDto>();
                if (allModels.Count == 0)
                {
                    return default;
                }
                // 自选模型 Auto（auto:模型ID列表）只从选中的模型范围内解析，与主对话保持同口径
                aiapp.ChatModelID = AIAppsService.ResolveAutoChatModelId(allModels, aiapp.ChatModelID, scopeId);
            }
            var modelId = aiapp.ChatModelID.ToTryInt64();
            if (modelId <= 0)
            {
                return default;
            }
            var model = await db.Set<TAIModels>()
                .Where(t => t.IsDelete == false && t.Id == modelId)
                .FirstOrDefaultAsync(CancellationToken.None);
            return model?.MapTo<AIModelsDto>();
        }
    }
}
