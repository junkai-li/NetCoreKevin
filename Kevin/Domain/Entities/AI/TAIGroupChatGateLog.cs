namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// 群聊协调决策日志（主持人开场规划模式判断 + 每轮门控决策，如“讨论已充分，主持人开始总结”），
    /// 供前端回看群聊过程时还原协调轨迹，不依赖实时事件流
    /// </summary>
    [Table("TAIGroupChatGateLog")]
    [Description("群聊协调决策日志")]
    public class TAIGroupChatGateLog : CUD_User
    {
        /// <summary>
        /// 群聊会话Id
        /// </summary>
        [Description("群聊会话Id")]
        public long AIChatsId { get; set; }

        [ForeignKey("AIChatsId")]
        public virtual TAIChats? AIChats { get; set; }

        /// <summary>
        /// 决策轮次：0=主持人开场规划，1..N=第 N 轮门控判断
        /// </summary>
        [DefaultValue(0)]
        [Description("决策轮次，0为开场规划，1..N为门控判断")]
        public int Round { get; set; } = 0;

        /// <summary>
        /// 决策结果：PLAN:solo/parallel/serial（开场模式）、FINALIZE（讨论充分收尾）、CONTINUE（接力继续）
        /// </summary>
        [MaxLength(100)]
        [Description("决策结果")]
        public String Decision { get; set; } = "";

        /// <summary>
        /// 被点名接力成员Id（CONTINUE 点名时才有值）
        /// </summary>
        [Description("被点名接力成员Id")]
        public long? NominatedAppId { get; set; }

        /// <summary>
        /// 被点名接力成员名称
        /// </summary>
        [MaxLength(200)]
        [Description("被点名接力成员名称")]
        public String? NominatedName { get; set; }

        /// <summary>
        /// 决策说明（如“讨论已充分，主持人开始总结”/“主持人点名XX继续接力”）
        /// </summary>
        [MaxLength(2000)]
        [Description("决策说明")]
        public String? Summary { get; set; }
    }
}
