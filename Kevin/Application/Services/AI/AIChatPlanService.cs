using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using Microsoft.Agents.AI;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// AI 会话规划服务：官方 TodoProvider/AgentModeProvider 状态持久化（Session JSON + 待办明细落库 MySQL）。
    /// <para>
    /// 官方待办/模式状态存在 <see cref="AgentSession"/> 的 StateBag，每轮 Run 后用官方序列化 API 落库，
    /// 下一轮反序列化恢复，跨轮保留规划与待办进度。模式切换（plan/execute）由框架层在 Run 前写入 session。
    /// </para>
    /// </summary>
    public class AIChatPlanService : BaseService, IAIChatPlanService
    {
        public IAIChatPlanRp aiChatPlanRp { get; set; }

        public IAIChatPlanTodoRp aiChatPlanTodoRp { get; set; }

        public AIChatPlanService(IHttpContextAccessor _httpContextAccessor, IAIChatPlanRp _aiChatPlanRp, IAIChatPlanTodoRp _aiChatPlanTodoRp) : base(_httpContextAccessor)
        {
            this.aiChatPlanRp = _aiChatPlanRp;
            this.aiChatPlanTodoRp = _aiChatPlanTodoRp;
        }

        /// <summary>读取会话规划持久化状态（Session JSON + 当前模式）；无记录返回 (null, "execute")</summary>
        public async Task<(string? SessionJson, string CurrentMode)> GetPlanStateAsync(long aiChatsId)
        {
            var plan = await aiChatPlanRp.Query().Where(t => t.AIChatsId == aiChatsId && t.IsDelete == false).FirstOrDefaultAsync();
            if (plan == null) return (null, "execute");
            return (string.IsNullOrWhiteSpace(plan.SessionJson) ? null : plan.SessionJson, string.IsNullOrWhiteSpace(plan.CurrentMode) ? "execute" : plan.CurrentMode);
        }

        /// <summary>读取会话规划状态（当前模式 + 待办清单）；无记录返回默认空状态</summary>
        public async Task<dtoAIChatPlan> GetAsync(long aiChatsId)
        {
            var result = new dtoAIChatPlan();
            var plan = await aiChatPlanRp.Query().Where(t => t.AIChatsId == aiChatsId && t.IsDelete == false).FirstOrDefaultAsync();
            if (plan == null) return result;
            result.CurrentMode = plan.CurrentMode;
            var todos = await aiChatPlanTodoRp.Query().Where(t => t.AIChatsId == aiChatsId && t.IsDelete == false).OrderBy(t => t.TodoId).ToListAsync();
            result.Todos = todos.Select(t => new dtoAIChatPlanTodo { TodoId = t.TodoId, Title = t.Title, Description = t.Description, IsComplete = t.IsComplete, BatchId = t.BatchId }).ToList();
            return result;
        }

        /// <summary>读取会话待办明细（含批次）：轮内实时推送时据此为新增待办分配批次；无记录返回空列表</summary>
        public async Task<List<dtoAIChatPlanTodo>> GetTodoRowsAsync(long aiChatsId)
        {
            var rows = await aiChatPlanTodoRp.Query().Where(t => t.AIChatsId == aiChatsId && t.IsDelete == false).OrderBy(t => t.TodoId).ToListAsync();
            return rows.Select(t => new dtoAIChatPlanTodo { TodoId = t.TodoId, Title = t.Title, Description = t.Description, IsComplete = t.IsComplete, BatchId = t.BatchId }).ToList();
        }

        /// <summary>
        /// 待办批次分配：已存在的 TodoId 继承旧批次；新增 TodoId 归入活跃批次（存在未完成项的批次），
        /// 无活跃批次（旧待办全部完成或为空）时开启新批次（历史最大批次号+1，无历史为 1）。旧数据批次 0 归一为 1。
        /// </summary>
        public static List<(TodoItem Item, int BatchId)> AssignTodoBatchIds(IReadOnlyList<TodoItem> todos, IReadOnlyList<dtoAIChatPlanTodo> oldTodos)
        {
            var oldMap = oldTodos.ToDictionary(t => t.TodoId, t => Math.Max(1, t.BatchId));
            var activeBatch = oldTodos.Where(t => !t.IsComplete).Select(t => Math.Max(1, t.BatchId)).DefaultIfEmpty(0).Max();
            var nextBatch = (oldTodos.Count > 0 ? oldTodos.Max(t => Math.Max(1, t.BatchId)) : 0) + 1;
            var batchForNew = activeBatch > 0 ? activeBatch : nextBatch;
            return todos.Select(t => (t, oldMap.TryGetValue(t.Id, out var b) ? b : batchForNew)).ToList();
        }

        /// <summary>
        /// 会话状态落库：upsert 主表（Session JSON + 当前模式），待办明细按会话全量覆盖。
        /// </summary>
        public async Task SaveAsync(long aiChatsId, string sessionJson, string currentMode, IReadOnlyList<TodoItem> todos)
        {
            var now = DateTime.Now;
            var userId = CurrentUser?.UserId ?? 0;
            var plan = await aiChatPlanRp.Query().Where(t => t.AIChatsId == aiChatsId && t.IsDelete == false).FirstOrDefaultAsync();
            if (plan == null)
            {
                plan = new TAIChatPlan
                {
                    Id = SnowflakeIdService.GetNextId(),
                    AIChatsId = aiChatsId,
                    SessionJson = sessionJson,
                    CurrentMode = currentMode,
                    CreateTime = now,
                    CreateUserId = userId,
                    UpdateTime = now
                };
                aiChatPlanRp.Add(plan);
            }
            else
            {
                plan.SessionJson = sessionJson;
                plan.CurrentMode = currentMode;
                plan.UpdateTime = now;
                aiChatPlanRp.Update(plan);
            }
            // 待办明细全量覆盖：先按旧行分配批次（已存在继承/新增归活跃批次或开新批），旧的软删、新的插入，保证与 Session 内待办一致
            var oldTodos = await aiChatPlanTodoRp.Query().Where(t => t.AIChatsId == aiChatsId && t.IsDelete == false).ToListAsync();
            var assignments = AssignTodoBatchIds(todos, oldTodos.Select(t => new dtoAIChatPlanTodo { TodoId = t.TodoId, BatchId = t.BatchId, IsComplete = t.IsComplete }).ToList());
            if (oldTodos.Count > 0)
            {
                aiChatPlanTodoRp.RemoveRange(oldTodos.ToArray());
            }
            if (assignments is { Count: > 0 })
            {
                aiChatPlanTodoRp.AddRange(assignments.Select(a => new TAIChatPlanTodo
                {
                    Id = SnowflakeIdService.GetNextId(),
                    AIChatsId = aiChatsId,
                    TodoId = a.Item.Id,
                    Title = a.Item.Title ?? "",
                    Description = a.Item.Description,
                    IsComplete = a.Item.IsComplete,
                    BatchId = a.BatchId,
                    CreateTime = now,
                    CreateUserId = userId,
                    UpdateTime = now
                }));
            }
            aiChatPlanRp.SaveChanges();
        }
    }
}
