using Microsoft.EntityFrameworkCore;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// AI对话
    /// </summary>
    [Table("TAIChats")]
    [Description("AI对话记录")]
    [Index(nameof(IsHidden))]
    public class TAIChats : CUD_User
    {
        /// <summary>
        /// 主题
        /// </summary>
        [MaxLength(500)]
        public String? Name { get; set; }

        /// <summary>
        /// 最后一条聊天记录
        /// </summary>
        public String? LastMessage { get; set; }

        /// <summary>
        /// 是否隐藏
        /// </summary>
        [DefaultValue(false)]
        [Description("是否隐藏")]
        public bool IsHidden { get; set; } = false;

        /// <summary>
        /// 聊天用户di
        /// </summary>
        [Description("聊天用户Id")]
        public long UserId { get; set; }

        [ForeignKey("UserId")]
        public virtual TUser? User { get; set; }

        /// <summary>
        /// 应用ID（群聊会话为 null：由群聊驱动而非单智能体）
        /// </summary>
        [Description("应用ID")]
        public long? AppId { get; set; }

        [ForeignKey("AppId")]
        public virtual TAIApps? App { get; set; }

        /// <summary>
        /// 群聊Id（智能体群聊会话关联：非空表示该会话由多智能体群聊驱动）
        /// </summary>
        [Description("群聊Id")]
        public long? GroupChatId { get; set; }

        [ForeignKey("GroupChatId")]
        public virtual TAIGroupChats? GroupChat { get; set; }

        /// <summary>
        /// 对话下的所有聊天记录
        /// </summary>
        public virtual List<TAIChatHistorys>? TAIChatHistorys { get; set; }
    }
}
