using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using Microsoft.Extensions.Caching.Memory;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// Token 消耗统计服务：个人维度与全平台维度的汇总/趋势/智能体占比/明细与对话详情
    /// <para>
    /// 数据来源为 TAIUserTokenUsage（记账明细），智能体维度经 AIChatHistorys.AuthorAppId（群聊成员发言）
    /// 或 AIChats.AppId（单聊会话）关联，聊天记录/会话已删除不影响已消耗 Token 的统计。
    /// </para>
    /// </summary>
    public class AITokenUsageService : BaseService, IAITokenUsageService
    {
        public IAIUserTokenUsageRp AIUserTokenUsageRp { get; set; }

        public IAIChatHistorysRp AIChatHistorysRp { get; set; }

        public IAIChatsRp AIChatsRp { get; set; }

        public IAIAppsRp AIAppsRp { get; set; }

        public IUserRp UserRp { get; set; }

        private readonly IMemoryCache _memoryCache;

        public AITokenUsageService(IHttpContextAccessor httpContextAccessor, IAIUserTokenUsageRp aiUserTokenUsageRp, IAIChatHistorysRp aiChatHistorysRp,
            IAIChatsRp aiChatsRp, IAIAppsRp aiAppsRp, IUserRp userRp, IMemoryCache memoryCache) : base(httpContextAccessor)
        {
            AIUserTokenUsageRp = aiUserTokenUsageRp;
            AIChatHistorysRp = aiChatHistorysRp;
            AIChatsRp = aiChatsRp;
            AIAppsRp = aiAppsRp;
            UserRp = userRp;
            _memoryCache = memoryCache;
        }

        /// <summary>明细列表里提问/回复摘要的最大展示长度</summary>
        private const int SummaryContentMaxLength = 120;

        /// <summary>汇总结果缓存的秒数（页面切范围/多人查看管理页时避免重复全量聚合）</summary>
        private const int SummaryCacheSeconds = 30;

        #region 汇总统计

        public async Task<AITokenUsageSummaryDto> GetMySummaryAsync(string? range)
        {
            var userId = CurrentUser.UserId;
            if (userId <= 0)
            {
                throw new UserFriendlyException("无法获取当前用户，请先登录");
            }
            return await GetSummaryCachedAsync(userId, range);
        }

        public async Task<AITokenUsageSummaryDto> GetPlatformSummaryAsync(string? range)
        {
            return await GetSummaryCachedAsync(null, range);
        }

        /// <summary>
        /// 汇总缓存：同租户同用户同范围 30 秒内直接返回，避免重复执行聚合查询
        /// </summary>
        private async Task<AITokenUsageSummaryDto> GetSummaryCachedAsync(long? onlyUserId, string? range)
        {
            var tenantId = CurrentUser.TenantId;
            var window = ResolveRange(range);
            var cacheKey = $"AITokenUsage:Summary:{tenantId}:{onlyUserId?.ToString() ?? "platform"}:{window.Range}";
            if (_memoryCache.TryGetValue(cacheKey, out AITokenUsageSummaryDto? cached) && cached != null)
            {
                return cached;
            }
            var summary = await BuildSummaryAsync(onlyUserId, range);
            _memoryCache.Set(cacheKey, summary, TimeSpan.FromSeconds(SummaryCacheSeconds));
            return summary;
        }

        /// <summary>
        /// 统计范围窗口：week 近7天按天；month 近30天按天；year 近12个月（含本月）按月
        /// </summary>
        private sealed record UsageRangeWindow(string Range, DateTime StartTime, bool ByMonth);

        private static UsageRangeWindow ResolveRange(string? range)
        {
            var today = DateTime.Today;
            switch ((range ?? "week").Trim().ToLowerInvariant())
            {
                case "month":
                    return new UsageRangeWindow("month", today.AddDays(-29), false);
                case "year":
                    var monthStart = new DateTime(today.Year, today.Month, 1).AddMonths(-11);
                    return new UsageRangeWindow("year", monthStart, true);
                default:
                    return new UsageRangeWindow("week", today.AddDays(-6), false);
            }
        }

        private IQueryable<TAIUserTokenUsage> BuildUsageQuery(int tenantId, long? onlyUserId)
        {
            var query = AIUserTokenUsageRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.TenantId == tenantId);
            if (onlyUserId.HasValue)
            {
                query = query.Where(t => t.UserId == onlyUserId.Value);
            }
            return query;
        }

        /// <summary>
        /// 汇总组装：概览（今日/近7天/近30天/近1年/累计）+ 所选范围趋势 + 智能体维度占比
        /// </summary>
        private async Task<AITokenUsageSummaryDto> BuildSummaryAsync(long? onlyUserId, string? range)
        {
            var tenantId = CurrentUser.TenantId;
            var today = DateTime.Today;
            var window = ResolveRange(range);
            var allQuery = BuildUsageQuery(tenantId, onlyUserId);

            // 概览：单次条件聚合一次扫描完成今日/近7天/近30天/近1年/累计的 Token 与次数统计
            var weekStart = today.AddDays(-6);
            var monthStart = today.AddDays(-29);
            var yearStart = today.AddYears(-1);
            var ov = await allQuery.GroupBy(t => 1).Select(g => new
            {
                TodayTokens = g.Sum(t => t.CreateTime >= today ? t.TotalTokenCount : 0L),
                TodayCount = g.Count(t => t.CreateTime >= today),
                WeekTokens = g.Sum(t => t.CreateTime >= weekStart ? t.TotalTokenCount : 0L),
                WeekCount = g.Count(t => t.CreateTime >= weekStart),
                MonthTokens = g.Sum(t => t.CreateTime >= monthStart ? t.TotalTokenCount : 0L),
                MonthCount = g.Count(t => t.CreateTime >= monthStart),
                YearTokens = g.Sum(t => t.CreateTime >= yearStart ? t.TotalTokenCount : 0L),
                YearCount = g.Count(t => t.CreateTime >= yearStart),
                TotalTokens = g.Sum(t => t.TotalTokenCount),
                TotalCount = g.Count()
            }).FirstOrDefaultAsync();
            var overview = new AITokenUsageOverviewDto
            {
                TodayTokens = ov?.TodayTokens ?? 0,
                TodayCount = ov?.TodayCount ?? 0,
                WeekTokens = ov?.WeekTokens ?? 0,
                WeekCount = ov?.WeekCount ?? 0,
                MonthTokens = ov?.MonthTokens ?? 0,
                MonthCount = ov?.MonthCount ?? 0,
                YearTokens = ov?.YearTokens ?? 0,
                YearCount = ov?.YearCount ?? 0,
                TotalTokens = ov?.TotalTokens ?? 0,
                TotalCount = ov?.TotalCount ?? 0,
                // 活跃用户需去重计数，单独按近 30 天范围查询（可由 (TenantId, IsDelete, CreateTime, UserId) 覆盖索引完成）
                MonthActiveUsers = await allQuery.Where(t => t.CreateTime >= monthStart).Select(t => t.UserId).Distinct().CountAsync()
            };

            var summary = new AITokenUsageSummaryDto
            {
                Range = window.Range,
                Overview = overview,
                Trend = await BuildTrendAsync(allQuery, window, today),
                AppStats = await BuildAppStatsAsync(allQuery.Where(t => t.CreateTime >= window.StartTime), tenantId)
            };
            return summary;
        }

        /// <summary>
        /// 趋势数据：按天或按月聚合，缺失日期补零，保证图表 X 轴连续
        /// </summary>
        private static async Task<List<AITokenUsageTrendPointDto>> BuildTrendAsync(IQueryable<TAIUserTokenUsage> allQuery, UsageRangeWindow window, DateTime today)
        {
            var trend = new List<AITokenUsageTrendPointDto>();
            var from = window.StartTime;
            if (window.ByMonth)
            {
                var raw = await allQuery.Where(t => t.CreateTime >= from)
                    .GroupBy(t => new { t.CreateTime.Year, t.CreateTime.Month })
                    .Select(g => new
                    {
                        g.Key.Year,
                        g.Key.Month,
                        Tokens = g.Sum(t => t.TotalTokenCount),
                        InputTokens = g.Sum(t => t.InputTokenCount),
                        OutputTokens = g.Sum(t => t.OutputTokenCount),
                        Count = g.Count()
                    }).ToListAsync();
                var map = raw.ToDictionary(t => t.Year * 100 + t.Month);
                var cursor = new DateTime(from.Year, from.Month, 1);
                for (var i = 0; i < 12; i++)
                {
                    var key = cursor.Year * 100 + cursor.Month;
                    map.TryGetValue(key, out var row);
                    trend.Add(new AITokenUsageTrendPointDto
                    {
                        Date = cursor.ToString("yyyy-MM"),
                        Tokens = row?.Tokens ?? 0,
                        InputTokens = row?.InputTokens ?? 0,
                        OutputTokens = row?.OutputTokens ?? 0,
                        Count = row?.Count ?? 0
                    });
                    cursor = cursor.AddMonths(1);
                }
            }
            else
            {
                var raw = await allQuery.Where(t => t.CreateTime >= from)
                    .GroupBy(t => new { t.CreateTime.Year, t.CreateTime.Month, t.CreateTime.Day })
                    .Select(g => new
                    {
                        g.Key.Year,
                        g.Key.Month,
                        g.Key.Day,
                        Tokens = g.Sum(t => t.TotalTokenCount),
                        InputTokens = g.Sum(t => t.InputTokenCount),
                        OutputTokens = g.Sum(t => t.OutputTokenCount),
                        Count = g.Count()
                    }).ToListAsync();
                var map = raw.ToDictionary(t => new DateTime(t.Year, t.Month, t.Day));
                for (var cursor = from.Date; cursor <= today; cursor = cursor.AddDays(1))
                {
                    map.TryGetValue(cursor, out var row);
                    trend.Add(new AITokenUsageTrendPointDto
                    {
                        Date = cursor.ToString("yyyy-MM-dd"),
                        Tokens = row?.Tokens ?? 0,
                        InputTokens = row?.InputTokens ?? 0,
                        OutputTokens = row?.OutputTokens ?? 0,
                        Count = row?.Count ?? 0
                    });
                }
            }
            return trend;
        }

        /// <summary>
        /// 智能体维度统计：消耗明细 → 回复记录 → 会话，按智能体（群聊取发言智能体，单聊取会话智能体）聚合
        /// </summary>
        private async Task<List<AITokenAppStatDto>> BuildAppStatsAsync(IQueryable<TAIUserTokenUsage> rangedQuery, int tenantId)
        {
            var historyQuery = AIChatHistorysRp.Query(isTenant: false, isDataPer: false);
            var chatQuery = AIChatsRp.Query(isTenant: false, isDataPer: false);
            var raw = await (from u in rangedQuery
                             join h in historyQuery on u.AIChatHistorysId equals h.Id
                             join c in chatQuery on h.AIChatsId equals c.Id
                             let appId = h.AuthorAppId ?? c.AppId
                             group u by appId into g
                             select new
                             {
                                 AppId = g.Key,
                                 CallCount = g.Count(),
                                 InputTokens = g.Sum(x => x.InputTokenCount),
                                 OutputTokens = g.Sum(x => x.OutputTokenCount),
                                 TotalTokens = g.Sum(x => x.TotalTokenCount)
                             }).ToListAsync();

            var appIds = raw.Where(t => t.AppId.HasValue).Select(t => t.AppId!.Value).Distinct().ToList();
            var appDict = await GetAppDictAsync(appIds);
            var allTokens = raw.Sum(t => t.TotalTokens);
            return raw.OrderByDescending(t => t.TotalTokens).Select(t =>
            {
                var appName = "未知智能体";
                string? appIcon = null;
                if (t.AppId.HasValue && appDict.TryGetValue(t.AppId.Value, out var app))
                {
                    appName = app.Name;
                    appIcon = app.Icon;
                }
                return new AITokenAppStatDto
                {
                    AppId = t.AppId,
                    AppName = appName,
                    AppIcon = appIcon,
                    CallCount = t.CallCount,
                    InputTokens = t.InputTokens,
                    OutputTokens = t.OutputTokens,
                    TotalTokens = t.TotalTokens,
                    Percent = allTokens > 0 ? Math.Round(t.TotalTokens * 100d / allTokens, 2) : 0
                };
            }).ToList();
        }

        #endregion

        #region 消耗明细

        public async Task<dtoPageData<AITokenUsageDto>> GetMyUsagePageAsync(AITokenUsagePagePar par)
        {
            var userId = CurrentUser.UserId;
            if (userId <= 0)
            {
                throw new UserFriendlyException("无法获取当前用户，请先登录");
            }
            return await GetUsagePageAsync(par, userId);
        }

        public async Task<dtoPageData<AITokenUsageDto>> GetPlatformUsagePageAsync(AITokenUsagePagePar par)
        {
            return await GetUsagePageAsync(par, null);
        }

        private async Task<dtoPageData<AITokenUsageDto>> GetUsagePageAsync(AITokenUsagePagePar par, long? onlyUserId)
        {
            var tenantId = CurrentUser.TenantId;
            var pageSize = par.pageSize <= 0 ? 10 : Math.Min(par.pageSize, 100);
            var pageNum = par.pageNum <= 0 ? 1 : par.pageNum;
            var skip = (pageNum - 1) * pageSize;

            var usageQuery = BuildUsageQuery(tenantId, onlyUserId);
            if (par.StartTime.HasValue)
            {
                var start = par.StartTime.Value.Date;
                usageQuery = usageQuery.Where(t => t.CreateTime >= start);
            }
            if (par.EndTime.HasValue)
            {
                var end = par.EndTime.Value.Date.AddDays(1);
                usageQuery = usageQuery.Where(t => t.CreateTime < end);
            }
            var historyQuery = AIChatHistorysRp.Query(isTenant: false, isDataPer: false);
            var chatQuery = AIChatsRp.Query(isTenant: false, isDataPer: false);
            var query = from u in usageQuery
                        join h in historyQuery on u.AIChatHistorysId equals h.Id
                        join c in chatQuery on h.AIChatsId equals c.Id
                        select new { u, h, c };
            if (par.AppId > 0)
            {
                var appId = par.AppId;
                query = query.Where(t => (t.h.AuthorAppId ?? t.c.AppId) == appId);
            }
            if (!string.IsNullOrWhiteSpace(par.searchKey))
            {
                var key = par.searchKey.Trim();
                query = query.Where(t => (t.c.Name != null && t.c.Name.Contains(key)) || t.h.Content.Contains(key));
            }

            var result = new dtoPageData<AITokenUsageDto>
            {
                pageSize = pageSize,
                pageNum = pageNum,
                total = await query.CountAsync(),
            };
            if (result.total == 0)
            {
                return result;
            }

            var rows = await query
                .OrderByDescending(t => t.u.CreateTime).ThenByDescending(t => t.u.Id)
                .Skip(skip).Take(pageSize)
                .Select(t => new
                {
                    t.u.Id,
                    t.u.AIChatHistorysId,
                    t.u.UserId,
                    t.u.InputTokenCount,
                    t.u.OutputTokenCount,
                    t.u.TotalTokenCount,
                    t.u.CreateTime,
                    HistoryId = t.h.Id,
                    ChatId = t.h.AIChatsId,
                    t.h.AuthorAppId,
                    t.h.AuthorName,
                    AnswerContent = t.h.Content,
                    ChatAppId = t.c.AppId,
                    ChatName = t.c.Name
                }).ToListAsync();

            // 前置提问：同一会话下 Id 小于回复记录、IsSend=true 的最近一条
            // 先只取 Id/会话/时间（小列，可走 (AIChatsId, IsSend, Id) 覆盖索引）定位，再按选中的 Id 批量取 Content
            var askMap = new Dictionary<long, (string Content, DateTime CreateTime)>();
            var chatIds = rows.Select(t => t.ChatId).Distinct().ToList();
            var maxHistoryId = rows.Max(t => t.HistoryId);
            var askIdRows = await historyQuery
                .Where(t => chatIds.Contains(t.AIChatsId) && t.IsSend == true && t.Id < maxHistoryId)
                .Select(t => new { t.AIChatsId, t.Id, t.CreateTime })
                .ToListAsync();
            var askGroup = askIdRows.GroupBy(t => t.AIChatsId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).ToList());
            var matchedAsks = new List<(long UsageId, long AskId, DateTime CreateTime)>();
            foreach (var row in rows)
            {
                if (askGroup.TryGetValue(row.ChatId, out var list))
                {
                    var ask = list.FirstOrDefault(a => a.Id < row.HistoryId);
                    if (ask != default)
                    {
                        matchedAsks.Add((row.Id, ask.Id, ask.CreateTime));
                    }
                }
            }
            if (matchedAsks.Count > 0)
            {
                var askIds = matchedAsks.Select(t => t.AskId).Distinct().ToList();
                var askContents = await historyQuery
                    .Where(t => askIds.Contains(t.Id))
                    .Select(t => new { t.Id, t.Content })
                    .ToDictionaryAsync(t => t.Id, t => t.Content);
                foreach (var item in matchedAsks)
                {
                    if (askContents.TryGetValue(item.AskId, out var content))
                    {
                        askMap[item.UsageId] = (content, item.CreateTime);
                    }
                }
            }

            var appIds = rows.Select(t => t.AuthorAppId ?? t.ChatAppId).Where(t => t.HasValue).Select(t => t!.Value).Distinct().ToList();
            var appDict = await GetAppDictAsync(appIds);
            var userDict = await GetUserDictAsync(rows.Select(t => t.UserId).Distinct().ToList());

            result.data = rows.Select(t =>
            {
                var appId = t.AuthorAppId ?? t.ChatAppId;
                var appName = "未知智能体";
                string? appIcon = null;
                if (appId.HasValue && appDict.TryGetValue(appId.Value, out var app))
                {
                    appName = app.Name;
                    appIcon = app.Icon;
                }
                askMap.TryGetValue(t.Id, out var ask);
                userDict.TryGetValue(t.UserId, out var userName);
                return new AITokenUsageDto
                {
                    Id = t.Id,
                    AIChatHistorysId = t.AIChatHistorysId,
                    AIChatsId = t.ChatId,
                    AppId = appId,
                    AppName = appName,
                    AppIcon = appIcon,
                    ChatName = t.ChatName,
                    AskContent = TruncateContent(ask.Content),
                    AnswerContent = TruncateContent(t.AnswerContent),
                    AuthorName = t.AuthorName,
                    UserName = userName,
                    InputTokenCount = t.InputTokenCount,
                    OutputTokenCount = t.OutputTokenCount,
                    TotalTokenCount = t.TotalTokenCount,
                    CreateTime = t.CreateTime
                };
            }).ToList();
            return result;
        }

        #endregion

        #region 明细详情（查看对话内容）

        public async Task<AITokenUsageDetailDto> GetMyUsageDetailAsync(long id)
        {
            var userId = CurrentUser.UserId;
            if (userId <= 0)
            {
                throw new UserFriendlyException("无法获取当前用户，请先登录");
            }
            return await GetUsageDetailAsync(id, userId);
        }

        public async Task<AITokenUsageDetailDto> GetPlatformUsageDetailAsync(long id)
        {
            return await GetUsageDetailAsync(id, null);
        }

        private async Task<AITokenUsageDetailDto> GetUsageDetailAsync(long id, long? onlyUserId)
        {
            var tenantId = CurrentUser.TenantId;
            var usage = await AIUserTokenUsageRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.TenantId == tenantId && t.Id == id)
                .FirstOrDefaultAsync();
            if (usage == default)
            {
                throw new UserFriendlyException("消耗明细不存在");
            }
            if (onlyUserId.HasValue && usage.UserId != onlyUserId.Value)
            {
                throw new UserFriendlyException("无权查看该消耗明细");
            }

            var history = await AIChatHistorysRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.Id == usage.AIChatHistorysId)
                .FirstOrDefaultAsync();
            TAIChats? chat = default;
            if (history != default)
            {
                chat = await AIChatsRp.Query(isTenant: false, isDataPer: false)
                    .Where(t => t.Id == history.AIChatsId)
                    .FirstOrDefaultAsync();
            }
            var appId = history?.AuthorAppId ?? chat?.AppId;
            var appDict = appId.HasValue ? await GetAppDictAsync(new List<long> { appId.Value }) : new Dictionary<long, (string Name, string? Icon)>();
            var appName = "未知智能体";
            string? appIcon = null;
            if (appId.HasValue && appDict.TryGetValue(appId.Value, out var app))
            {
                appName = app.Name;
                appIcon = app.Icon;
            }

            TAIChatHistorys? ask = default;
            if (history != default)
            {
                ask = await AIChatHistorysRp.Query(isTenant: false, isDataPer: false)
                    .Where(t => t.AIChatsId == history.AIChatsId && t.IsSend == true && t.Id < history.Id)
                    .OrderByDescending(t => t.Id)
                    .FirstOrDefaultAsync();
            }
            var userDict = await GetUserDictAsync(new List<long> { usage.UserId });
            userDict.TryGetValue(usage.UserId, out var userName);

            return new AITokenUsageDetailDto
            {
                Id = usage.Id,
                AIChatHistorysId = usage.AIChatHistorysId,
                AIChatsId = history?.AIChatsId ?? 0,
                AppId = appId,
                AppName = appName,
                AppIcon = appIcon,
                ChatName = chat?.Name,
                AskContent = ask?.Content ?? "",
                AskTime = ask?.CreateTime,
                AnswerContent = history?.Content ?? "",
                AuthorName = history?.AuthorName,
                UserName = userName,
                InputTokenCount = usage.InputTokenCount,
                OutputTokenCount = usage.OutputTokenCount,
                TotalTokenCount = usage.TotalTokenCount,
                CachedInputTokenCount = history?.CachedInputTokenCount,
                ReasoningTokenCount = history?.ReasoningTokenCount,
                DurationSeconds = history?.DurationSeconds,
                CreateTime = usage.CreateTime
            };
        }

        #endregion

        #region 字典查询

        private async Task<Dictionary<long, (string Name, string? Icon)>> GetAppDictAsync(List<long> appIds)
        {
            var dict = new Dictionary<long, (string Name, string? Icon)>();
            if (appIds.Count == 0)
            {
                return dict;
            }
            // 不过滤 IsDelete：历史消耗关联的智能体即使已删除也要保留名称展示
            var apps = await AIAppsRp.Query(isTenant: false, isDataPer: false)
                .Where(t => appIds.Contains(t.Id))
                .Select(t => new { t.Id, t.Name, t.Icon })
                .ToListAsync();
            foreach (var app in apps)
            {
                dict[app.Id] = (app.Name, app.Icon);
            }
            return dict;
        }

        private async Task<Dictionary<long, string>> GetUserDictAsync(List<long> userIds)
        {
            var dict = new Dictionary<long, string>();
            if (userIds.Count == 0)
            {
                return dict;
            }
            var users = await UserRp.Query(isTenant: false, isDataPer: false)
                .Where(t => userIds.Contains(t.Id))
                .Select(t => new { t.Id, t.Name, t.NickName })
                .ToListAsync();
            foreach (var user in users)
            {
                dict[user.Id] = string.IsNullOrWhiteSpace(user.NickName) ? (user.Name ?? $"用户#{user.Id}") : user.NickName;
            }
            return dict;
        }

        /// <summary>
        /// 明细列表摘要：去换行并截断，完整内容在查看对话里展示
        /// </summary>
        private static string TruncateContent(string? content)
        {
            if (string.IsNullOrEmpty(content))
            {
                return "";
            }
            var text = content.Replace("\r", "").Replace("\n", " ").Trim();
            return text.Length <= SummaryContentMaxLength ? text : text[..SummaryContentMaxLength] + "…";
        }

        #endregion
    }
}
