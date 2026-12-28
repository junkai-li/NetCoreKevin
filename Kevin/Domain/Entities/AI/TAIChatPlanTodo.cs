using kevin.Domain.Bases;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// AI会话待办明细：官方 TodoProvider 结构化待办解析落库，供前端展示计划进度
    /// </summary>
    [Table("TAIChatPlanTodo")]
    [Description("AI会话待办明细")]
    [Index(nameof(AIChatsId), nameof(TodoId), Name = "IX_TAIChatPlanTodo_Chat_Todo")]
    public class TAIChatPlanTodo : CD_User
    {
        /// <summary>
        /// 会话id
        /// </summary>
        [Description("会话id")]
        public long AIChatsId { get; set; }

        /// <summary>
        /// 待办归属智能体Id（群聊场景下区分每位成员的待办；单智能体对话为空）
        /// </summary>
        [Description("待办归属智能体Id")]
        public long? AuthorAppId { get; set; }

        /// <summary>
        /// 待办Id（provider 内部 Id，与 SessionJson 中待办对应）
        /// </summary>
        [Description("待办Id(provider内部Id)")]
        public int TodoId { get; set; }

        /// <summary>
        /// 待办标题
        /// </summary>
        [Description("待办标题")]
        public string Title { get; set; } = "";

        /// <summary>
        /// 待办说明
        /// </summary>
        [Description("待办说明")]
        public string? Description { get; set; }

        /// <summary>
        /// 是否完成
        /// </summary>
        [Description("是否完成")]
        public bool IsComplete { get; set; }

        /// <summary>
        /// 任务批次：同一批次（一轮任务规划出来的待办组）共享批次号；批次全部完成后整批不再展示，
        /// 存在未完成项时整批展示（含已完成项）
        /// </summary>
        [Description("任务批次")]
        public int BatchId { get; set; }

        /// <summary>
        /// 更新时间
        /// </summary>
        [Description("更新时间")]
        public DateTime UpdateTime { get; set; }
    }
}
