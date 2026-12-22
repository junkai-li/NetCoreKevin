using kevin.Domain.Share.Dtos.Bases;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 智能体群聊成员
    /// </summary>
    public class AIGroupChatMembersDto : CUD_User_Dto
    {
        /// <summary>
        /// 所属群聊Id
        /// </summary>
        public long GroupChatId { get; set; }

        /// <summary>
        /// 参与的智能体Id
        /// </summary>
        [Required(ErrorMessage = "智能体不能为空")]
        public long AppId { get; set; }

        /// <summary>
        /// 智能体名称（列表展示用，不入库）
        /// </summary>
        public string? AppName { get; set; }

        /// <summary>
        /// 智能体图标（列表展示用，不入库）
        /// </summary>
        public string? AppIcon { get; set; }

        /// <summary>
        /// 发言优先级（升序：数值越小越先发言）
        /// </summary>
        [Description("发言优先级，数值越小越先发言")]
        public int Priority { get; set; } = 0;

        /// <summary>
        /// 是否终结者：最后汇总发言并终止群聊
        /// </summary>
        [Description("是否终结者")]
        public bool IsTerminator { get; set; } = false;

        /// <summary>
        /// 成员群聊角色提示词（可选）
        /// </summary>
        [MaxLength(2000)]
        public string? RolePrompt { get; set; }
    }
}
