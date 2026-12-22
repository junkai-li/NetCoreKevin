namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// 智能体群聊配置
    /// </summary>
    [Table("TAIGroupChats")]
    [Description("智能体群聊配置")]
    public class TAIGroupChats : CUD_User
    {
        /// <summary>
        /// 群聊名称
        /// </summary>
        [MaxLength(200)]
        [Description("群聊名称")]
        public String Name { get; set; } = "";

        /// <summary>
        /// 群聊描述
        /// </summary>
        [MaxLength(500)]
        [Description("群聊描述")]
        public String? Describe { get; set; }

        /// <summary>
        /// 群聊图标（emoji 或图片地址）
        /// </summary>
        [MaxLength(500)]
        [Description("群聊图标")]
        public String? Icon { get; set; }

        /// <summary>
        /// 最大发言轮数（协调循环兜底上限，超出后强制由终结者收尾）
        /// </summary>
        [DefaultValue(6)]
        [Description("最大发言轮数")]
        public int MaxRounds { get; set; } = 6;

        /// <summary>
        /// 是否系统预置（系统预置群聊不可删除，避免误删内置协作方案）
        /// </summary>
        [DefaultValue(false)]
        [Description("是否系统预置")]
        public bool IsSystem { get; set; } = false;

        /// <summary>
        /// 群聊成员（按优先级排序发言）
        /// </summary>
        public virtual List<TAIGroupChatMembers>? Members { get; set; }
    }
}
