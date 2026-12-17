using Microsoft.Extensions.VectorData;

namespace kevin.AI.AgentFramework.Dto
{
    /// <summary>
    /// AI消息dto
    /// </summary>
    public class ChatHistoryItemDto
    {
        [VectorStoreKey]
        public string? Key { get; set; }
        [VectorStoreData]
        public string? ThreadId { get; set; }
        [VectorStoreData]
        public DateTimeOffset? Timestamp { get; set; }
        /// <summary>
        /// 整个消息json
        /// </summary>
        [VectorStoreData]
        public string? SerializedMessage { get; set; }
        [VectorStoreData]
        public string? MessageText { get; set; }

        /// <summary>
        /// 角色
        /// </summary>
        [VectorStoreData]
        public string Role { get; set; }

        public string? MessageId { get; set; }

        public DateTime? CreateTime { get; set; }

        /// <summary>
        /// 关联的聊天历史回复记录Id（老数据为空）
        /// </summary>
        public long? AIChatHistorysId { get; set; }
    }
}
