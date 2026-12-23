namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// AI 会话待办明细（官方 TodoProvider 结构化待办，供前端展示计划进度）
    /// </summary>
    public class dtoAIChatPlanTodo
    {
        /// <summary>待办 Id（provider 内部 Id）</summary>
        public int TodoId { get; set; }

        /// <summary>待办归属智能体Id（群聊场景下区分成员待办，单聊为空）</summary>
        public long? AuthorAppId { get; set; }

        /// <summary>待办标题</summary>
        public string Title { get; set; } = "";

        /// <summary>待办说明</summary>
        public string? Description { get; set; }

        /// <summary>是否完成</summary>
        public bool IsComplete { get; set; }

        /// <summary>任务批次：同批全部完成后整批不展示；存在未完成项时整批展示</summary>
        public int BatchId { get; set; }
    }

    /// <summary>
    /// AI 会话规划状态（当前模式 + 待办清单，供前端查询展示）
    /// </summary>
    public class dtoAIChatPlan
    {
        /// <summary>当前模式：plan（规划中）/ execute（执行中）</summary>
        public string CurrentMode { get; set; } = "execute";

        /// <summary>待办清单（含已完成）</summary>
        public List<dtoAIChatPlanTodo> Todos { get; set; } = new();
    }
}
