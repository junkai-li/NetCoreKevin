using Microsoft.EntityFrameworkCore;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// AI 自动任务执行记录（每次执行一行：执行时间/结果摘要/本次执行新建的隐藏对话ID）
    /// </summary>
    [Table("TAITaskRunLog")]
    [Description("AI 自动任务执行记录")]
    [Index(nameof(UserId), nameof(TaskConfigId))]
    public class TAITaskRunLog : CD
    {
        /// <summary>
        /// 任务归属用户Id
        /// </summary>
        [Description("任务归属用户Id")]
        public long UserId { get; set; }

        /// <summary>
        /// 任务配置主键（关联 TAITaskConfig.Id，任务改名不影响历史记录归属）
        /// </summary>
        [Description("任务配置主键")]
        public long TaskConfigId { get; set; }

        /// <summary>
        /// 执行时的任务名称快照
        /// </summary>
        [Description("执行时的任务名称快照")]
        [MaxLength(200)]
        public string TaskName { get; set; } = "";

        /// <summary>
        /// 任务类型：cron 周期性 / once 一次性
        /// </summary>
        [Description("任务类型")]
        [MaxLength(20)]
        public string TaskType { get; set; } = "cron";

        /// <summary>
        /// 本次执行新建的隐藏对话ID（0=未生成对话，如暂停跳过或智能体解析失败）
        /// </summary>
        [Description("本次执行新建的隐藏对话ID")]
        public long ChatId { get; set; }

        /// <summary>
        /// 本次执行的任务内容快照
        /// </summary>
        [Description("本次执行的任务内容快照")]
        public string TaskContent { get; set; } = "";

        /// <summary>
        /// 执行状态：success 成功 / fail 失败
        /// </summary>
        [Description("执行状态")]
        [MaxLength(20)]
        public string Status { get; set; } = "success";

        /// <summary>
        /// 执行结果摘要（成功=回复开头摘要；失败=异常信息）
        /// </summary>
        [Description("执行结果摘要")]
        public string? ResultContent { get; set; }

        /// <summary>
        /// 执行耗时（秒）
        /// </summary>
        [Description("执行耗时（秒）")]
        public double? DurationSeconds { get; set; }
    }
}
