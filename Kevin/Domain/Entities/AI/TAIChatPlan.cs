using kevin.Domain.Bases;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// AI会话规划状态：官方 TodoProvider/AgentModeProvider 的 AgentSession 序列化落库，跨轮恢复规划与待办
    /// </summary>
    [Table("TAIChatPlan")]
    [Description("AI会话规划状态")]
    [Index(nameof(AIChatsId), IsUnique = true)]
    public class TAIChatPlan : CD_User
    {
        /// <summary>
        /// 会话id
        /// </summary>
        [Description("会话id")]
        public long AIChatsId { get; set; }

        /// <summary>
        /// 官方 AgentSession 序列化 JSON（待办与模式状态存 StateBag，反序列化后跨轮恢复）
        /// </summary>
        [Description("AgentSession序列化JSON")]
        public string SessionJson { get; set; } = "";

        /// <summary>
        /// 当前模式（plan/execute，冗余落库便于直接查询）
        /// </summary>
        [Description("当前模式")]
        [Column(TypeName = "varchar(20)")]
        public string CurrentMode { get; set; } = "execute";

        /// <summary>
        /// 更新时间
        /// </summary>
        [Description("更新时间")]
        public DateTime UpdateTime { get; set; }
    }
}
