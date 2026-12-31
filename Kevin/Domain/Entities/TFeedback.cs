using kevin.Domain.Share.Enums;
using Microsoft.EntityFrameworkCore;

namespace kevin.Domain.Entities
{
    /// <summary>
    /// 优化建议反馈表
    /// </summary>
    [Table("TFeedback")]
    [Description("优化建议反馈表")]
    [Index(nameof(TenantId), nameof(CreateUserId))]
    [Index(nameof(Status))]
    public class TFeedback : CUD_User
    {
        /// <summary>
        /// 反馈类别
        /// </summary>
        [Description("反馈类别")]
        public FeedbackCategory Category { get; set; }

        /// <summary>
        /// 标题
        /// </summary>
        [MaxLength(100)]
        [Description("标题")]
        public string Title { get; set; } = "";

        /// <summary>
        /// 内容
        /// </summary>
        [Description("内容")]
        public string Content { get; set; } = "";

        /// <summary>
        /// 处理状态
        /// </summary>
        [Description("处理状态")]
        public FeedbackStatus Status { get; set; }

        /// <summary>
        /// 管理员处理说明
        /// </summary>
        [MaxLength(1000)]
        [Description("管理员处理说明")]
        public string? HandleRemark { get; set; }

        /// <summary>
        /// 处理人Id
        /// </summary>
        [Description("处理人Id")]
        public long? HandleUserId { get; set; }

        /// <summary>
        /// 处理时间
        /// </summary>
        [Description("处理时间")]
        public DateTime? HandleTime { get; set; }
    }
}
