using kevin.Domain.Share.Dtos.AI;
using Microsoft.Agents.AI;

namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// AI 会话规划服务：官方 TodoProvider/AgentModeProvider 的状态持久化与模式切换。
    /// <para>
    /// 官方 .NET 版把待办与模式状态存 <see cref="AgentSession"/> 的 StateBag，
    /// 本服务负责把整份 Session 序列化 JSON 落库 MySQL（跨轮恢复），
    /// 并把结构化待办解析成明细表供前端展示计划进度。
    /// </para>
    /// </summary>
    public interface IAIChatPlanService : IBaseService
    {
        /// <summary>读取会话规划持久化状态（Session JSON + 当前模式）；无记录返回 (null, "execute")</summary>
        Task<(string? SessionJson, string CurrentMode)> GetPlanStateAsync(long aiChatsId);

        /// <summary>读取会话规划状态（当前模式 + 待办清单）供前端查询；无记录返回默认空状态</summary>
        Task<dtoAIChatPlan> GetAsync(long aiChatsId);

        /// <summary>
        /// 会话状态落库：upsert 主表（Session JSON + 当前模式），待办明细按会话全量覆盖。
        /// </summary>
        Task SaveAsync(long aiChatsId, string sessionJson, string currentMode, IReadOnlyList<TodoItem> todos);

        /// <summary>读取会话待办明细（含批次与归属智能体），供轮内实时推送时为新增待办分配批次；无记录返回空列表</summary>
        Task<List<dtoAIChatPlanTodo>> GetTodoRowsAsync(long aiChatsId);

        /// <summary>
        /// 群聊成员待办落库：按会话+发言人覆盖该成员的待办明细（不落主表 Session——群聊成员发言为一次性会话，无跨轮恢复）
        /// </summary>
        Task SaveMemberTodosAsync(long aiChatsId, long authorAppId, IReadOnlyList<TodoItem> todos);
    }
}
