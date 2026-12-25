using kevin.Domain.Share.Dtos.Bases;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 智能体群聊
    /// </summary>
    public class AIGroupChatsDto : CUD_User_Dto
    {
        /// <summary>
        /// 群聊名称
        /// </summary>
        [MaxLength(200)]
        [Required(ErrorMessage = "群聊名称不能为空")]
        public string Name { get; set; } = "";

        /// <summary>
        /// 群聊描述
        /// </summary>
        [MaxLength(500)]
        public string? Describe { get; set; }

        /// <summary>
        /// 群聊图标（emoji 或图片地址）
        /// </summary>
        [MaxLength(500)]
        public string? Icon { get; set; }

        /// <summary>
        /// 最大发言轮数（协调循环兜底上限）
        /// </summary>
        [Description("最大发言轮数")]
        public int MaxRounds { get; set; } = 6;

        /// <summary>
        /// 是否系统预置（系统预置群聊不可删除）
        /// </summary>
        [Description("是否系统预置")]
        public bool IsSystem { get; set; } = false;

        /// <summary>
        /// 群聊成员（保存时整体提交，服务端按 GroupChatId 全量重建）
        /// </summary>
        public List<AIGroupChatMembersDto>? Members { get; set; }

        /// <summary>
        /// 关联的绑定ID（user_用户Id / role_角色Id）
        /// </summary>
        public List<string> BindIds { get; set; } = new List<string>();
    }
}
