namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// 智能体群聊成员（参与群聊的智能体及其协作角色）
    /// </summary>
    [Table("TAIGroupChatMembers")]
    [Description("智能体群聊成员")]
    public class TAIGroupChatMembers : CUD_User
    {
        /// <summary>
        /// 所属群聊Id
        /// </summary>
        [Description("所属群聊Id")]
        public long GroupChatId { get; set; }

        [ForeignKey("GroupChatId")]
        public virtual TAIGroupChats? GroupChat { get; set; }

        /// <summary>
        /// 参与的智能体Id
        /// </summary>
        [Description("参与的智能体Id")]
        public long AppId { get; set; }

        [ForeignKey("AppId")]
        public virtual TAIApps? App { get; set; }

        /// <summary>
        /// 发言优先级（升序：数值越小越先发言；同值按Id先后）
        /// </summary>
        [DefaultValue(0)]
        [Description("发言优先级，数值越小越先发言")]
        public int Priority { get; set; } = 0;

        /// <summary>
        /// 是否终结者：协调循环正常结束时由终结者最后汇总发言并终止群聊
        /// </summary>
        [DefaultValue(false)]
        [Description("是否终结者，最后汇总发言并终止群聊")]
        public bool IsTerminator { get; set; } = false;

        /// <summary>
        /// 成员在群聊中的角色提示词（可选：为空则沿用智能体自身系统提示词；
        /// 非空时以“你在本次群聊中的角色定位”方式追加注入该智能体）
        /// </summary>
        [MaxLength(2000)]
        [Description("成员群聊角色提示词")]
        public String? RolePrompt { get; set; }
    }
}
