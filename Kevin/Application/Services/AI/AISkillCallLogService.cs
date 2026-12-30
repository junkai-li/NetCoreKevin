using kevin.Domain.Entities;
using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using Repository.Database;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 技能调用日志服务：按技能聚合统计（调用次数/累计与平均响应耗时）与调用明细查询
    /// （操作人与对话名称查询时关联用户表/对话表，不在日志表冗余存储；
    /// 未指定时间范围时默认最近 7 天）
    /// </summary>
    public class AISkillCallLogService : BaseService, IAISkillCallLogService
    {
        /// <summary>
        /// 未指定时间范围时默认查询最近天数（含今天）
        /// </summary>
        private const int DefaultQueryDays = 7;

        public AISkillCallLogService(IHttpContextAccessor httpContextAccessor) : base(httpContextAccessor)
        {
        }

        /// <summary>
        /// 解析时间范围：未指定时默认最近 7 天（含今天），避免全量扫描日志表
        /// </summary>
        private static void ResolveTimeRange(AISkillCallLogPagePar par, out DateTime? startTime, out DateTime? endTime)
        {
            startTime = par.StartTime;
            endTime = par.EndTime;
            if (startTime == null && endTime == null)
            {
                startTime = DateTime.Now.Date.AddDays(-(DefaultQueryDays - 1));
                endTime = DateTime.Now.Date;
            }
        }

        /// <summary>
        /// 公共过滤条件：租户隔离 + 时间范围 + 技能/智能体/操作人/结果过滤（关键字同时匹配关联出的用户名与对话名）
        /// </summary>
        private IQueryable<TAISkillCallLog> BuildQuery(KevinDbContext db, AISkillCallLogPagePar par)
        {
            var tenantId = CurrentUser.TenantId;
            par ??= new AISkillCallLogPagePar();
            var query = db.Set<TAISkillCallLog>()
                .Where(t => t.IsDelete == false && t.TenantId == tenantId);
            ResolveTimeRange(par, out var startTime, out var endTime);
            if (startTime != null)
            {
                var start = startTime.Value;
                query = query.Where(t => t.CreateTime >= start);
            }
            if (endTime != null)
            {
                var end = endTime.Value;
                var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                query = query.Where(t => t.CreateTime < endExclusive);
            }
            if (!string.IsNullOrWhiteSpace(par.SkillType))
            {
                var skillType = par.SkillType.Trim();
                query = query.Where(t => t.SkillType == skillType);
            }
            if (!string.IsNullOrWhiteSpace(par.SkillName))
            {
                var skillName = par.SkillName.Trim();
                query = query.Where(t => t.SkillName.Contains(skillName));
            }
            if (!string.IsNullOrWhiteSpace(par.searchKey))
            {
                var searchKey = par.searchKey.Trim();
                query = query.Where(t => t.SkillName.Contains(searchKey)
                    || t.ToolName.Contains(searchKey)
                    || t.AppName.Contains(searchKey)
                    || db.Set<TUser>().Any(u => u.Id == t.UserId
                        && ((u.Name != null && u.Name.Contains(searchKey))
                            || (u.NickName != null && u.NickName.Contains(searchKey))))
                    || db.Set<TAIChats>().Any(c => c.Id == t.AIChatsId
                        && c.Name != null && c.Name.Contains(searchKey)));
            }
            if (par.AppId > 0)
            {
                var appId = par.AppId;
                query = query.Where(t => t.AppId == appId);
            }
            if (par.UserId > 0)
            {
                var userId = par.UserId;
                query = query.Where(t => t.UserId == userId);
            }
            if (par.IsSuccess.HasValue)
            {
                var isSuccess = par.IsSuccess.Value;
                query = query.Where(t => t.IsSuccess == isSuccess);
            }
            return query;
        }

        public async Task<AISkillCallLogSummaryDto> GetSummaryAsync(AISkillCallLogPagePar par)
        {
            par ??= new AISkillCallLogPagePar();
            using var db = new KevinDbContext();
            var query = BuildQuery(db, par);
            var grouped = await query
                .GroupBy(t => new { t.SkillName, t.SkillType })
                .Select(g => new
                {
                    g.Key.SkillName,
                    g.Key.SkillType,
                    CallCount = g.Count(),
                    SuccessCount = g.Count(t => t.IsSuccess),
                    FailCount = g.Count(t => !t.IsSuccess),
                    TotalDurationMs = g.Sum(t => t.DurationMs),
                    MaxDurationMs = g.Max(t => t.DurationMs),
                    LastCallTime = g.Max(t => t.CreateTime)
                }).ToListAsync();

            var totalCallCount = grouped.Sum(t => t.CallCount);
            var successCount = grouped.Sum(t => t.SuccessCount);
            var failCount = grouped.Sum(t => t.FailCount);
            var totalDurationMs = grouped.Sum(t => t.TotalDurationMs);
            var skillStats = grouped
                .Select(t => new AISkillCallStatDto
                {
                    SkillName = string.IsNullOrWhiteSpace(t.SkillName) ? "未知技能" : t.SkillName,
                    SkillType = string.IsNullOrWhiteSpace(t.SkillType) ? "Tool" : t.SkillType,
                    CallCount = t.CallCount,
                    SuccessCount = t.SuccessCount,
                    FailCount = t.FailCount,
                    TotalDurationMs = Math.Round(t.TotalDurationMs, 2),
                    AvgDurationMs = t.CallCount > 0 ? Math.Round(t.TotalDurationMs / t.CallCount, 2) : 0,
                    MaxDurationMs = Math.Round(t.MaxDurationMs, 2),
                    LastCallTime = t.LastCallTime,
                    Percent = totalCallCount > 0 ? Math.Round(t.CallCount * 100d / totalCallCount, 2) : 0
                })
                .OrderByDescending(t => t.CallCount)
                .ThenBy(t => t.SkillName, StringComparer.Ordinal)
                .ToList();

            return new AISkillCallLogSummaryDto
            {
                Overview = new AISkillCallLogOverviewDto
                {
                    TotalCallCount = totalCallCount,
                    SuccessCount = successCount,
                    FailCount = failCount,
                    SkillKindCount = grouped.Count,
                    TotalDurationMs = Math.Round(totalDurationMs, 2),
                    AvgDurationMs = totalCallCount > 0 ? Math.Round(totalDurationMs / totalCallCount, 2) : 0
                },
                SkillStats = skillStats
            };
        }

        public async Task<dtoPageData<AISkillCallLogDto>> GetPageAsync(AISkillCallLogPagePar par)
        {
            par ??= new AISkillCallLogPagePar();
            var pageSize = par.pageSize <= 0 ? 10 : Math.Min(par.pageSize, 100);
            var pageNum = par.pageNum <= 0 ? 1 : par.pageNum;
            var result = new dtoPageData<AISkillCallLogDto>
            {
                pageNum = pageNum,
                pageSize = pageSize,
                searchKey = par.searchKey ?? ""
            };
            using var db = new KevinDbContext();
            var query = BuildQuery(db, par);
            result.total = await query.CountAsync();
            var rows = await query
                .OrderByDescending(t => t.CreateTime)
                .ThenByDescending(t => t.Id)
                .Skip((pageNum - 1) * pageSize)
                .Take(pageSize)
                .Select(t => new AISkillCallLogDto
                {
                    Id = t.Id,
                    UserId = t.UserId,
                    UserName = db.Set<TUser>()
                        .Where(u => u.Id == t.UserId)
                        .Select(u => u.NickName != null && u.NickName != "" ? u.NickName : (u.Name ?? ""))
                        .FirstOrDefault() ?? "",
                    AppId = t.AppId,
                    AppName = t.AppName,
                    AIChatsId = t.AIChatsId,
                    ChatName = db.Set<TAIChats>()
                        .Where(c => c.Id == t.AIChatsId)
                        .Select(c => c.Name)
                        .FirstOrDefault(),
                    AIChatHistorysId = t.AIChatHistorysId,
                    SkillName = t.SkillName,
                    ToolName = t.ToolName,
                    SkillType = t.SkillType,
                    DurationMs = t.DurationMs,
                    IsSuccess = t.IsSuccess,
                    ErrorMessage = t.ErrorMessage,
                    CreateTime = t.CreateTime
                }).ToListAsync();
            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.UserName) && row.UserId > 0)
                {
                    row.UserName = $"用户#{row.UserId}";
                }
            }
            result.data = rows;
            return result;
        }

        public async Task<AISkillCallLogDetailDto> GetDetailAsync(long id)
        {
            var tenantId = CurrentUser.TenantId;
            using var db = new KevinDbContext();
            var detail = await db.Set<TAISkillCallLog>()
                .Where(t => t.IsDelete == false && t.TenantId == tenantId && t.Id == id)
                .Select(t => new AISkillCallLogDetailDto
                {
                    Id = t.Id,
                    UserId = t.UserId,
                    UserName = db.Set<TUser>()
                        .Where(u => u.Id == t.UserId)
                        .Select(u => u.NickName != null && u.NickName != "" ? u.NickName : (u.Name ?? ""))
                        .FirstOrDefault() ?? "",
                    AppId = t.AppId,
                    AppName = t.AppName,
                    AIChatsId = t.AIChatsId,
                    ChatName = db.Set<TAIChats>()
                        .Where(c => c.Id == t.AIChatsId)
                        .Select(c => c.Name)
                        .FirstOrDefault(),
                    AIChatHistorysId = t.AIChatHistorysId,
                    SkillName = t.SkillName,
                    ToolName = t.ToolName,
                    SkillType = t.SkillType,
                    DurationMs = t.DurationMs,
                    IsSuccess = t.IsSuccess,
                    ErrorMessage = t.ErrorMessage,
                    CreateTime = t.CreateTime
                })
                .FirstOrDefaultAsync();
            if (detail == null)
            {
                throw new UserFriendlyException("技能调用日志不存在");
            }
            if (string.IsNullOrWhiteSpace(detail.UserName) && detail.UserId > 0)
            {
                detail.UserName = $"用户#{detail.UserId}";
            }
            await FillRelatedChatAsync(db, detail, tenantId);
            return detail;
        }

        /// <summary>
        /// 按 AIChatHistorysId 关联出该次工具调用所属的那条聊天记录（提问 / AI 回复 / 本轮工具调用过程）
        /// </summary>
        private static async Task FillRelatedChatAsync(KevinDbContext db, AISkillCallLogDetailDto detail, int tenantId)
        {
            if (!detail.AIChatHistorysId.HasValue || detail.AIChatHistorysId.Value <= 0)
            {
                return;
            }
            var historyId = detail.AIChatHistorysId.Value;
            var history = await db.Set<TAIChatHistorys>()
                .AsNoTracking()
                .Where(t => t.Id == historyId && t.IsDelete == false && t.TenantId == tenantId)
                .Select(t => new { t.Id, t.AIChatsId, t.Content })
                .FirstOrDefaultAsync();
            if (history == null)
            {
                return;
            }
            detail.AnswerContent = history.Content;

            var ask = await db.Set<TAIChatHistorys>()
                .AsNoTracking()
                .Where(t => t.AIChatsId == history.AIChatsId && t.IsDelete == false && t.TenantId == tenantId && t.IsSend && t.Id < history.Id)
                .OrderByDescending(t => t.Id)
                .Select(t => new { t.Content, t.CreateTime })
                .FirstOrDefaultAsync();
            if (ask != null)
            {
                detail.AskContent = ask.Content;
                detail.AskTime = ask.CreateTime;
            }

            // 从消息存储还原该条回复对应的工具调用日志（与聊天页“工具调用”展示同源）
            var storeRows = await db.Set<TAIChatMessageStore>()
                .AsNoTracking()
                .Where(t => t.IsDelete == false && t.TenantId == tenantId && t.AIChatHistorysId == historyId)
                .OrderBy(t => t.CreateTime).ThenBy(t => t.Id)
                .Select(t => new { t.Role, t.MessageText, t.SerializedMessage })
                .ToListAsync();
            if (storeRows.Count > 0)
            {
                detail.ToolsContent = AIHistoryContentExtractor.Extract(
                    storeRows.Select(t => new AIHistoryContentExtractor.ExtractMessage(t.Role, t.MessageText, t.SerializedMessage))).Tools;
            }
        }
    }
}
