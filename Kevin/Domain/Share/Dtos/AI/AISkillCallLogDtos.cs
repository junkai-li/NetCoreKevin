namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 技能调用日志查询参数（统计与明细共用）
    /// </summary>
    public class AISkillCallLogPagePar : dtoPagePar<string>
    {
        /// <summary>技能类型过滤（空=全部）</summary>
        public string? SkillType { get; set; }

        /// <summary>技能名称过滤（模糊匹配）</summary>
        public string? SkillName { get; set; }

        /// <summary>智能体Id过滤（0=全部）</summary>
        public long AppId { get; set; }

        /// <summary>操作人Id过滤（0=全部）</summary>
        public long UserId { get; set; }

        /// <summary>调用结果过滤：null=全部 true=成功 false=失败</summary>
        public bool? IsSuccess { get; set; }
    }

    /// <summary>
    /// 技能调用日志明细行
    /// </summary>
    public class AISkillCallLogDto
    {
        /// <summary>日志Id</summary>
        public long Id { get; set; }

        /// <summary>操作人Id</summary>
        public long UserId { get; set; }

        /// <summary>操作人名称</summary>
        public string UserName { get; set; } = "";

        /// <summary>智能体Id</summary>
        public long? AppId { get; set; }

        /// <summary>智能体名称</summary>
        public string AppName { get; set; } = "";

        /// <summary>对话Id</summary>
        public long AIChatsId { get; set; }

        /// <summary>对话名称</summary>
        public string? ChatName { get; set; }

        /// <summary>聊天记录Id</summary>
        public long? AIChatHistorysId { get; set; }

        /// <summary>技能名称</summary>
        public string SkillName { get; set; } = "";

        /// <summary>调用工具名</summary>
        public string ToolName { get; set; } = "";

        /// <summary>技能类型</summary>
        public string SkillType { get; set; } = "Tool";

        /// <summary>响应耗时（毫秒）</summary>
        public double DurationMs { get; set; }

        /// <summary>是否成功</summary>
        public bool IsSuccess { get; set; }

        /// <summary>失败原因</summary>
        public string? ErrorMessage { get; set; }

        /// <summary>调用时间</summary>
        public DateTime CreateTime { get; set; }
    }

    /// <summary>
    /// 技能调用日志详情（含关联聊天记录：提问 / AI 回复 / 本轮工具调用过程）
    /// </summary>
    public class AISkillCallLogDetailDto : AISkillCallLogDto
    {
        /// <summary>关联聊天记录：用户提问内容</summary>
        public string? AskContent { get; set; }

        /// <summary>关联聊天记录：提问时间</summary>
        public DateTime? AskTime { get; set; }

        /// <summary>关联聊天记录：AI 回复内容</summary>
        public string? AnswerContent { get; set; }

        /// <summary>关联聊天记录：该轮工具调用过程</summary>
        public string? ToolsContent { get; set; }
    }

    /// <summary>
    /// 技能调用统计（按技能聚合）
    /// </summary>
    public class AISkillCallStatDto
    {
        /// <summary>技能名称</summary>
        public string SkillName { get; set; } = "";

        /// <summary>技能类型</summary>
        public string SkillType { get; set; } = "Tool";

        /// <summary>调用次数</summary>
        public int CallCount { get; set; }

        /// <summary>成功次数</summary>
        public int SuccessCount { get; set; }

        /// <summary>失败次数</summary>
        public int FailCount { get; set; }

        /// <summary>累计响应耗时（毫秒）</summary>
        public double TotalDurationMs { get; set; }

        /// <summary>平均响应耗时（毫秒）</summary>
        public double AvgDurationMs { get; set; }

        /// <summary>最大响应耗时（毫秒）</summary>
        public double MaxDurationMs { get; set; }

        /// <summary>最后调用时间</summary>
        public DateTime? LastCallTime { get; set; }

        /// <summary>调用次数占比（0-100）</summary>
        public double Percent { get; set; }
    }

    /// <summary>
    /// 技能调用总览
    /// </summary>
    public class AISkillCallLogOverviewDto
    {
        /// <summary>累计调用次数</summary>
        public int TotalCallCount { get; set; }

        /// <summary>成功次数</summary>
        public int SuccessCount { get; set; }

        /// <summary>失败次数</summary>
        public int FailCount { get; set; }

        /// <summary>被调用技能种类数</summary>
        public int SkillKindCount { get; set; }

        /// <summary>累计响应耗时（毫秒）</summary>
        public double TotalDurationMs { get; set; }

        /// <summary>平均响应耗时（毫秒）</summary>
        public double AvgDurationMs { get; set; }
    }

    /// <summary>
    /// 技能调用统计汇总（总览 + 按技能聚合统计）
    /// </summary>
    public class AISkillCallLogSummaryDto
    {
        /// <summary>总览</summary>
        public AISkillCallLogOverviewDto Overview { get; set; } = new();

        /// <summary>按技能聚合统计（按调用次数降序）</summary>
        public List<AISkillCallStatDto> SkillStats { get; set; } = new();
    }
}
