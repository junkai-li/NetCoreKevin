using MediatR;

namespace kevin.Domain.Events
{
    /// <summary>
    /// 聊天回复完成事件（回复记录入库时发布，用于异步压缩会话消息历史）
    /// </summary>
    public record TAIChatReplyCompletedEvent(long AIChatsId, long AIAppsId) : INotification;
}
