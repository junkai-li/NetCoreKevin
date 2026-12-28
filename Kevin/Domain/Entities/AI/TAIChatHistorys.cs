using kevin.Domain.Share.Enums;
using Microsoft.EntityFrameworkCore;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// 聊天记录
    /// </summary>
    [Table("TAIChatHistorys")]
    [Description("AI聊天记录")]
    [Index(nameof(AIChatsId), nameof(IsSend), nameof(Id), Name = "IX_TAIChatHistorys_Chat_IsSend_Id")]
    [Index(nameof(ModelName))]
    public class TAIChatHistorys : CD_User
    {
        /// <summary>
        /// 对话id
        /// </summary>
        public long AIChatsId { get; set; }
        public virtual TAIChats? AIChats { get; set; }
        /// <summary>
        /// 消息内容
        /// </summary> 
        [Description("消息内容")]
        public String Content { get; set; } = "";

        /// <summary>
        /// 发送是true  接收是false
        /// </summary>
        [Description("发送是true  接收是false")]
        public Boolean IsSend { get; set; } = false;   
        /// <summary>
        /// 文件名
        /// </summary>
        [Description("文件名s,多个用,隔开")]
        public String? FileNames { get; set; }
        /// <summary>
        ///发送的文件urls
        /// </summary>
        [Description("发送的文件urls,多个用,隔开")]
        public String? ContentFileUrls { get; set; }

        /// <summary>
        /// 输入消耗的token数
        /// </summary>
        [Description("输入消耗的token数")]
        public long? InputTokenCount { get; set; }

        /// <summary>
        /// 输出消耗的token数
        /// </summary>
        [Description("输出消耗的token数")]
        public long? OutputTokenCount { get; set; }

        /// <summary>
        /// 总消耗的token数
        /// </summary>
        [Description("总消耗的token数")]
        public long? TotalTokenCount { get; set; }

        /// <summary>
        /// 缓存中读取的输入标记的数量 缓存的输入标记应计入<see cref="InputTokenCount"/>中。
        /// </summary>
        [Description("缓存中读取的输入标记的token数量")]
        public long? CachedInputTokenCount { get; set; }

        /// <summary>
        /// “推理”/“思考”标记的数量
        /// by the model.
        /// </summary>
        /// <remarks>
        /// 推理标记应计入<see cref="OutputTokenCount"/>中。
        /// </remarks>
        [Description("“推理”/“思考”token数量")]
        public long? ReasoningTokenCount { get; set; }

        /// <summary>
        /// 本轮回复实际使用的模型名称（含备用模型切换后的结果）
        /// </summary>
        [MaxLength(50)]
        [Description("本轮回复使用的模型名称")]
        public String? ModelName { get; set; }

        /// <summary>
        /// 本轮回复耗时（秒）
        /// </summary>
        [Description("耗时（秒）")]
        public double? DurationSeconds { get; set; }

        /// <summary>
        /// 发送状态：0.正常 1.失败(可重试) 2.重试中
        /// <para>
        /// 失败不再由模型层吞掉转成正文，而是显式落库，前端据此在提问气泡上给出重试入口
        /// </para>
        /// </summary>
        [Description("发送状态 0.正常 1.失败可重试 2.重试中")]
        public AIChatHistorysSendStatusEnums SendStatus { get; set; } = AIChatHistorysSendStatusEnums.Success;

        /// <summary>
        /// 失败原因（异常类型+消息，仅 <see cref="SendStatus"/> 非正常时有值）
        /// </summary>
        [Description("失败原因")]
        public String? FailReason { get; set; }

        /// <summary>
        /// 该提问已重试次数，用于前端提示“第几次重试仍失败”，并避免无限重试
        /// </summary>
        [Description("已重试次数")]
        public int RetryCount { get; set; }

        /// <summary>
        /// 发言智能体Id（群聊场景下 AI 回复对应的智能体，单智能体对话为空）
        /// </summary>
        [Description("发言智能体Id")]
        public long? AuthorAppId { get; set; }

        [ForeignKey("AuthorAppId")]
        public virtual TAIApps? AuthorApp { get; set; }

        /// <summary>
        /// 发言人名称（群聊场景下用于前端区分是哪位智能体在发言）
        /// </summary>
        [MaxLength(200)]
        [Description("发言人名称")]
        public String? AuthorName { get; set; }

        /// <summary>
        /// 群聊发言轮次：0=主持人开场规划，1..N=成员发言轮次，N+1=总结；单智能体对话为空
        /// </summary>
        [Description("群聊发言轮次")]
        public int? Round { get; set; }

        /// <summary>
        /// 是否群聊总结发言：后端查询总结内容的稳定标志（不依赖群聊 MaxRounds 配置推导），仅终结者总结落库时为 true
        /// </summary>
        [Description("是否群聊总结发言")]
        public bool IsGroupFinal { get; set; }
    }
}
