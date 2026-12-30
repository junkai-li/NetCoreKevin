using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using Repository.Database;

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

        public IAIModelsRp AIModelsRp { get; set; }

        public AITokenUsageService(IHttpContextAccessor httpContextAccessor, IAIUserTokenUsageRp aiUserTokenUsageRp, IAIChatHistorysRp aiChatHistorysRp,
            IAIChatsRp aiChatsRp, IAIAppsRp aiAppsRp, IUserRp userRp, IAIModelsRp aiModelsRp) : base(httpContextAccessor)
        {
            AIUserTokenUsageRp = aiUserTokenUsageRp;
            AIChatHistorysRp = aiChatHistorysRp;
            AIChatsRp = aiChatsRp;
            AIAppsRp = aiAppsRp;
            UserRp = userRp;
            AIModelsRp = aiModelsRp;
        }

        /// <summary>明细列表里提问/回复摘要的最大展示长度</summary>
        private const int SummaryContentMaxLength = 120;

        #region 汇总统计

        public async Task<AITokenUsageSummaryDto> GetMySummaryAsync(string? range)
        {
            var userId = CurrentUser.UserId;
            if (userId <= 0)
            {
                throw new UserFriendlyException("无法获取当前用户，请先登录");
            }
            return await BuildSummaryAsync(userId, range);
        }

        public async Task<AITokenUsageSummaryDto> GetPlatformSummaryAsync(string? range)
        {
            return await BuildSummaryAsync(null, range);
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
        /// 汇总组装：概览（今日/近7天/近30天/近1年/累计）+ 所选范围统计（输入输出/缓存/费用）+ 趋势 + 智能体/模型维度
        /// </summary>
        private async Task<AITokenUsageSummaryDto> BuildSummaryAsync(long? onlyUserId, string? range)
        {
            var tenantId = CurrentUser.TenantId;
            var today = DateTime.Today;
            var window = ResolveRange(range);
            var allQuery = BuildUsageQuery(tenantId, onlyUserId);
            var weekStart = today.AddDays(-6);
            var monthStart = today.AddDays(-29);
            var yearStart = today.AddYears(-1);

            // 一次扫描按 日 + 模型 + 智能体 聚合，概览/趋势/智能体/模型/费用均在内存二次汇总（费用按模型单价线性可加）
            var historyQuery = AIChatHistorysRp.Query(isTenant: false, isDataPer: false);
            var chatQuery = AIChatsRp.Query(isTenant: false, isDataPer: false);
            var rawRows = await (from u in allQuery
                                 join h in historyQuery on u.AIChatHistorysId equals h.Id
                                 join c in chatQuery on h.AIChatsId equals c.Id
                                 let appId = h.AuthorAppId ?? c.AppId
                                 group new
                                 {
                                     u.InputTokenCount,
                                     u.OutputTokenCount,
                                     u.TotalTokenCount,
                                     CachedInputTokenCount = h.CachedInputTokenCount ?? 0
                                 } by new { u.CreateTime.Year, u.CreateTime.Month, u.CreateTime.Day, h.ModelName, AppId = appId } into g
                                 select new
                                 {
                                     g.Key.Year,
                                     g.Key.Month,
                                     g.Key.Day,
                                     g.Key.ModelName,
                                     g.Key.AppId,
                                     CallCount = g.Count(),
                                     InputTokens = g.Sum(x => x.InputTokenCount),
                                     OutputTokens = g.Sum(x => x.OutputTokenCount),
                                     CachedInputTokens = g.Sum(x => x.CachedInputTokenCount),
                                     TotalTokens = g.Sum(x => x.TotalTokenCount)
                                 }).ToListAsync();

            // 历史记录未落模型名时回退按智能体绑定的会话模型归属
            var legacyAppIds = rawRows.Where(t => string.IsNullOrWhiteSpace(t.ModelName) && t.AppId.HasValue)
                .Select(t => t.AppId!.Value).Distinct().ToList();
            var appModelDict = await GetAppModelNameDictAsync(legacyAppIds);
            var priceDict = await GetModelPriceDictAsync(tenantId);

            var todayAcc = new UsageAccumulator();
            var weekAcc = new UsageAccumulator();
            var monthAcc = new UsageAccumulator();
            var yearAcc = new UsageAccumulator();
            var totalAcc = new UsageAccumulator();
            var rangeAcc = new UsageAccumulator();
            var trendMap = new Dictionary<string, UsageAccumulator>();
            var appMap = new Dictionary<long?, UsageAccumulator>();
            var modelMap = new Dictionary<string, UsageAccumulator>(StringComparer.Ordinal);
            var windowStart = window.StartTime.Date;

            foreach (var row in rawRows)
            {
                var day = new DateTime(row.Year, row.Month, row.Day);
                var modelName = ResolveModelName(row.ModelName, row.AppId, appModelDict);
                if (day >= today)
                {
                    todayAcc.Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                }
                if (day >= weekStart)
                {
                    weekAcc.Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                }
                if (day >= monthStart)
                {
                    monthAcc.Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                }
                if (day >= yearStart)
                {
                    yearAcc.Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                }
                totalAcc.Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                if (day < windowStart)
                {
                    continue;
                }
                rangeAcc.Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                var trendKey = window.ByMonth ? day.ToString("yyyy-MM") : day.ToString("yyyy-MM-dd");
                GetBucket(trendMap, trendKey).Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                GetBucket(appMap, row.AppId).Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
                GetBucket(modelMap, modelName).Add(modelName, row.InputTokens, row.OutputTokens, row.CachedInputTokens, row.TotalTokens, row.CallCount);
            }

            var overview = new AITokenUsageOverviewDto
            {
                TodayTokens = todayAcc.TotalTokens,
                TodayCount = todayAcc.CallCount,
                WeekTokens = weekAcc.TotalTokens,
                WeekCount = weekAcc.CallCount,
                MonthTokens = monthAcc.TotalTokens,
                MonthCount = monthAcc.CallCount,
                YearTokens = yearAcc.TotalTokens,
                YearCount = yearAcc.CallCount,
                TotalTokens = totalAcc.TotalTokens,
                TotalCount = totalAcc.CallCount,
                // 活跃用户需去重计数，单独按近 30 天范围查询（可由 (TenantId, IsDelete, CreateTime, UserId) 覆盖索引完成）
                MonthActiveUsers = await allQuery.Where(t => t.CreateTime >= monthStart).Select(t => t.UserId).Distinct().CountAsync()
            };

            var rangeStats = new AITokenUsageRangeStatsDto
            {
                CallCount = rangeAcc.CallCount,
                TotalTokens = rangeAcc.TotalTokens,
                InputTokens = rangeAcc.InputTokens,
                OutputTokens = rangeAcc.OutputTokens,
                CachedInputTokens = rangeAcc.CachedInputTokens,
                CacheHitRate = CalcCacheHitRate(rangeAcc.CachedInputTokens, rangeAcc.InputTokens),
                EstimatedCost = rangeAcc.Cost(priceDict),
                HasPricing = rangeAcc.HasPricing(priceDict)
            };

            var rangeTotalTokens = rangeAcc.TotalTokens;
            var appDict = await GetAppDictAsync(appMap.Keys.Where(t => t.HasValue).Select(t => t!.Value).Distinct().ToList());
            var appStats = appMap.Select(kv =>
            {
                var appName = "未知智能体";
                string? appIcon = null;
                if (kv.Key.HasValue && appDict.TryGetValue(kv.Key.Value, out var app))
                {
                    appName = app.Name;
                    appIcon = app.Icon;
                }
                var acc = kv.Value;
                return new AITokenAppStatDto
                {
                    AppId = kv.Key,
                    AppName = appName,
                    AppIcon = appIcon,
                    CallCount = acc.CallCount,
                    InputTokens = acc.InputTokens,
                    OutputTokens = acc.OutputTokens,
                    CachedInputTokens = acc.CachedInputTokens,
                    CacheHitRate = CalcCacheHitRate(acc.CachedInputTokens, acc.InputTokens),
                    EstimatedCost = acc.Cost(priceDict),
                    TotalTokens = acc.TotalTokens,
                    Percent = rangeTotalTokens > 0 ? Math.Round(acc.TotalTokens * 100d / rangeTotalTokens, 2) : 0
                };
            }).OrderByDescending(t => t.TotalTokens).ToList();

            var modelStats = modelMap.Select(kv =>
            {
                var acc = kv.Value;
                priceDict.TryGetValue(kv.Key, out var price);
                return new AITokenModelStatDto
                {
                    ModelName = kv.Key,
                    CallCount = acc.CallCount,
                    InputTokens = acc.InputTokens,
                    OutputTokens = acc.OutputTokens,
                    CachedInputTokens = acc.CachedInputTokens,
                    CacheHitRate = CalcCacheHitRate(acc.CachedInputTokens, acc.InputTokens),
                    TotalTokens = acc.TotalTokens,
                    EstimatedCost = acc.Cost(priceDict),
                    HasPricing = price?.HasPricing ?? false,
                    InputPricePerMillion = price?.Input ?? 0,
                    OutputPricePerMillion = price?.Output ?? 0,
                    CachedInputPricePerMillion = price?.CachedInput ?? 0,
                    Percent = rangeTotalTokens > 0 ? Math.Round(acc.TotalTokens * 100d / rangeTotalTokens, 2) : 0
                };
            }).OrderByDescending(t => t.TotalTokens).ToList();

            return new AITokenUsageSummaryDto
            {
                Range = window.Range,
                Overview = overview,
                RangeStats = rangeStats,
                Trend = BuildTrend(window, today, trendMap, priceDict),
                AppStats = appStats,
                ModelStats = modelStats
            };
        }

        /// <summary>
        /// 趋势数据：按天或按月输出，缺失日期补零，保证图表 X 轴连续
        /// </summary>
        private static List<AITokenUsageTrendPointDto> BuildTrend(UsageRangeWindow window, DateTime today,
            Dictionary<string, UsageAccumulator> trendMap, Dictionary<string, ModelPrice> priceDict)
        {
            var trend = new List<AITokenUsageTrendPointDto>();
            if (window.ByMonth)
            {
                var cursor = new DateTime(window.StartTime.Year, window.StartTime.Month, 1);
                for (var i = 0; i < 12; i++)
                {
                    trend.Add(BuildTrendPoint(cursor.ToString("yyyy-MM"), trendMap, priceDict));
                    cursor = cursor.AddMonths(1);
                }
            }
            else
            {
                for (var cursor = window.StartTime.Date; cursor <= today; cursor = cursor.AddDays(1))
                {
                    trend.Add(BuildTrendPoint(cursor.ToString("yyyy-MM-dd"), trendMap, priceDict));
                }
            }
            return trend;
        }

        private static AITokenUsageTrendPointDto BuildTrendPoint(string key,
            Dictionary<string, UsageAccumulator> trendMap, Dictionary<string, ModelPrice> priceDict)
        {
            if (!trendMap.TryGetValue(key, out var acc))
            {
                return new AITokenUsageTrendPointDto { Date = key };
            }
            return new AITokenUsageTrendPointDto
            {
                Date = key,
                Tokens = acc.TotalTokens,
                InputTokens = acc.InputTokens,
                OutputTokens = acc.OutputTokens,
                CachedInputTokens = acc.CachedInputTokens,
                CacheHitRate = CalcCacheHitRate(acc.CachedInputTokens, acc.InputTokens),
                EstimatedCost = acc.Cost(priceDict),
                Count = acc.CallCount
            };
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
                    t.h.ModelName,
                    CachedInputTokenCount = t.h.CachedInputTokenCount ?? 0,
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
            // 历史记录未落模型名时回退按智能体绑定的会话模型归属
            var legacyAppIds = rows.Where(t => string.IsNullOrWhiteSpace(t.ModelName))
                .Select(t => t.AuthorAppId ?? t.ChatAppId).Where(t => t.HasValue).Select(t => t!.Value).Distinct().ToList();
            var appModelDict = await GetAppModelNameDictAsync(legacyAppIds);
            var priceDict = await GetModelPriceDictAsync(tenantId);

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
                var modelName = ResolveModelName(t.ModelName, appId, appModelDict);
                var cachedTokens = t.CachedInputTokenCount;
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
                    ModelName = modelName,
                    CachedInputTokenCount = cachedTokens,
                    CacheHitRate = CalcCacheHitRate(cachedTokens, t.InputTokenCount),
                    EstimatedCost = CalcCost(t.InputTokenCount, t.OutputTokenCount, cachedTokens, priceDict.GetValueOrDefault(modelName)),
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

            var legacyAppIds = string.IsNullOrWhiteSpace(history?.ModelName) && appId.HasValue
                ? new List<long> { appId.Value }
                : new List<long>();
            var appModelDict = await GetAppModelNameDictAsync(legacyAppIds);
            var priceDict = await GetModelPriceDictAsync(tenantId);
            var modelName = ResolveModelName(history?.ModelName, appId, appModelDict);
            var cachedTokens = history?.CachedInputTokenCount ?? 0;

            var detail = new AITokenUsageDetailDto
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
                ModelName = modelName,
                CacheHitRate = CalcCacheHitRate(cachedTokens, usage.InputTokenCount),
                EstimatedCost = CalcCost(usage.InputTokenCount, usage.OutputTokenCount, cachedTokens, priceDict.GetValueOrDefault(modelName)),
                DurationSeconds = history?.DurationSeconds,
                CreateTime = usage.CreateTime
            };
            if (history != default)
            {
                await FillTurnLogsAsync(detail, tenantId, history.Id);
            }
            return detail;
        }

        /// <summary>
        /// 按回复记录Id补充该轮的思考过程/工具调用（从消息存储还原）与 AI 相关日志（绑定日志）
        /// </summary>
        private static async Task FillTurnLogsAsync(AITokenUsageDetailDto detail, int tenantId, long historyId)
        {
            using var db = new KevinDbContext();

            // 从消息存储还原该条回复对应的思考过程与工具调用（与聊天页展示同源）
            var storeRows = await db.Set<TAIChatMessageStore>()
                .AsNoTracking()
                .Where(t => t.IsDelete == false && t.TenantId == tenantId && t.AIChatHistorysId == historyId)
                .OrderBy(t => t.CreateTime).ThenBy(t => t.Id)
                .Select(t => new { t.Role, t.MessageText, t.SerializedMessage })
                .ToListAsync();
            if (storeRows.Count > 0)
            {
                var log = AIHistoryContentExtractor.Extract(
                    storeRows.Select(t => new AIHistoryContentExtractor.ExtractMessage(t.Role, t.MessageText, t.SerializedMessage)));
                detail.AIReasoningContent = log.Reasoning;
                detail.AIToolsContent = log.Tools;
            }

            // 绑定日志：知识库/网络搜索/系统提示词/文件内容（推荐问题为追问 JSON、群聊工具/思考日志已有专门展示区，均不重复列入）
            var bindLogs = await db.Set<TAIChatHistorysBindLog>()
                .AsNoTracking()
                .Where(t => t.IsDelete == false && t.TenantId == tenantId && t.AIChatHistorysId == historyId)
                .OrderBy(t => t.CreateTime).ThenBy(t => t.Id)
                .Select(t => new { LogType = (int)t.LogType, t.LogContent })
                .ToListAsync();

            // 消息存储未还原出日志时（如群聊将工具/思考日志落在绑定日志），回退取绑定日志中的对应记录
            if (string.IsNullOrEmpty(detail.AIReasoningContent))
            {
                detail.AIReasoningContent = bindLogs.FirstOrDefault(t => t.LogType == (int)AIChatHistorysBindLogEnums.ReasoningLog)?.LogContent;
            }
            if (string.IsNullOrEmpty(detail.AIToolsContent))
            {
                detail.AIToolsContent = bindLogs.FirstOrDefault(t => t.LogType == (int)AIChatHistorysBindLogEnums.ToolsLog)?.LogContent;
            }

            detail.BindLogs = bindLogs
                .Where(t => t.LogType != (int)AIChatHistorysBindLogEnums.RecommendQuestions
                    && t.LogType != (int)AIChatHistorysBindLogEnums.ToolsLog
                    && t.LogType != (int)AIChatHistorysBindLogEnums.ReasoningLog
                    && !string.IsNullOrWhiteSpace(t.LogContent))
                .Select(t => new AITokenUsageBindLogDto
                {
                    LogType = t.LogType,
                    LogContent = t.LogContent
                }).ToList();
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
        /// 按智能体绑定的会话模型反查模型名称（仅用于历史记录未落 ModelName 的旧数据回退）
        /// </summary>
        private async Task<Dictionary<long, string>> GetAppModelNameDictAsync(List<long> appIds)
        {
            var dict = new Dictionary<long, string>();
            if (appIds.Count == 0)
            {
                return dict;
            }
            var apps = await AIAppsRp.Query(isTenant: false, isDataPer: false)
                .Where(t => appIds.Contains(t.Id))
                .Select(t => new { t.Id, t.ChatModelID })
                .ToListAsync();
            var modelIds = apps.Select(t => (t.ChatModelID ?? "").ToTryInt64()).Where(t => t > 0).Distinct().ToList();
            if (modelIds.Count == 0)
            {
                return dict;
            }
            var models = await AIModelsRp.Query(isTenant: false, isDataPer: false)
                .Where(t => modelIds.Contains(t.Id))
                .Select(t => new { t.Id, t.ModelName })
                .ToListAsync();
            var modelDict = new Dictionary<long, string>();
            foreach (var model in models)
            {
                if (!string.IsNullOrWhiteSpace(model.ModelName))
                {
                    modelDict[model.Id] = model.ModelName.Trim();
                }
            }
            foreach (var app in apps)
            {
                var modelId = (app.ChatModelID ?? "").ToTryInt64();
                if (modelDict.TryGetValue(modelId, out var modelName))
                {
                    dict[app.Id] = modelName;
                }
            }
            return dict;
        }

        /// <summary>
        /// 当前租户模型单价表（按模型名称索引，同名取最近更新的一条）
        /// </summary>
        private async Task<Dictionary<string, ModelPrice>> GetModelPriceDictAsync(int tenantId)
        {
            var models = await AIModelsRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.TenantId == tenantId)
                .Select(t => new { t.ModelName, t.InputPricePerMillion, t.OutputPricePerMillion, t.CachedInputPricePerMillion, t.UpdateTime })
                .ToListAsync();
            var dict = new Dictionary<string, ModelPrice>(StringComparer.OrdinalIgnoreCase);
            foreach (var model in models.Where(t => !string.IsNullOrWhiteSpace(t.ModelName)).OrderBy(t => t.UpdateTime))
            {
                dict[model.ModelName.Trim()] = new ModelPrice
                {
                    Input = model.InputPricePerMillion,
                    Output = model.OutputPricePerMillion,
                    CachedInput = model.CachedInputPricePerMillion
                };
            }
            return dict;
        }

        private static string ResolveModelName(string? historyModelName, long? appId, Dictionary<long, string> appModelDict)
        {
            if (!string.IsNullOrWhiteSpace(historyModelName))
            {
                return historyModelName.Trim();
            }
            if (appId.HasValue && appModelDict.TryGetValue(appId.Value, out var appModelName))
            {
                return appModelName;
            }
            return "未知模型";
        }

        /// <summary>
        /// 预估费用（元）：未命中缓存的输入按输入单价、命中缓存部分按缓存单价（未配置缓存单价时按输入单价）、输出按输出单价
        /// </summary>
        private static decimal CalcCost(long inputTokens, long outputTokens, long cachedInputTokens, ModelPrice? price)
        {
            if (price == null || !price.HasPricing)
            {
                return 0;
            }
            var input = Math.Max(inputTokens, 0);
            var cached = Math.Clamp(cachedInputTokens, 0, input);
            var uncachedInput = input - cached;
            var cachedPrice = price.CachedInput > 0 ? price.CachedInput : price.Input;
            var cost = uncachedInput / 1_000_000m * price.Input
                       + cached / 1_000_000m * cachedPrice
                       + Math.Max(outputTokens, 0) / 1_000_000m * price.Output;
            return Math.Round(cost, 4, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// 缓存命中率（0-100，缓存命中 Token 计入输入 Token）
        /// </summary>
        private static double CalcCacheHitRate(long cachedInputTokens, long inputTokens)
        {
            if (inputTokens <= 0)
            {
                return 0;
            }
            var cached = Math.Clamp(cachedInputTokens, 0, inputTokens);
            return Math.Round(cached * 100d / inputTokens, 2);
        }

        private static UsageAccumulator GetBucket<TKey>(Dictionary<TKey, UsageAccumulator> map, TKey key) where TKey : notnull
        {
            if (!map.TryGetValue(key, out var acc))
            {
                acc = new UsageAccumulator();
                map[key] = acc;
            }
            return acc;
        }

        private sealed class ModelPrice
        {
            public decimal Input { get; init; }

            public decimal Output { get; init; }

            public decimal CachedInput { get; init; }

            public bool HasPricing => Input > 0 || Output > 0 || CachedInput > 0;
        }

        private sealed class TokenBucket
        {
            public int CallCount { get; private set; }

            public long InputTokens { get; private set; }

            public long OutputTokens { get; private set; }

            public long CachedInputTokens { get; private set; }

            public long TotalTokens { get; private set; }

            public void Add(long input, long output, long cached, long total, int count)
            {
                CallCount += count;
                InputTokens += input;
                OutputTokens += output;
                CachedInputTokens += cached;
                TotalTokens += total;
            }
        }

        /// <summary>
        /// 用量累加器：按模型分桶累计，费用按模型单价线性相加
        /// </summary>
        private sealed class UsageAccumulator
        {
            private Dictionary<string, TokenBucket> ByModel { get; } = new(StringComparer.Ordinal);

            public int CallCount => ByModel.Values.Sum(t => t.CallCount);

            public long InputTokens => ByModel.Values.Sum(t => t.InputTokens);

            public long OutputTokens => ByModel.Values.Sum(t => t.OutputTokens);

            public long CachedInputTokens => ByModel.Values.Sum(t => t.CachedInputTokens);

            public long TotalTokens => ByModel.Values.Sum(t => t.TotalTokens);

            public void Add(string modelName, long input, long output, long cached, long total, int count)
            {
                if (!ByModel.TryGetValue(modelName, out var bucket))
                {
                    bucket = new TokenBucket();
                    ByModel[modelName] = bucket;
                }
                bucket.Add(input, output, cached, total, count);
            }

            public decimal Cost(Dictionary<string, ModelPrice> priceDict)
            {
                return ByModel.Sum(kv => CalcCost(kv.Value.InputTokens, kv.Value.OutputTokens, kv.Value.CachedInputTokens, priceDict.GetValueOrDefault(kv.Key)));
            }

            public bool HasPricing(Dictionary<string, ModelPrice> priceDict)
            {
                return ByModel.Any(kv => priceDict.TryGetValue(kv.Key, out var price) && price.HasPricing);
            }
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
