using Microsoft.EntityFrameworkCore;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// 专门用于存储AI聊天记录的表
    /// </summary>
    [Table("TAIChatMessageStore")]
    [Description("专门用于存储AI聊天记录的表")]
    [Index(nameof(Key))]
    [Index(nameof(ThreadId))]
    [Index(nameof(Role))]
    [Index(nameof(MessageId))]
    [Index(nameof(AIChatHistorysId))]
    public class TAIChatMessageStore : CUD
    {
        [MaxLength(200)]
        public string Key { get; set; }

        [MaxLength(150)]

        public string ThreadId { get; set; }

        [Description("消息时间stamp")]
        public DateTimeOffset? Timestamp { get; set; }

        /// <summary>
        /// 角色标识
        /// </summary>
        [MaxLength(50)]
        public string Role { get; set; }
        public string SerializedMessage { get; set; }
        /// <summary>
        /// 消息内容
        /// </summary>

        public string? MessageText { get; set; }
        /// <summary>
        /// 消息id
        /// </summary>
        [Description("消息id")]
        [MaxLength(100)]
        public string? MessageId { get; set; }

        /// <summary>
        /// 是否已压缩
        /// </summary>
        [Description("是否已压缩")]
        [DefaultValue(false)]
        public bool IsCompaction { get; set; } = false;

        /// <summary>
        /// 关联的聊天历史回复记录Id（老数据为空）
        /// </summary>
        [Description("关联的聊天历史回复记录Id")]
        public long? AIChatHistorysId { get; set; }
    }
}
