using kevin.Domain.Share.Dtos.Bases;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 对话
    /// </summary>
    public class AIChatsDto : CUD_User_Dto
    {
        /// <summary>
        /// 主题--如果为空则取第一条记录当作聊天主题
        /// </summary>
        [MaxLength(500)]
        public string Name { get; set; }

        /// <summary>
        /// 聊天用户di
        /// </summary>
        [Description("聊天用户Id")]
        public long UserId { get; set; }
        public virtual string? User { get; set; }

        /// <summary>
        /// 应用ID
        /// </summary>
        [Description("应用ID")]
        [Required(ErrorMessage = "应用ID不能为空")]
        public long AppId { get; set; }
        public virtual string? App { get; set; }

        /// <summary>
        /// 是否隐藏
        /// </summary>
        public bool IsHidden { get; set; } = false;

        /// <summary>
        /// 群聊Id（智能体群聊会话关联：非空表示该会话由多智能体群聊驱动）
        /// </summary>
        public long? GroupChatId { get; set; }

        /// <summary>
        /// 群聊名称（列表展示用）
        /// </summary>
        public string? GroupChatName { get; set; }

        /// <summary>
        /// 最后一条聊天记录
        /// </summary>
        public String LastMessage { get; set; }

        /// <summary>
        /// 是否异步加载智能体：新建对话后在后台预热该智能体的技能/工具/MCP，避免第一次发消息时冷启动加载慢（仅作为入参，不落库）
        /// </summary>
        [Description("是否异步加载智能体")]
        public bool IsAsyncLoadAgent { get; set; } = true;

        /// <summary>
        /// 对话下的所有聊天记录
        /// </summary>
        public virtual List<AIChatHistorysDto>? AIChatHistorysList { get; set; }
    }
}
