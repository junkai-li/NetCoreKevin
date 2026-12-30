namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// Token 消耗概览（个人页与平台管理页共用，统计口径随接口范围而定）
    /// </summary>
    public class AITokenUsageOverviewDto
    {
        /// <summary>今日消耗 Token</summary>
        public long TodayTokens { get; set; }

        /// <summary>近 7 天消耗 Token</summary>
        public long WeekTokens { get; set; }

        /// <summary>近 30 天消耗 Token</summary>
        public long MonthTokens { get; set; }

        /// <summary>近 1 年消耗 Token</summary>
        public long YearTokens { get; set; }

        /// <summary>累计消耗 Token</summary>
        public long TotalTokens { get; set; }

        /// <summary>今日调用次数</summary>
        public int TodayCount { get; set; }

        /// <summary>近 7 天调用次数</summary>
        public int WeekCount { get; set; }

        /// <summary>近 30 天调用次数</summary>
        public int MonthCount { get; set; }

        /// <summary>近 1 年调用次数</summary>
        public int YearCount { get; set; }

        /// <summary>累计调用次数</summary>
        public int TotalCount { get; set; }

        /// <summary>近 30 天活跃用户数（按会话归属用户去重）</summary>
        public int MonthActiveUsers { get; set; }
    }

    /// <summary>
    /// Token 消耗趋势点（按天：yyyy-MM-dd；按年视图按月：yyyy-MM）
    /// </summary>
    public class AITokenUsageTrendPointDto
    {
        /// <summary>日期/月份</summary>
        public string Date { get; set; } = "";

        /// <summary>合计消耗 Token</summary>
        public long Tokens { get; set; }

        /// <summary>输入消耗 Token</summary>
        public long InputTokens { get; set; }

        /// <summary>输出消耗 Token</summary>
        public long OutputTokens { get; set; }

        /// <summary>缓存命中的输入 Token</summary>
        public long CachedInputTokens { get; set; }

        /// <summary>缓存命中率（0-100）</summary>
        public double CacheHitRate { get; set; }

        /// <summary>预估费用（元）</summary>
        public decimal EstimatedCost { get; set; }

        /// <summary>调用次数</summary>
        public int Count { get; set; }
    }

    /// <summary>
    /// 智能体维度 Token 消耗统计（饼图/排行）
    /// </summary>
    public class AITokenAppStatDto
    {
        /// <summary>智能体Id（群聊成员发言取发言智能体，单聊取会话智能体）</summary>
        public long? AppId { get; set; }

        /// <summary>智能体名称</summary>
        public string AppName { get; set; } = "未知智能体";

        /// <summary>智能体图标</summary>
        public string? AppIcon { get; set; }

        /// <summary>调用次数</summary>
        public int CallCount { get; set; }

        /// <summary>输入消耗 Token</summary>
        public long InputTokens { get; set; }

        /// <summary>输出消耗 Token</summary>
        public long OutputTokens { get; set; }

        /// <summary>缓存命中的输入 Token</summary>
        public long CachedInputTokens { get; set; }

        /// <summary>缓存命中率（0-100）</summary>
        public double CacheHitRate { get; set; }

        /// <summary>预估费用（元）</summary>
        public decimal EstimatedCost { get; set; }

        /// <summary>合计消耗 Token</summary>
        public long TotalTokens { get; set; }

        /// <summary>占所选范围总消耗的百分比（0-100）</summary>
        public double Percent { get; set; }
    }

    /// <summary>
    /// 模型维度 Token 消耗统计（按聊天记录实际使用的模型聚合）
    /// </summary>
    public class AITokenModelStatDto
    {
        /// <summary>模型名称</summary>
        public string ModelName { get; set; } = "未知模型";

        /// <summary>调用次数</summary>
        public int CallCount { get; set; }

        /// <summary>输入消耗 Token</summary>
        public long InputTokens { get; set; }

        /// <summary>输出消耗 Token</summary>
        public long OutputTokens { get; set; }

        /// <summary>缓存命中的输入 Token</summary>
        public long CachedInputTokens { get; set; }

        /// <summary>缓存命中率（0-100）</summary>
        public double CacheHitRate { get; set; }

        /// <summary>合计消耗 Token</summary>
        public long TotalTokens { get; set; }

        /// <summary>预估费用（元）</summary>
        public decimal EstimatedCost { get; set; }

        /// <summary>是否已配置模型单价（未配置单价时预估费用为 0）</summary>
        public bool HasPricing { get; set; }

        /// <summary>输入 Token 单价（元/百万 Token）</summary>
        public decimal InputPricePerMillion { get; set; }

        /// <summary>输出 Token 单价（元/百万 Token）</summary>
        public decimal OutputPricePerMillion { get; set; }

        /// <summary>缓存命中输入 Token 单价（元/百万 Token）</summary>
        public decimal CachedInputPricePerMillion { get; set; }

        /// <summary>占所选范围总消耗的百分比（0-100）</summary>
        public double Percent { get; set; }
    }

    /// <summary>
    /// 所选统计范围的输入输出/缓存/预估费用汇总
    /// </summary>
    public class AITokenUsageRangeStatsDto
    {
        /// <summary>调用次数</summary>
        public int CallCount { get; set; }

        /// <summary>合计消耗 Token</summary>
        public long TotalTokens { get; set; }

        /// <summary>输入消耗 Token</summary>
        public long InputTokens { get; set; }

        /// <summary>输出消耗 Token</summary>
        public long OutputTokens { get; set; }

        /// <summary>缓存命中的输入 Token</summary>
        public long CachedInputTokens { get; set; }

        /// <summary>缓存命中率（0-100）</summary>
        public double CacheHitRate { get; set; }

        /// <summary>预估费用（元）</summary>
        public decimal EstimatedCost { get; set; }

        /// <summary>范围内是否包含已配置单价的模型</summary>
        public bool HasPricing { get; set; }
    }

    /// <summary>
    /// Token 消耗统计汇总（概览 + 范围统计 + 趋势 + 智能体/模型维度）
    /// </summary>
    public class AITokenUsageSummaryDto
    {
        /// <summary>统计范围：week / month / year</summary>
        public string Range { get; set; } = "week";

        /// <summary>概览</summary>
        public AITokenUsageOverviewDto Overview { get; set; } = new();

        /// <summary>所选范围的输入输出/缓存/费用汇总</summary>
        public AITokenUsageRangeStatsDto RangeStats { get; set; } = new();

        /// <summary>趋势（按天/按月，缺失日期补零）</summary>
        public List<AITokenUsageTrendPointDto> Trend { get; set; } = new();

        /// <summary>智能体维度消耗统计（按消耗降序）</summary>
        public List<AITokenAppStatDto> AppStats { get; set; } = new();

        /// <summary>模型维度消耗统计（按消耗降序）</summary>
        public List<AITokenModelStatDto> ModelStats { get; set; } = new();
    }

    /// <summary>
    /// Token 消耗明细行
    /// </summary>
    public class AITokenUsageDto
    {
        /// <summary>明细Id（TAIUserTokenUsage.Id）</summary>
        public long Id { get; set; }

        /// <summary>聊天历史记录Id（回复记录）</summary>
        public long AIChatHistorysId { get; set; }

        /// <summary>会话Id</summary>
        public long AIChatsId { get; set; }

        /// <summary>智能体Id</summary>
        public long? AppId { get; set; }

        /// <summary>智能体名称</summary>
        public string AppName { get; set; } = "未知智能体";

        /// <summary>智能体图标</summary>
        public string? AppIcon { get; set; }

        /// <summary>会话名称</summary>
        public string? ChatName { get; set; }

        /// <summary>提问摘要（截断）</summary>
        public string? AskContent { get; set; }

        /// <summary>回复摘要（截断）</summary>
        public string? AnswerContent { get; set; }

        /// <summary>回复智能体名称（群聊发言智能体）</summary>
        public string? AuthorName { get; set; }

        /// <summary>使用人名称</summary>
        public string? UserName { get; set; }

        /// <summary>输入消耗 Token</summary>
        public long InputTokenCount { get; set; }

        /// <summary>输出消耗 Token</summary>
        public long OutputTokenCount { get; set; }

        /// <summary>合计消耗 Token</summary>
        public long TotalTokenCount { get; set; }

        /// <summary>本轮回复实际使用的模型名称</summary>
        public string? ModelName { get; set; }

        /// <summary>缓存命中的输入 Token</summary>
        public long CachedInputTokenCount { get; set; }

        /// <summary>缓存命中率（0-100）</summary>
        public double CacheHitRate { get; set; }

        /// <summary>预估费用（元）</summary>
        public decimal EstimatedCost { get; set; }

        /// <summary>消耗时间</summary>
        public DateTime CreateTime { get; set; }
    }

    /// <summary>
    /// Token 消耗明细详情（查看对话内容）
    /// </summary>
    public class AITokenUsageDetailDto
    {
        /// <summary>明细Id</summary>
        public long Id { get; set; }

        /// <summary>聊天历史记录Id（回复记录）</summary>
        public long AIChatHistorysId { get; set; }

        /// <summary>会话Id</summary>
        public long AIChatsId { get; set; }

        /// <summary>智能体Id</summary>
        public long? AppId { get; set; }

        /// <summary>智能体名称</summary>
        public string AppName { get; set; } = "未知智能体";

        /// <summary>智能体图标</summary>
        public string? AppIcon { get; set; }

        /// <summary>会话名称</summary>
        public string? ChatName { get; set; }

        /// <summary>提问内容（完整）</summary>
        public string? AskContent { get; set; }

        /// <summary>提问时间</summary>
        public DateTime? AskTime { get; set; }

        /// <summary>回复内容（完整）</summary>
        public string? AnswerContent { get; set; }

        /// <summary>思考过程（从消息存储还原，与聊天页展示同源）</summary>
        public string? AIReasoningContent { get; set; }

        /// <summary>调用工具（从消息存储还原的工具调用/返回日志）</summary>
        public string? AIToolsContent { get; set; }

        /// <summary>AI相关日志（知识库/网络搜索/系统提示词/文件内容等绑定日志）</summary>
        public List<AITokenUsageBindLogDto> BindLogs { get; set; } = new();

        /// <summary>回复智能体名称（群聊发言智能体）</summary>
        public string? AuthorName { get; set; }

        /// <summary>使用人名称</summary>
        public string? UserName { get; set; }

        /// <summary>输入消耗 Token</summary>
        public long InputTokenCount { get; set; }

        /// <summary>输出消耗 Token</summary>
        public long OutputTokenCount { get; set; }

        /// <summary>合计消耗 Token</summary>
        public long TotalTokenCount { get; set; }

        /// <summary>缓存命中的输入 Token</summary>
        public long? CachedInputTokenCount { get; set; }

        /// <summary>推理 Token</summary>
        public long? ReasoningTokenCount { get; set; }

        /// <summary>本轮回复实际使用的模型名称</summary>
        public string? ModelName { get; set; }

        /// <summary>缓存命中率（0-100）</summary>
        public double CacheHitRate { get; set; }

        /// <summary>预估费用（元）</summary>
        public decimal EstimatedCost { get; set; }

        /// <summary>回复耗时（秒）</summary>
        public double? DurationSeconds { get; set; }

        /// <summary>消耗时间</summary>
        public DateTime CreateTime { get; set; }
    }

    /// <summary>
    /// Token 消耗明细详情关联的 AI 日志（绑定日志）
    /// </summary>
    public class AITokenUsageBindLogDto
    {
        /// <summary>日志类型（1知识库 2网络搜索 3系统提示词 4文件内容）</summary>
        public int LogType { get; set; }

        /// <summary>日志内容</summary>
        public string LogContent { get; set; } = "";
    }

    /// <summary>
    /// Token 消耗明细分页参数
    /// </summary>
    public class AITokenUsagePagePar : dtoPagePar<string>
    {
        /// <summary>按智能体过滤（0 表示全部）</summary>
        public long AppId { get; set; }
    }
}
