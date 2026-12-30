using Microsoft.EntityFrameworkCore;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// AI 技能/工具调用日志（每次模型调用工具记录一行：操作人/智能体/对话/技能名称/响应耗时；
    /// 操作人与对话名称查询时关联，调用参数与结果不落库，可通过 AIChatHistorysId 查聊天记录）
    /// </summary>
    [Table("TAISkillCallLog")]
    [Description("AI 技能调用日志")]
    [Index(nameof(TenantId), nameof(CreateTime))]
    [Index(nameof(SkillName), nameof(SkillType))]
    public class TAISkillCallLog : CD
    {
        /// <summary>
        /// 操作人Id
        /// </summary>
        [Description("操作人Id")]
        public long UserId { get; set; }

        /// <summary>
        /// 智能体Id
        /// </summary>
        [Description("智能体Id")]
        public long? AppId { get; set; }

        /// <summary>
        /// 智能体名称快照
        /// </summary>
        [Description("智能体名称")]
        [MaxLength(200)]
        public string AppName { get; set; } = "";

        /// <summary>
        /// 对话Id
        /// </summary>
        [Description("对话Id")]
        public long AIChatsId { get; set; }

        /// <summary>
        /// 聊天记录Id（本轮回复对应的 TAIChatHistorys.Id）
        /// </summary>
        [Description("聊天记录Id")]
        public long? AIChatHistorysId { get; set; }

        /// <summary>
        /// 技能名称（Agent Skill 取 skillName 参数；普通工具取工具名）
        /// </summary>
        [Description("技能名称")]
        [MaxLength(200)]
        public string SkillName { get; set; } = "";

        /// <summary>
        /// 实际调用的工具名（如 load_skill / run_skill_script / SearchKnowledge_xxx）
        /// </summary>
        [Description("调用工具名")]
        [MaxLength(200)]
        public string ToolName { get; set; } = "";

        /// <summary>
        /// 技能类型：Skill / Tool / Mcp / Memory / Knowledge / ImageGen / Preference / Compaction / Plan
        /// </summary>
        [Description("技能类型")]
        [MaxLength(30)]
        public string SkillType { get; set; } = "Tool";

        /// <summary>
        /// 响应耗时（毫秒）
        /// </summary>
        [Description("响应耗时（毫秒）")]
        public double DurationMs { get; set; }

        /// <summary>
        /// 是否调用成功
        /// </summary>
        [Description("是否调用成功")]
        public bool IsSuccess { get; set; } = true;

        /// <summary>
        /// 失败原因（异常类型与消息）
        /// </summary>
        [Description("失败原因")]
        [MaxLength(500)]
        public string? ErrorMessage { get; set; }
    }
}
