using Common.Json;
using DocumentFormat.OpenXml.Wordprocessing;
using Hangfire;
using Hangfire.Storage;
using kevin.AI.AgentFramework.Const;
using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.Interfaces.Tasks;
using kevin.AI.AgentFramework.ScriptRunners;
using kevin.AI.AgentFramework.TextLimits;
using kevin.AI.AgentFramework.Tools;
using kevin.Domain.Entities.AI;
using kevin.Domain.EventBus;
using kevin.Domain.Events;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using Kevin.AI.Dto;
using Kevin.Common.Extension;
using Kevin.log4Net;
using Medallion.Threading;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace kevin.Application.Services.AI.Tools
{
    public class KevinAITasksService : BaseService, IKevinAITaskService
    {
        private readonly IRecurringJobManager _recurringJobManager;
        private readonly IBackgroundJobClient _backgroundJobClient;
        private readonly JobStorage _jobStorage;

        private readonly IMessageService _messageService;

        private readonly IAIAgentService _aIAgentService;
        private readonly IAIChatsRp aIChatsRp;
        private readonly IAIChatHistorysRp aIChatHistorysRp;
        private readonly IAIModelsRp _aIModelsRp;
        private readonly IAIPromptsRp _aIPromptsRp;
        private readonly IAIShareInfoService _aIShareInfoService;
        private readonly IAITaskConfigRp _aITaskConfigRp;
        private readonly IAITaskRunLogRp _aITaskRunLogRp;
        /// <summary>用户 AI 上下文服务：把个人中心的身份设定/用户偏好注入定时任务系统提示词</summary>
        private readonly IUserAIContextService _userAIContextService;
        private IDistributedLockProvider distLock { get; set; }

        public KevinAITasksService(IHttpContextAccessor _httpContextAccessor, IRecurringJobManager recurringJobManager, IBackgroundJobClient backgroundJobClient, JobStorage jobStorage, IMessageService messageService,
            IAIAgentService aIAgentService, IAIModelsRp aIModelsRp, IAIPromptsRp aIPromptsRp, IAIChatsRp aIChatsRp, IAIChatHistorysRp aIChatHistorysRp, IServiceProvider serviceProvider,
            IDistributedLockProvider distLock, IAIShareInfoService aIShareInfoService, IAITaskConfigRp aITaskConfigRp, IAITaskRunLogRp aITaskRunLogRp, IUserAIContextService userAIContextService) : base(_httpContextAccessor)
        {
            _serviceProvider = serviceProvider;
            _recurringJobManager = recurringJobManager;
            _backgroundJobClient = backgroundJobClient;
            _jobStorage = jobStorage; // 可通过 DI 注入；若为 null，会回退到 JobStorage.Current
            _messageService = messageService;
            _aIAgentService = aIAgentService;
            this._aIModelsRp = aIModelsRp;
            this._aIPromptsRp = aIPromptsRp;
            this.aIChatsRp = aIChatsRp;
            this.aIChatHistorysRp = aIChatHistorysRp;
            this.distLock = distLock;
            this._aIShareInfoService = aIShareInfoService;
            this._aITaskConfigRp = aITaskConfigRp;
            this._aITaskRunLogRp = aITaskRunLogRp;
            this._userAIContextService = userAIContextService;
        }

        /// <summary>
        /// 按 用户+名称 取任务配置（唯一键；忽略数据权限/租户过滤，调用方自行保证归属口径）
        /// </summary>
        private async Task<TAITaskConfig?> GetTaskConfigAsync(long userId, string name)
        {
            return await _aITaskConfigRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.UserId == userId && t.Name == name)
                .FirstOrDefaultAsync();
        }

        /// <summary>
        /// 新增或更新任务配置（TAITaskConfig 为任务权威注册表；Hangfire 侧只负责调度，暂停状态与恢复元数据都在这里）
        /// </summary>
        private async Task UpsertTaskConfigAsync(long userId, string name, string taskType, string cronExpression, DateTime? executeTime, string content, AIShareInfoDto taskdata, DateTime? startTime = null, DateTime? endTime = null)
        {
            var config = await GetTaskConfigAsync(userId, name);
            if (config == null)
            {
                config = new TAITaskConfig
                {
                    // 项目惯例：主键在应用层赋雪花id（全库统一，避免依赖单库自增）；CreateTime 同惯例手动赋值
                    Id = SnowflakeIdService.GetNextId(),
                    UserId = userId,
                    Name = name,
                    TaskType = taskType,
                    CronExpression = cronExpression ?? "",
                    ExecuteTime = executeTime,
                    StartTime = startTime,
                    EndTime = endTime,
                    TaskContent = content ?? "",
                    TaskData = taskdata?.ToJson() ?? "",
                    IsPaused = false,
                    CreateTime = DateTime.Now
                };
                _aITaskConfigRp.Add(config);
            }
            else
            {
                config.TaskType = taskType;
                config.CronExpression = cronExpression ?? "";
                config.ExecuteTime = executeTime;
                config.StartTime = startTime;
                config.EndTime = endTime;
                config.TaskContent = content ?? "";
                config.TaskData = taskdata?.ToJson() ?? config.TaskData;
                config.IsPaused = false; // 重新添加/更新即恢复
            }
            await _aITaskConfigRp.SaveChangesAsync();
        }

        /// <summary>
        /// 按落库配置注册周期性任务到 Hangfire（恢复/启动对账共用；taskdata 从配置 JSON 还原）
        /// </summary>
        private void RegisterCronJobFromConfig(TAITaskConfig config)
        {
            if (config.EndTime != null && config.EndTime <= DateTime.Now)
            {
                _recurringJobManager.RemoveIfExists(config.UserId + config.Name);
                return;
            }
            var taskdata = string.IsNullOrWhiteSpace(config.TaskData) ? new AIShareInfoDto() : config.TaskData.ToObject<AIShareInfoDto>() ?? new AIShareInfoDto();
            _recurringJobManager.AddOrUpdate<IKevinAITaskService>(
                recurringJobId: config.UserId + config.Name,
                (s) => s.RunTask(config.UserId.ToString(), config.Name, config.TaskContent, taskdata),
                config.CronExpression, new RecurringJobOptions
                {
                    TimeZone = TimeZoneInfo.Local,
                });
        }

        /// <summary>
        /// 按落库配置重新调度一次性任务（仅当执行时间在未来且 Hangfire 侧无同名未执行作业时才补排，双存储幂等）
        /// </summary>
        /// <returns>true=已补排；false=已过期或已存在未执行作业</returns>      
        private bool ScheduleOnceJobFromConfig(TAITaskConfig config, IDictionary<string, List<string>> onceJobIndex)
        {
            if (config.ExecuteTime == null || config.ExecuteTime <= DateTime.Now)
            {
                return false;
            }
            var key = config.UserId + "|" + config.Name;
            if (onceJobIndex != null && onceJobIndex.ContainsKey(key) && onceJobIndex[key].Count > 0)
            {
                return false; // Hangfire 侧已有同名未执行作业（Redis 持久化场景重启后仍在），不重复调度
            }
            var taskdata = string.IsNullOrWhiteSpace(config.TaskData) ? new AIShareInfoDto() : config.TaskData.ToObject<AIShareInfoDto>() ?? new AIShareInfoDto();
            _backgroundJobClient.Schedule<IKevinAITaskService>(
                (s) => s.RunTask(config.UserId.ToString(), config.Name, config.TaskContent, taskdata),
                DateTime.SpecifyKind(config.ExecuteTime.Value, DateTimeKind.Local));
            return true;
        }
        
        /// <summary>
        /// 按日期区间逐日注册 Hangfire 延迟作业（仅排未来时间点；existingLocalTimes 用于启动对账去重）
        /// </summary>
        private int ScheduleRangeJobs(long userId, string name, string content, AIShareInfoDto taskdata, DateTime start, DateTime end, IEnumerable<DateTime>? existingLocalTimes = null)
        {
            var existing = existingLocalTimes?.ToList() ?? new List<DateTime>();
            var now = DateTime.Now;
            var scheduled = 0;
            foreach (var occurrence in BuildRangeOccurrences(start, end))
            {
                if (occurrence <= now) continue;
                if (existing.Any(t => Math.Abs((t - occurrence).TotalSeconds) < 1)) continue;
                _backgroundJobClient.Schedule<IKevinAITaskService>(
                    (s) => s.RunTask(userId.ToString(), name, content, taskdata),
                    DateTime.SpecifyKind(occurrence, DateTimeKind.Local));
                scheduled++;
            }
            return scheduled;
        }
        
        /// <summary>
        /// 按落库配置重新排期日期区间任务（仅排未来时间点，恢复/启动对账共用）
        /// </summary>
        private int ScheduleRangeJobsFromConfig(TAITaskConfig config, IEnumerable<DateTime>? existingLocalTimes = null)
        {
            if (config.StartTime == null || config.EndTime == null) return 0;
            var taskdata = string.IsNullOrWhiteSpace(config.TaskData) ? new AIShareInfoDto() : config.TaskData.ToObject<AIShareInfoDto>() ?? new AIShareInfoDto();
            return ScheduleRangeJobs(config.UserId, config.Name, config.TaskContent, taskdata, config.StartTime.Value, config.EndTime.Value, existingLocalTimes);
        }
        
        /// <summary>
        /// 展开日期区间任务的每日执行时间点（开始日到结束日每天同一时刻，含首尾）
        /// </summary>
        private static IEnumerable<DateTime> BuildRangeOccurrences(DateTime start, DateTime end)
        {
            var timeOfDay = start.TimeOfDay;
            for (var date = start.Date; date <= end.Date; date = date.AddDays(1))
            {
                yield return date.Add(timeOfDay);
            }
        }
        
        /// <summary>
        /// 计算日期区间任务在指定时刻之后的下一个执行时间点，没有则返回 null
        /// </summary>
        private static DateTime? ComputeNextRangeOccurrence(DateTime start, DateTime end, DateTime now)
        {
            var timeOfDay = start.TimeOfDay;
            for (var date = start.Date; date <= end.Date; date = date.AddDays(1))
            {
                var occurrence = date.Add(timeOfDay);
                if (occurrence > now) return occurrence;
            }
            return null;
        }
        
        /// <summary>
        /// 建立当前 Scheduled 队列中 AI 任务作业的 (userId|name) -> 作业列表索引（含计划执行本地时间，供日期区间补排去重）
        /// </summary>
        private Dictionary<string, List<(string JobId, DateTime EnqueueAtLocal)>> IndexOnceJobDetails()
        {
            var index = new Dictionary<string, List<(string JobId, DateTime EnqueueAtLocal)>>(StringComparer.Ordinal);
            try
            {
                var storage = _jobStorage ?? JobStorage.Current;
                if (storage == null) return index;
                foreach (var t in storage.GetMonitoringApi().ScheduledJobs(0, int.MaxValue))
                {
                    if (t.Value?.Job?.Type != typeof(IKevinAITaskService)) continue;
                    var args = t.Value.Job.Args;
                    if (args.Count < 2) continue;
                    var key = args[0]?.ToString() + "|" + args[1]?.ToString();
                    if (!index.TryGetValue(key, out var list))
                    {
                        index[key] = list = new List<(string, DateTime)>();
                    }
                    list.Add((t.Key, t.Value.EnqueueAt.ToLocalTime()));
                }
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn("扫描 Scheduled 队列失败（不影响周期性任务对账）：" + ex.Message);
            }
            return index;
        }

        /// <summary>
        /// 启动对账：以 TAITaskConfig 为权威源，把任务状态同步到 Hangfire。
        /// <para>双存储兼容：内存存储重启后作业全丢（由本方法重建）；Redis 持久化存储作业仍在（AddOrUpdate 幂等重放等于 no-op，一次性任务先扫 Scheduled 队列去重防双排）。</para>
        /// <para>暂停任务一律 RemoveIfExists/删除作业，确保任何存储下都不会复活。</para>
        /// </summary>
        public async Task<string> ReconcileTasksFromConfigAsync()
        {
            var configs = await _aITaskConfigRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false)
                .ToListAsync();
            // 一次性/按日期区间任务：一次 O(N) 扫描 Scheduled 队列建立 (userId|name) -> 作业列表索引（含计划时间），避免逐任务全量扫描
            var onceJobDetails = IndexOnceJobDetails();
            var onceJobIndex = onceJobDetails.ToDictionary(k => k.Key, v => v.Value.Select(x => x.JobId).ToList());
            var registered = 0; var removed = 0; var rescheduled = 0;
            foreach (var config in configs)
            {
                try
                {
                    if (config.TaskType == "cron")
                    {
                        if (config.IsPaused || (config.EndTime != null && config.EndTime <= DateTime.Now))
                        {
                            _recurringJobManager.RemoveIfExists(config.UserId + config.Name);
                            removed++;
                        }
                        else
                        {
                            RegisterCronJobFromConfig(config);
                            registered++;
                        }
                    }
                    else if (config.TaskType == "range")
                    {
                        if (config.IsPaused)
                        {
                            foreach (var jobId in GetOnceJobIds(config.UserId, config.Name, onceJobIndex))
                            {
                                _backgroundJobClient.Delete(jobId);
                            }
                            removed++;
                        }
                        else
                        {
                            var key = config.UserId + "|" + config.Name;
                            var existingTimes = onceJobDetails.TryGetValue(key, out var jobs) ? jobs.Select(x => x.EnqueueAtLocal) : null;
                            rescheduled += ScheduleRangeJobsFromConfig(config, existingTimes);
                        }
                    }
                    else
                    {
                        if (config.IsPaused)
                        {
                            foreach (var jobId in GetOnceJobIds(config.UserId, config.Name, onceJobIndex))
                            {
                                _backgroundJobClient.Delete(jobId);
                            }
                            removed++;
                        }
                        else if (ScheduleOnceJobFromConfig(config, onceJobIndex))
                        {
                            rescheduled++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogHelper.logger.Error($"自动任务启动对账失败：userId={config.UserId} name={config.Name}，异常信息：{ex.Message}", ex);
                }
            }
            var msg = $"自动任务启动对账完成：注册周期性 {registered}，补排一次性 {rescheduled}，清理(含暂停) {removed}，配置总数 {configs.Count}";
            LogHelper.logger.Info(msg);
            return msg;
        }

        /// <summary>
        /// 任务注册/移除/暂停/恢复后立即失效索引缓存，避免 30 秒内列表显示陈旧的下次执行时间
        /// </summary>
        private void InvalidateRecurringIndexCache()
        {
            lock (RecurringIndexLock)
            {
                _recurringIndexCacheTime = DateTime.MinValue;
            }
        }

        private static readonly object RecurringIndexLock = new object();
        private static Dictionary<string, RecurringJobDto>? _recurringIndexCache;
        private static DateTime _recurringIndexCacheTime = DateTime.MinValue;
        private const int RecurringIndexCacheTtlSeconds = 30;

        /// <summary>
        /// 读取全部 RecurringJob 并按 jobId 建索引（30 秒进程级缓存）。
        /// GetRecurringJobs 是 Hangfire 全量读取（无前缀查询能力），数千任务时单次可达秒级，缓存是列表接口保持毫秒级响应的关键
        /// </summary>
        private Dictionary<string, RecurringJobDto> GetRecurringIndexCached()
        {
            lock (RecurringIndexLock)
            {
                if (_recurringIndexCache != null && (DateTime.Now - _recurringIndexCacheTime).TotalSeconds < RecurringIndexCacheTtlSeconds)
                {
                    return _recurringIndexCache;
                }
                var storage = _jobStorage ?? JobStorage.Current;
                var dict = new Dictionary<string, RecurringJobDto>(StringComparer.Ordinal);
                if (storage != null)
                {
                    dict = storage.GetConnection().GetRecurringJobs()
                        .GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First());
                }
                _recurringIndexCache = dict;
                _recurringIndexCacheTime = DateTime.Now;
                return dict;
            }
        }

        /// <summary>
        /// 建立当前 Scheduled 队列中 AI 任务作业的 (userId|name) -> jobIds 索引（一次全量扫描）
        /// </summary>
        private Dictionary<string, List<string>> IndexOnceJobs()
        {
            var index = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            try
            {
                var storage = _jobStorage ?? JobStorage.Current;
                if (storage == null) return index;
                foreach (var t in storage.GetMonitoringApi().ScheduledJobs(0, int.MaxValue))
                {
                    if (t.Value?.Job?.Type != typeof(IKevinAITaskService)) continue;
                    var args = t.Value.Job.Args;
                    if (args.Count < 2) continue;
                    var key = args[0]?.ToString() + "|" + args[1]?.ToString();
                    if (!index.TryGetValue(key, out var list))
                    {
                        index[key] = list = new List<string>();
                    }
                    list.Add(t.Key);
                }
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn("启动对账扫描 Scheduled 队列失败（不影响周期性任务对账）：" + ex.Message);
            }
            return index;
        }

        /// <summary>
        /// 从索引取指定用户+名称的一次性作业 jobIds
        /// </summary>
        private List<string> GetOnceJobIds(long userId, string name, Dictionary<string, List<string>> onceJobIndex)
        {
            return onceJobIndex.TryGetValue(userId + "|" + name, out var list) ? list : new List<string>();
        }
        public static bool IsValidCronExpression(string cronExpression)
        {
            if (string.IsNullOrWhiteSpace(cronExpression))
                return false;

            // 匹配 5 位（分 时 日 月 周）或 6 位（秒 分 时 日 月 周）
            // 允许数字、*、?、-、,、/、L、W、# 等特殊字符
            string pattern = @"^(\S+\s){4,5}\S+$";
            if (!Regex.IsMatch(cronExpression.Trim(), pattern))
                return false;

            // 简单检查字段数量
            var fields = cronExpression.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 5 || fields.Length > 7)
                return false;

            return true;
        }
        public async Task<string> AddOrUpdateCronTask(
            [Description("可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结")] string name,
            [Description("可传入具体的任务内容（禁止传入自动任务相关词汇，只能传入任务步骤！！！）。 比如：第一步：搜索并总结AI领域的热门资讯，包括技术突破、产品发布、行业动态等，第二步：生成总结报告为MkD格式")] string content,
            [Description("cron表达式：用于定义任务的执行周期，不可为空 比如用户需要每六分钟执行一次则传入：0 0/6 0/1 * * ?  ")] string cronExpression,
            [Description("可选：生效开始日期，格式 yyyy-MM-dd，如 2026-01-01；和 endDate 同时留空表示立即生效且长期有效")] string startDate = "",
            [Description("可选：生效结束日期，格式 yyyy-MM-dd，如 2026-03-31；填写后结束日期当天结束后自动停止执行；留空表示长期有效")] string endDate = "")
        {
            try
            {
                var userId = CurrentUser.UserId;
                if (userId <= 0)
                {
                    userId = _aIShareInfoService.GetData().UserId;
                }
                if (IsAnyTaskRunning(userId))
                {
                    return "添加或更新定时任务失败：您有自动任务正在执行中，请等待执行完成后再操作";
                }
                if (content.Contains(name))
                {
                    return "添加或更新定时任务失败：" + name + content + cronExpression + "，异常信息：cronExpression格式错误";
                }
                //校验cronExpression
                if (IsValidCronExpression(cronExpression) == false)
                {
                    return "添加或更新定时任务失败：" + name + content + cronExpression + "，异常信息：cronExpression格式错误";
                }
                var validityError = ParseCronValidity(startDate, endDate, out var validStart, out var validEnd);
                if (validityError != null)
                {
                    return "添加或更新定时任务失败：" + name + "，异常信息：" + validityError;
                }
               
                _recurringJobManager.AddOrUpdate<IKevinAITaskService>(
                         recurringJobId: userId + name,      // 唯一的 ID，用于后续修改或删除
                         (s) => s.RunTask(userId.ToString(), name, content, _aIShareInfoService.GetData()),    // 要执行的任务
                         cronExpression, new RecurringJobOptions
                         {
                             TimeZone = TimeZoneInfo.Local,        // 指定时区（默认UTC）
                         }
                     );
                await UpsertTaskConfigAsync(userId, name, "cron", cronExpression, null, content, _aIShareInfoService.GetData(), validStart, validEnd);
                InvalidateRecurringIndexCache();
                var validMsg = validStart == null && validEnd == null
                    ? "，长期有效"
                    : "，生效期：" + validStart!.Value.ToString("yyyy-MM-dd") + " 至 " + validEnd!.Value.ToString("yyyy-MM-dd");
                return "添加或更新定时任务成功：" + name + content + cronExpression + validMsg;
            }
            catch (Exception ex)
            {

                return "添加或更新定时任务失败：" + name + content + cronExpression + "，异常信息：" + ex.Message;
            }

        }

        /// <summary>
        /// 创建或更新按日期区间执行的自动任务（仅在这些日期内每天指定时间执行，结束日期后自动停止）；同名覆盖旧任务（兼容原为周期性/一次性/按日期任务）
        /// </summary>
        public async Task<string> AddOrUpdateRangeTask(
            [Description("可传入具体的任务名称，不可为空 比如：下周一到周四早八资讯总结，同名重复添加会覆盖旧任务等同于更新")] string name,
            [Description("可传入具体的任务内容（禁止传入自动任务相关词汇，只能传入任务步骤！！！）。 比如：第一步：搜索并总结AI领域的热门资讯，包括技术突破、产品发布、行业动态等，第二步：生成总结报告为MkD格式")] string content,
            [Description("开始日期，格式 yyyy-MM-dd，不可为空，如 2026-12-28（需晚于当前时间）")] string startDate,
            [Description("结束日期，格式 yyyy-MM-dd，不可为空，如 2026-12-31（不早于开始日期）")] string endDate,
            [Description("每天执行时间，格式 HH:mm，不可为空，如 08:00")] string dailyTime)
        {
            try
            {
                var userId = CurrentUser.UserId;
                if (userId <= 0)
                {
                    userId = _aIShareInfoService.GetData().UserId;
                }
                if (IsAnyTaskRunning(userId))
                {
                    return "添加或更新按日期任务失败：您有自动任务正在执行中，请等待执行完成后再操作";
                }
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(content))
                {
                    return "添加或更新按日期任务失败：任务名称和任务内容不能为空";
                }
                if (string.IsNullOrWhiteSpace(dailyTime))
                {
                    return "添加或更新按日期任务失败：" + name + "，异常信息：每天执行时间不能为空，请使用格式如：08:00";
                }
                var start = TryParseExecuteTime(startDate?.Trim() + " " + dailyTime.Trim());
                var end = TryParseExecuteTime(endDate?.Trim() + " " + dailyTime.Trim());
                var rangeError = ValidateRangePlan(start, end, out var rangeStart, out var rangeEnd);
                if (rangeError != null)
                {
                    return "添加或更新按日期任务失败：" + name + "，异常信息：" + rangeError;
                }
                var existing = await GetTaskConfigAsync(userId, name);
                // 先记录同名旧的一次性/按日期未执行作业，待新作业注册成功后再清理
                var oldScheduledJobIds = existing == null || existing.TaskType == "cron"
                    ? new List<string>()
                    : GetMyOnceJobs(userId.ToString(), name).Select(t => t.Key).ToList();
                if (existing != null && existing.TaskType == "cron")
                {
                    _recurringJobManager.RemoveIfExists(userId + name);
                }
                var taskdata = _aIShareInfoService.GetData();
                ScheduleRangeJobs(userId, name, content, taskdata, rangeStart, rangeEnd);
                await UpsertTaskConfigAsync(userId, name, "range", "", null, content, taskdata, rangeStart, rangeEnd);
                foreach (var jobId in oldScheduledJobIds)
                {
                    _backgroundJobClient.Delete(jobId);
                }
                InvalidateRecurringIndexCache();
                var totalDays = (int)(rangeEnd.Date - rangeStart.Date).TotalDays + 1;
                return "添加或更新按日期任务成功：" + name + "，执行区间：" + rangeStart.ToString("yyyy-MM-dd") + " 至 " + rangeEnd.ToString("yyyy-MM-dd") + " 每天 " + rangeStart.ToString("HH:mm") + "，共 " + totalDays + " 次，结束日期后自动停止";
            }
            catch (Exception ex)
            {
                return "添加或更新按日期任务失败：" + name + "，异常信息：" + ex.Message;
            }
        }

        /// <summary>
        /// 当前用户是否有自动任务正在执行（Hangfire Processing 队列存在该用户的 RunTask 作业）
        /// </summary>
        private bool IsAnyTaskRunning(long userId)
        {
            var storage = _jobStorage ?? JobStorage.Current;
            if (storage == null) return false;
            try
            {
                return storage.GetMonitoringApi().ProcessingJobs(0, int.MaxValue)
                    .Any(t => t.Value?.Job?.Type == typeof(IKevinAITaskService)
                        && t.Value.Job.Args.FirstOrDefault()?.ToString() == userId.ToString());
            }
            catch
            {
                // 监控接口异常时放行，避免把写操作卡死
                return false;
            }
        }

        /// <summary>
        /// 获取当前用户的未执行一次性任务（Scheduled 状态延迟作业），可按任务名称过滤
        /// RunTask 参数顺序：[0]=userId [1]=taskName [2]=taskContent [3]=taskdata
        /// </summary>
        private List<KeyValuePair<string, Hangfire.Storage.Monitoring.ScheduledJobDto>> GetMyOnceJobs(string userId, string? name = null)
        {
            var storage = _jobStorage ?? JobStorage.Current;
            if (storage == null)
            {
                return new List<KeyValuePair<string, Hangfire.Storage.Monitoring.ScheduledJobDto>>();
            }
            return storage.GetMonitoringApi().ScheduledJobs(0, int.MaxValue)
                .Where(t => t.Value?.Job?.Type == typeof(IKevinAITaskService)
                    && t.Value.Job.Args.FirstOrDefault()?.ToString() == userId
                    && (name == null || (t.Value.Job.Args.Count > 1 && t.Value.Job.Args[1]?.ToString() == name)))
                .ToList();
        }

        /// <summary>
        /// 创建一次性任务：在指定的未来时间点执行一次后自动结束，不会重复执行，也无需移除；同名的未执行一次性任务会被覆盖（等同于更新执行时间）
        /// </summary>
        /// <param name="name">任务名称</param>
        /// <param name="content">任务内容</param>
        /// <param name="executeTime">执行时间点字符串，支持多种格式：yyyy-MM-dd HH:mm、yyyy-MM-dd HH:mm:ss、ISO 8601</param>
        /// <returns></returns>
        public async Task<string> AddOnceTask(
            [Description("可传入具体的任务名称，不可为空 比如：明天上午九点总结AI热门资讯，同名重复添加会覆盖旧任务等同于更新执行时间")] string name,
            [Description("可传入具体的任务内容（禁止传入自动任务相关词汇，只能传入任务步骤！！！）。 比如：第一步：搜索并总结AI领域的热门资讯，包括技术突破、产品发布、行业动态等，第二步：生成总结报告为MkD格式")] string content,
            [Description("执行时间点字符串，不可为空，必须是未来的时间。支持格式：yyyy-MM-dd HH:mm，yyyy-MM-dd HH:mm:ss，ISO 8601。例如：2026-08-27 09:00")] string executeTime)
        {
            try
            {
                var userId = CurrentUser.UserId;
                if (userId <= 0)
                {
                    userId = _aIShareInfoService.GetData().UserId;
                }
                if (IsAnyTaskRunning(userId))
                {
                    return "添加一次性任务失败：您有自动任务正在执行中，请等待执行完成后再操作";
                }
                // 解析执行时间字符串，支持多种格式
                if (string.IsNullOrWhiteSpace(executeTime))
                {
                    return "添加一次性任务失败：" + name + "，异常信息：执行时间不能为空，请传入未来的时间点，格式如：2026-08-27 09:00";
                }
                string[] formats = { "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ssZ", "o" };
                if (!DateTime.TryParseExact(executeTime.Trim(), formats, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsedTime)
                    && !DateTime.TryParse(executeTime.Trim(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out parsedTime))
                {
                    return "添加一次性任务失败：" + name + "，异常信息：执行时间格式无法识别，请使用格式如：2026-08-27 09:00 或 2026-08-27 09:00:00";
                }
                parsedTime = DateTime.SpecifyKind(parsedTime, DateTimeKind.Local);
                //校验执行时间必须在未来
                if (parsedTime <= DateTime.Now)
                {
                    return "添加一次性任务失败：" + name + " " + content + " " + parsedTime.ToString("yyyy-MM-dd HH:mm") + "，异常信息：执行时间必须大于当前时间，如果要立即执行请使用 TriggerCronTask";
                }
                // 同名一次性任务视为"更新"：先移除旧的未执行任务再创建，与 AddOrUpdateCronTask 的同名覆盖语义保持一致
                var updateCount = 0;
                foreach (var job in GetMyOnceJobs(userId.ToString(), name))
                {
                    if (_backgroundJobClient.Delete(job.Key))
                    {
                        updateCount++;
                    }
                }
                //使用 Hangfire 延迟作业（Scheduled Job）在指定时间点执行一次，执行完后 Hangfire 自动结束该任务，无需重复也无需移除
                _backgroundJobClient.Schedule<IKevinAITaskService>(
                         (s) => s.RunTask(userId.ToString(), name, content, _aIShareInfoService.GetData()),    // 要执行的任务
                         parsedTime      // 指定本地时区的执行时间点
                     );
                await UpsertTaskConfigAsync(userId, name, "once", "", parsedTime, content, _aIShareInfoService.GetData());
                var updateMsg = updateCount > 0 ? $"，已覆盖同名旧任务 {updateCount} 个（等同更新执行时间）" : "";
                return "添加一次性任务成功：" + name + "，执行时间：" + parsedTime.ToString("yyyy-MM-dd HH:mm") + updateMsg + "，该任务将在指定时间点执行一次后自动结束";
            }
            catch (Exception ex)
            {
                return "添加一次性任务失败：" + name + " " + content + " " + executeTime + "，异常信息：" + ex.Message;
            }
        }

        public async Task<List<string>> GetTaskList()
        {
            try
            {
                var userId = CurrentUser.UserId;
                if (userId <= 0)
                {
                    userId = _aIShareInfoService.GetData().UserId;
                }
                // 优先使用注入的 JobStorage；若未注入则回退到静态 JobStorage.Current（需确保已初始化）
                var storage = _jobStorage ?? JobStorage.Current;
                if (storage == null)
                {
                    throw new UserFriendlyException("查询任务列表失败：Hangfire JobStorage 未初始化");
                }

                var connection = storage.GetConnection();
                var recurringJobs = connection.GetRecurringJobs(); // 返回 IList<RecurringJobDto>
                // 一次性/按日期/周期任务配置统一加载：周期任务补充生效期展示，一次性/按日期任务按配置归并展示
                var taskConfigs = await _aITaskConfigRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.IsDelete == false && t.UserId == userId)
                    .Select(t => new { t.Name, t.TaskType, t.StartTime, t.EndTime })
                    .ToListAsync();
                var configMap = taskConfigs.GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.First());
                var result = recurringJobs.Where(t => t.Id.StartsWith(userId.ToString())).Select(r =>
                {
                    var taskName = r.Id.Replace(userId.ToString(), "");
                    var next = r.NextExecution?.ToLocalTime().ToString("u") ?? "null";
                    var last = r.LastExecution?.ToLocalTime().ToString("u") ?? "null";
                    configMap.TryGetValue(taskName, out var cfg);
                    var validText = cfg == null
                        ? ""
                        : (cfg.StartTime == null && cfg.EndTime == null
                            ? " | Valid:长期有效"
                            : " | Valid:" + (cfg.StartTime?.ToString("yyyy-MM-dd") ?? "立即生效") + " 至 " + (cfg.EndTime?.ToString("yyyy-MM-dd") ?? "长期"));
                    return $"name:{taskName} | Type:周期性任务 | Cron:{r.Cron}{validText} | Next:{next} | Last:{last} | TimeZone:{r.TimeZoneId}";
                }).ToList();
                // 查询一次性/按日期区间任务（Scheduled 状态的延迟作业，执行完后会自动结束不再列表中）
                var scheduledGroups = GetMyOnceJobs(userId.ToString())
                    .GroupBy(t =>
                    {
                        var args = t.Value.Job.Args;
                        return args.Count > 1 ? args[1]?.ToString() ?? "" : "";
                    });
                foreach (var group in scheduledGroups)
                {
                    var taskName = group.Key;
                    configMap.TryGetValue(taskName, out var cfg);
                    if (cfg != null && cfg.TaskType == "range" && cfg.StartTime != null && cfg.EndTime != null)
                    {
                        // 按日期任务：多次作业合并为一条展示，便于 AI 了解完整区间并修改
                        var nextLocal = group.Min(t => t.Value.EnqueueAt).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
                        result.Add($"name:{taskName} | Type:按日期任务 | Range:{cfg.StartTime.Value:yyyy-MM-dd} 至 {cfg.EndTime.Value:yyyy-MM-dd} 每天 {cfg.StartTime.Value:HH:mm} | Next:{nextLocal} | 待执行次数:{group.Count()}");
                        continue;
                    }
                    foreach (var job in group)
                    {
                        var executeAt = job.Value.EnqueueAt.ToLocalTime().ToString("u");
                        result.Add($"name:{taskName} | Cron:一次性任务 | Next:{executeAt} | JobId:{job.Key}");
                    }
                }
                return result;
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("查询任务列表失败：" + ex.Message, ex);
                throw new UserFriendlyException("查询任务列表失败：异常信息：" + ex.Message);
            }


        }

        /// <summary>
        /// AI 工具：移除任务（失败时返回字符串提示，不抛异常）
        /// </summary>
        public async Task<string> AiRemoveCronTask([Description("name：可传入具体的任务名称，不可为空（同时兼容周期性任务、一次性任务和按日期任务） 比如：每六分钟AI热门资讯总结")][Required] string name)
        {
            try
            {
                return await RemoveCronTask(name);
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// AI 工具：立即触发某个任务一次（失败时返回字符串提示，不抛异常）
        /// </summary>
        public async Task<string> AiTriggerCronTask([Description("name：可传入具体的任务名称，不可为空（同时兼容周期性任务、一次性任务和按日期任务） 比如：每六分钟AI热门资讯总结")][Required] string name)
        {
            try
            {
                return await TriggerCronTask(name);
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// AI 工具：获取我的所有任务列表（失败时返回包含错误文案的列表，不抛异常）
        /// </summary>
        public async Task<List<string>> AiGetTaskList()
        {
            try
            {
                return await GetTaskList();
            }
            catch (Exception ex)
            {
                return new List<string> { ex.Message };
            }
        }

        public async Task<string> RemoveCronTask([Description("name：可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结（同时兼容周期性任务和一次性任务，已执行完成的一次性任务会自动结束无需移除）")] string name)
        {
            try
            {
                var userId = CurrentUser.UserId;
                if (userId <= 0)
                {
                    userId = _aIShareInfoService.GetData().UserId;
                }

                if (IsAnyTaskRunning(userId))
                {
                    throw new UserFriendlyException("移除定时任务失败：您有自动任务正在执行中，请等待执行完成后再操作");
                }
                // 1. 移除同名周期性任务（如存在，不存在也不抛异常）
                _recurringJobManager.RemoveIfExists(userId + name);
                // 2. 移除同名未执行的一次性任务（Scheduled 状态延迟作业）
                var onceRemoved = 0;
                foreach (var job in GetMyOnceJobs(userId.ToString(), name))
                {
                    if (_backgroundJobClient.Delete(job.Key))
                    {
                        onceRemoved++;
                    }
                }
                var onceMsg = onceRemoved > 0 ? $"，并移除了 {onceRemoved} 个同名未执行的一次性任务" : "";
                // 3. 软删任务配置（TAITaskConfig 为权威注册表，删除即从管理端列表消失且启动对账不再重建）
                var config = await GetTaskConfigAsync(userId, name);
                if (config != null)
                {
                    config.IsDelete = true;
                    config.DeleteTime = DateTime.Now;
                    await _aITaskConfigRp.SaveChangesAsync();
                }
                InvalidateRecurringIndexCache();
                return "移除任务成功：" + name + onceMsg + "（注：已执行完成的一次性任务会自动结束，无需移除）";
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("移除定时任务失败：" + name + "，异常信息：" + ex.Message, ex);
                throw new UserFriendlyException("移除定时任务失败：" + name + "，异常信息：" + ex.Message);
            }

        }

        public async Task<string> TriggerCronTask([Description("name：可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结（同时兼容周期性任务和一次性任务）")] string name)
        {
            try
            {
                var userId = CurrentUser.UserId;
                if (userId <= 0)
                {
                    userId = _aIShareInfoService.GetData().UserId;
                }
                var config = await GetTaskConfigAsync(userId, name);
                // 0. 周期性任务：校验暂停状态与生效期（生效期外不允许手动执行）
                if (config != null && config.TaskType == "cron")
                {
                    if (config.IsPaused)
                    {
                        throw new UserFriendlyException("执行任务失败：" + name + "，任务处于暂停状态，请先恢复后再执行");
                    }
                    if (config.EndTime != null && config.EndTime <= DateTime.Now)
                    {
                        throw new UserFriendlyException("执行任务失败：" + name + "，该任务生效期已结束（结束时间已过），如需继续执行请编辑任务调整生效结束日期");
                    }
                    if (config.StartTime != null && config.StartTime > DateTime.Now)
                    {
                        throw new UserFriendlyException("执行任务失败：" + name + "，该任务尚未到生效开始时间（" + config.StartTime.Value.ToString("yyyy-MM-dd HH:mm") + "）");
                    }
                }
                // 1. 日期区间任务：立即执行一次（Enqueue 临时作业，不影响已排期的每日执行时间点）
                if (config != null && config.TaskType == "range")
                {
                    if (config.IsPaused)
                    {
                        throw new UserFriendlyException("执行任务失败：" + name + "，任务处于暂停状态，请先恢复后再执行");
                    }
                    if (config.EndTime != null && config.EndTime <= DateTime.Now)
                    {
                        throw new UserFriendlyException("执行任务失败：" + name + "，该按日期任务已结束（结束时间已过），如需再次执行请重新创建同名任务");
                    }
                    var rangeTaskdata = string.IsNullOrWhiteSpace(config.TaskData) ? new AIShareInfoDto() : config.TaskData.ToObject<AIShareInfoDto>() ?? new AIShareInfoDto();
                    _backgroundJobClient.Enqueue<IKevinAITaskService>((s) => s.RunTask(userId.ToString(), name, config.TaskContent, rangeTaskdata));
                    return "执行任务成功：" + name + "，按日期任务已立即触发（不影响已排期的执行时间）";
                }
                var triggered = new List<string>();
                // 1. 立即触发同名未执行的一次性任务（Scheduled 状态延迟作业，Requeue 后立即执行且不会再在原定时间重复执行）
                foreach (var job in GetMyOnceJobs(userId.ToString(), name))
                {
                    if (_backgroundJobClient.Requeue(job.Key))
                    {
                        triggered.Add($"一次性任务(JobId:{job.Key})已立即触发");
                    }
                }
                // 2. 触发同名周期性任务——先确认作业真实存在再 Trigger：
                // RecurringJobManager.Trigger 对不存在的 jobId 是空操作且不抛异常，无条件报成功会让"已执行完的一次性任务"也能返回成功（误导用户）
                var recurringJobId = userId + name;
                if (GetRecurringIndexCached().ContainsKey(recurringJobId))
                {
                    _recurringJobManager.Trigger(recurringJobId);
                    triggered.Add("周期性任务已触发");
                }
                if (triggered.Count == 0)
                {
                    // 无任何作业可触发时给出精确原因，避免"假成功"
                    if (config != null && config.TaskType == "once" && config.IsPaused)
                    {
                        throw new UserFriendlyException("执行任务失败：" + name + "，任务处于暂停状态，请先恢复后再执行");
                    }
                    if (config != null && config.TaskType == "once" && config.ExecuteTime != null && config.ExecuteTime <= DateTime.Now)
                    {
                        throw new UserFriendlyException("执行任务失败：" + name + "，该一次性任务已执行结束（执行一次后自动归档），如需再次执行请重新创建同名任务");
                    }
                    throw new UserFriendlyException("执行任务失败：" + name + "，未找到该名称的未执行任务，可先通过 GetTaskList 查询任务列表确认任务名称");
                }
                // 3. 手动触发一次性任务成功后：把 ExecuteTime 置为触发时刻（视为已执行归档），
                // 让任务从管理端列表消失，避免"作业已被消耗但任务还挂在列表里"的幽灵状态误导用户反复点击
                var triggeredConfig = await GetTaskConfigAsync(userId, name);
                if (triggeredConfig != null && triggeredConfig.TaskType == "once")
                {
                    // 同样用原子 UPDATE：RunTask 收尾写 LastRunTime 与此处归档写 ExecuteTime 互相都是并发写，
                    // 变更跟踪 + 乐观令牌会互相撞出 0 行异常
                    await _aITaskConfigRp.Query(isDataPer: false, isTenant: false)
                        .Where(t => t.Id == triggeredConfig.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(c => c.ExecuteTime, DateTime.Now));
                }
                return "执行任务成功：" + name + "，" + string.Join("；", triggered);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("执行定时任务失败：" + name + "，异常信息：" + ex.Message, ex);
                throw new UserFriendlyException("执行定时任务失败：" + name + "，异常信息：" + ex.Message);
            }
        }

        /// <summary>
        /// 管理端：分页查询当前用户的任务（权威源 TAITaskConfig；Hangfire 仅补充周期任务的下次/上次执行时间，O(页大小) 而非 O(全量任务)）
        /// </summary>
        public async Task<dtoAITaskPage> GetMyTaskPage(dtoAITaskPagePar par)
        {
            // 管理端纯 HTTP 请求用 CurrentUser（AIShareInfoService 仅用于 AI 工具调用场景）
            var userId = CurrentUser?.UserId ?? 0;
            if (userId <= 0)
            {
                userId = _aIShareInfoService.GetData().UserId;
            }
            if (userId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作自动任务");
            }
            par ??= new dtoAITaskPagePar();
            if (par.pageSize <= 0) par.pageSize = 20;
            if (par.pageNum <= 0) par.pageNum = 1;
            var now = DateTime.Now;
            var query = _aITaskConfigRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.UserId == userId);
            // 一次性任务执行结束后保留在列表：状态标记为已执行，执行记录仍可按任务主键查看
            if (!string.IsNullOrWhiteSpace(par.searchKey))
            {
                query = query.Where(t => t.Name.Contains(par.searchKey.Trim()));
            }
            if (string.Equals(par.state, "paused", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(t => t.IsPaused);
            }
            else if (string.Equals(par.state, "running", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(t => t.IsPaused == false);
            }
            var result = new dtoAITaskPage
            {
                total = await query.CountAsync(),
                list = new List<dtoAITaskItem>()
            };
            var pageData = await query
                .OrderByDescending(t => t.CreateTime)
                .Skip((par.pageNum - 1) * par.pageSize)
                .Take(par.pageSize)
                .ToListAsync();
            // 仅对当页周期性任务补充调度信息；暂停任务 Hangfire 侧无作业，显示空。
            // GetRecurringJobs 是 O(全量任务) 读取（内存存储 3000 任务实测 ~0.9s），加 30 秒进程级缓存避免列表页反复全量读取
            Dictionary<string, RecurringJobDto> recurringIndex;
            try
            {
                recurringIndex = GetRecurringIndexCached();
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn("任务列表读取 Hangfire 调度信息失败（仅展示落库信息）：" + ex.Message);
                recurringIndex = new Dictionary<string, RecurringJobDto>();
            }
            foreach (var config in pageData)
            {
                // 从 AI 上下文快照解析绑定智能体ID（供前端回显智能体名称）
                long appId = 0;
                try
                {
                    appId = (string.IsNullOrWhiteSpace(config.TaskData) ? null : config.TaskData.ToObject<AIShareInfoDto>())?.AIAppsId ?? 0;
                }
                catch (Exception ex)
                {
                    LogHelper.logger.Warn("任务列表解析 AI 上下文快照失败（智能体列展示为空）：" + config.Name + "，" + ex.Message);
                }
                var isRange = config.TaskType == "range";
                var isCron = config.TaskType == "cron";
                var isRangeEnded = isRange && config.EndTime != null && config.EndTime <= now;
                var isCronEnded = isCron && config.EndTime != null && config.EndTime <= now;
                var hasEffectivePeriod = isRange || isCron;
                var item = new dtoAITaskItem
                {
                    id = config.Id,
                    name = config.Name,
                    appId = appId,
                    taskType = config.TaskType,
                    cron = config.TaskType == "cron" ? config.CronExpression : (isRange ? "按日期任务" : "一次性任务"),
                    startTime = hasEffectivePeriod ? FormatDisplayTime(config.StartTime, isUtcSource: false) : "",
                    endTime = hasEffectivePeriod ? FormatDisplayTime(config.EndTime, isUtcSource: false) : "",
                    content = config.TaskContent,
                    isPaused = config.IsPaused,
                    isExecuted = (config.TaskType == "once" && !config.IsPaused && config.ExecuteTime != null && config.ExecuteTime <= now) || ((isRangeEnded || isCronEnded) && !config.IsPaused),
                    last = FormatDisplayTime(config.LastRunTime, isUtcSource: false),
                    timeZone = TimeZoneInfo.Local.Id
                };
                if (config.TaskType == "once")
                {
                    item.next = FormatDisplayTime(config.ExecuteTime, isUtcSource: false);
                }
                else if (isRange)
                {
                    if (!config.IsPaused && !isRangeEnded && config.StartTime != null && config.EndTime != null)
                    {
                        var nextOccurrence = ComputeNextRangeOccurrence(config.StartTime.Value, config.EndTime.Value, now);
                        if (nextOccurrence != null)
                        {
                            item.next = FormatDisplayTime(nextOccurrence, isUtcSource: false);
                        }
                    }
                }
                else if (isCron)
                {
                    if (!config.IsPaused && !isCronEnded && recurringIndex != null && recurringIndex.TryGetValue(userId + config.Name, out var job))
                    {
                        var nextLocal = job.NextExecution?.ToLocalTime();
                        if (nextLocal == null)
                        {
                            item.next = "";
                        }
                        else if (config.StartTime != null && nextLocal.Value < config.StartTime.Value)
                        {
                            // 生效开始时间之前 Hangfire 计算的下次执行点无效，提示生效后执行
                            item.next = "生效后执行";
                        }
                        else if (config.EndTime != null && nextLocal.Value > config.EndTime.Value)
                        {
                            // 下次执行点已超出生效结束时间：生效期内不会再执行
                            item.next = "";
                        }
                        else
                        {
                            item.next = FormatDisplayTime(nextLocal, isUtcSource: false);
                        }
                        if (job.LastExecution != null)
                        {
                            item.last = FormatDisplayTime(job.LastExecution, isUtcSource: true);
                        }
                    }
                }
                result.list.Add(item);
            }
            return result;
        }

        /// <summary>
        /// 时间展示格式化（本地时区，不带误导性的 Z 后缀）
        /// </summary>
        /// <param name="value">时间值</param>
        /// <param name="isUtcSource">
        /// true：值本身是真 UTC（Hangfire 调度信息），用 ToLocalTime 换算成当地时间；
        /// false：值来自数据库本地时间。注意 Oracle MySql.EntityFrameworkCore 会把 datetime 物化成 Kind=Utc，
        /// 但库里存的本来就是本地时间——绝不能再 ToLocalTime（会被加时区偏移，08:30 显示成 16:30），只改 Kind 标签
        /// </param>
        private static string FormatDisplayTime(DateTime? value, bool isUtcSource)
        {
            if (value == null)
            {
                return "";
            }
            var dt = value.Value;
            if (isUtcSource)
            {
                dt = dt.Kind == DateTimeKind.Utc || dt.Kind == DateTimeKind.Unspecified
                    ? dt.ToLocalTime()
                    : dt;
            }
            else if (dt.Kind == DateTimeKind.Utc)
            {
                // EF 物化标签错位（存的是本地时间却标成 Utc），仅纠正标签
                dt = DateTime.SpecifyKind(dt, DateTimeKind.Local);
            }
            return dt.ToString("yyyy-MM-dd HH:mm:ss");
        }

        /// <summary>
        /// 管理端：暂停任务——周期性任务 RemoveIfExists、一次性任务删除未执行 Scheduled 作业，Hangfire 侧不再触发；
        /// 配置与元数据保留在 TAITaskConfig（IsPaused=true），恢复时按落库元数据重新注册。内存/Redis 双存储语义一致
        /// </summary>
        public async Task<string> PauseTask(string name)
        {
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作自动任务");
            }
            var config = await GetTaskConfigAsync(CurrentUser.UserId, name);
            if (config == null)
            {
                throw new UserFriendlyException("暂停任务失败：" + name + "，未找到该名称的任务，可先查询任务列表确认任务名称");
            }
            if (config.IsPaused)
            {
                throw new UserFriendlyException("任务已是暂停状态：" + name);
            }
            config.IsPaused = true;
            await _aITaskConfigRp.SaveChangesAsync();
            if (config.TaskType == "cron")
            {
                _recurringJobManager.RemoveIfExists(CurrentUser.UserId + name);
                InvalidateRecurringIndexCache();
                return "暂停任务成功：" + name + "，任务已停止执行，可在任务列表中恢复";
            }
            var onceIndex = IndexOnceJobs();
            var deleted = 0;
            foreach (var jobId in GetOnceJobIds(CurrentUser.UserId, name, onceIndex))
            {
                if (_backgroundJobClient.Delete(jobId))
                {
                    deleted++;
                }
            }
            return $"暂停任务成功：{name}，已移除 {deleted} 个未执行作业，恢复时若执行时间已过将不再执行";
        }

        /// <summary>
        /// 管理端：恢复任务——按 TAITaskConfig 落库元数据重新注册到 Hangfire（周期性 AddOrUpdate；一次性若执行时间在未来且无同名未执行作业则补排）。
        /// 双存储兼容：内存存储重启丢失的作业也走同一路径重建
        /// </summary>
        public async Task<string> ResumeTask(string name)
        {
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作自动任务");
            }
            var config = await GetTaskConfigAsync(CurrentUser.UserId, name);
            if (config == null)
            {
                throw new UserFriendlyException("恢复任务失败：" + name + "，未找到该名称的任务");
            }
            if (!config.IsPaused)
            {
                throw new UserFriendlyException("任务不是暂停状态，无需恢复：" + name);
            }
            if (config.TaskType == "cron" && config.EndTime != null && config.EndTime <= DateTime.Now)
            {
                throw new UserFriendlyException("恢复任务失败：" + name + "，任务生效期已结束（结束时间已过），如需继续执行请编辑任务调整生效结束日期");
            }
            config.IsPaused = false;
            await _aITaskConfigRp.SaveChangesAsync();
            if (config.TaskType == "cron")
            {
                RegisterCronJobFromConfig(config);
                InvalidateRecurringIndexCache();
                return "恢复任务成功：" + name + "，已按 cron 表达式重新注册，下次执行时间可在任务列表查看";
            }
            if (config.TaskType == "range")
            {
                var scheduled = ScheduleRangeJobsFromConfig(config);
                if (scheduled > 0)
                {
                    return "恢复任务成功：" + name + "，已按日期区间重新排期 " + scheduled + " 次执行，下次执行时间可在任务列表查看";
                }
                throw new UserFriendlyException("恢复任务失败：" + name + "，日期区间内已无可执行时间（任务已结束），不再重新排期");
            }
            var onceIndex = IndexOnceJobs();
            if (ScheduleOnceJobFromConfig(config, onceIndex))
            {
                return "恢复任务成功：" + name + "，执行时间：" + config.ExecuteTime?.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            }
            throw new UserFriendlyException("恢复任务失败：" + name + "，原执行时间已过（一次性任务不会重复执行），如需再次执行请重新创建任务或使用立即执行");
        }

        /// <summary>
        /// 解析执行时间字符串（yyyy-MM-dd HH:mm 等常见格式），失败返回 null
        /// </summary>
        private static DateTime? TryParseExecuteTime(string executeTime)
        {
            if (string.IsNullOrWhiteSpace(executeTime)) return null;
            string[] formats = { "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss" };
            if (DateTime.TryParseExact(executeTime.Trim(), formats, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed))
            {
                return parsed;
            }
            if (DateTime.TryParse(executeTime.Trim(), out parsed))
            {
                return parsed;
            }
            return null;
        }

        /// <summary>日期区间任务最大跨度（天）</summary>
        private const int RangeMaxDays = 366;

        /// <summary>
        /// 校验日期区间计划：开始时间必须晚于当前时间、结束日期不早于开始日期，区间最长 366 天；
        /// 每天执行时刻统一取开始时间的 TimeOfDay，结束时间归一化为「结束日期 + 同一时刻」
        /// </summary>
        private static string? ValidateRangePlan(DateTime? start, DateTime? end, out DateTime normalizedStart, out DateTime normalizedEnd)
        {
            normalizedStart = default;
            normalizedEnd = default;
            if (start == null || end == null)
            {
                return "开始日期和结束日期不能为空，请选择日期区间和每天的执行时间";
            }
            if (start.Value <= DateTime.Now)
            {
                return "开始时间必须晚于当前时间";
            }
            if (end.Value.Date < start.Value.Date)
            {
                return "结束日期不能早于开始日期";
            }
            var normalizedEndValue = end.Value.Date.Add(start.Value.TimeOfDay);
            if ((normalizedEndValue.Date - start.Value.Date).TotalDays + 1 > RangeMaxDays)
            {
                return "日期区间最长支持 " + RangeMaxDays + " 天";
            }
            normalizedStart = DateTime.SpecifyKind(start.Value, DateTimeKind.Local);
            normalizedEnd = DateTime.SpecifyKind(normalizedEndValue, DateTimeKind.Local);
            return null;
        }

        /// <summary>
        /// 解析周期性任务的生效日期范围入参（yyyy-MM-dd，可为空表示长期有效），返回错误信息（无错误返回 null）
        /// </summary>
        private static string? ParseCronValidity(string? startDate, string? endDate, out DateTime? validStart, out DateTime? validEnd)
        {
            validStart = null;
            validEnd = null;
            var hasStart = !string.IsNullOrWhiteSpace(startDate);
            var hasEnd = !string.IsNullOrWhiteSpace(endDate);
            if (!hasStart && !hasEnd)
            {
                return null;
            }
            if (!hasStart || !hasEnd)
            {
                return "生效日期范围必须同时填写开始日期和结束日期（都留空表示长期有效）";
            }
            var start = TryParseExecuteTime(startDate!);
            var end = TryParseExecuteTime(endDate!);
            if (start == null || end == null)
            {
                return "生效日期格式无法识别，请使用格式如：2026-01-01";
            }
            return ValidateCronValidity(start, end, out validStart, out validEnd);
        }

        /// <summary>
        /// 校验周期性任务生效日期范围：开始日期不晚于结束日期、结束日期不早于今天；
        /// 归一化为 开始日期 00:00:00 ~ 结束日期 23:59:59（含结束当天）
        /// </summary>
        private static string? ValidateCronValidity(DateTime? start, DateTime? end, out DateTime? normalizedStart, out DateTime? normalizedEnd)
        {
            normalizedStart = null;
            normalizedEnd = null;
            if (start == null && end == null)
            {
                return null;
            }
            if (start == null || end == null)
            {
                return "生效日期范围必须同时填写开始日期和结束日期（都留空表示长期有效）";
            }
            if (start.Value.Date > end.Value.Date)
            {
                return "生效开始日期不能晚于结束日期";
            }
            if (end.Value.Date < DateTime.Today)
            {
                return "生效结束日期不能早于今天";
            }
            normalizedStart = DateTime.SpecifyKind(start.Value.Date, DateTimeKind.Local);
            normalizedEnd = DateTime.SpecifyKind(end.Value.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Local);
            return null;
        }

        /// <summary>
        /// 解析并补全 AI 上下文快照：前端只传绑定智能体ID（AIAppsId），其余上下文（授权域名/内容限制/安全拦截等）用智能体配置补全，
        /// 与聊天链路创建快照同口径，保证执行时工具护栏、消息限制等行为一致
        /// </summary>
        private async Task<AIShareInfoDto> BuildTaskSnapshotAsync(string taskDataJson)
        {
            AIShareInfoDto taskdata;
            try
            {
                // 快照按全局 JSON 约定（JsonExtension 默认 SnakeCase）解析，前端同步按 snake_case 生成
                taskdata = string.IsNullOrWhiteSpace(taskDataJson) ? new AIShareInfoDto() : taskDataJson.ToObject<AIShareInfoDto>() ?? new AIShareInfoDto();
            }
            catch
            {
                taskdata = new AIShareInfoDto();
            }
            if (taskdata.AIAppsId <= 0)
            {
                throw new UserFriendlyException("请选择要执行任务的智能体");
            }
            var _aIAppsService = _serviceProvider?.GetService<IAIAppsService>();
            if (_aIAppsService == null)
            {
                throw new UserFriendlyException("智能体服务不可用，请稍后再试");
            }
            var aiapp = await _aIAppsService.GetNoPerDetails(taskdata.AIAppsId);
            if (aiapp == null)
            {
                throw new UserFriendlyException("所选智能体不存在或已被删除");
            }
            taskdata.TenantId = CurrentUser.TenantId;
            taskdata.UserId = CurrentUser.UserId;
            taskdata.UserName = CurrentUser.UserName;
            taskdata.AuthorizedDomains = aiapp.AuthorizedDomains;
            taskdata.ContentLengthLimit = aiapp.ContentLengthLimit;
            taskdata.IsSecurityIntercept = aiapp.IsSecurityIntercept;
            taskdata.ChatMessageLimit = aiapp.ChatMessageLimit;
            return taskdata;
        }

        /// <summary>
        /// 管理端：新增自动任务——选择执行时间/智能体/任务描述，落 TAITaskConfig（含 AI 上下文快照）并注册到 Hangfire
        /// </summary>
        public async Task<string> AddTask(dtoAITaskSave par)
        {
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作自动任务");
            }
            if (IsAnyTaskRunning(CurrentUser.UserId))
            {
                throw new UserFriendlyException("添加任务失败：您有自动任务正在执行中，请等待执行完成后再操作");
            }
            if (string.IsNullOrWhiteSpace(par?.name))
            {
                throw new UserFriendlyException("添加任务失败：任务名称不能为空");
            }
            if (string.IsNullOrWhiteSpace(par.content))
            {
                throw new UserFriendlyException("添加任务失败：任务内容不能为空，请描述让智能体做什么");
            }
            if (await GetTaskConfigAsync(CurrentUser.UserId, par.name) != null)
            {
                throw new UserFriendlyException($"添加任务失败：已存在同名任务「{par.name}」，可直接编辑该任务或换一个名称");
            }
            var taskdata = await BuildTaskSnapshotAsync(par.taskData);
            try
            {
                if (par.taskType == "once")
                {
                    var parsedTime = TryParseExecuteTime(par.executeTime);
                    if (parsedTime == null)
                    {
                        throw new UserFriendlyException("添加任务失败：执行时间格式无法识别，请使用格式如：2026-08-27 09:00");
                    }
                    if (parsedTime.Value <= DateTime.Now)
                    {
                        throw new UserFriendlyException("添加任务失败：执行时间必须大于当前时间");
                    }
                    _backgroundJobClient.Schedule<IKevinAITaskService>(
                        (s) => s.RunTask(CurrentUser.UserId.ToString(), par.name, par.content, taskdata),
                        DateTime.SpecifyKind(parsedTime.Value, DateTimeKind.Local));
                    await UpsertTaskConfigAsync(CurrentUser.UserId, par.name, "once", "", parsedTime, par.content, taskdata);
                }
                else if (par.taskType == "range")
                {
                    var rangeError = ValidateRangePlan(TryParseExecuteTime(par.startTime), TryParseExecuteTime(par.endTime), out var rangeStart, out var rangeEnd);
                    if (rangeError != null)
                    {
                        throw new UserFriendlyException("添加任务失败：" + rangeError);
                    }
                    ScheduleRangeJobs(CurrentUser.UserId, par.name, par.content, taskdata, rangeStart, rangeEnd);
                    await UpsertTaskConfigAsync(CurrentUser.UserId, par.name, "range", "", null, par.content, taskdata, rangeStart, rangeEnd);
                }
                else
                {
                    if (IsValidCronExpression(par.cron) == false)
                    {
                        throw new UserFriendlyException("添加任务失败：cron表达式格式错误：" + par.cron);
                    }
                    var validityError = ValidateCronValidity(TryParseExecuteTime(par.startTime), TryParseExecuteTime(par.endTime), out var validStart, out var validEnd);
                    if (validityError != null)
                    {
                        throw new UserFriendlyException("添加任务失败：" + validityError);
                    }
                    _recurringJobManager.AddOrUpdate<IKevinAITaskService>(
                        recurringJobId: CurrentUser.UserId + par.name,
                        (s) => s.RunTask(CurrentUser.UserId.ToString(), par.name, par.content, taskdata),
                        par.cron, new RecurringJobOptions
                        {
                            TimeZone = TimeZoneInfo.Local,
                        });
                    await UpsertTaskConfigAsync(CurrentUser.UserId, par.name, "cron", par.cron, null, par.content, taskdata, validStart, validEnd);
                }
                InvalidateRecurringIndexCache();
                return "添加任务成功：" + par.name;
            }
            catch (UserFriendlyException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("添加自动任务失败：" + par.name + "，异常信息：" + ex.Message, ex);
                throw new UserFriendlyException("添加任务失败：" + par.name + "，异常信息：" + ex.Message);
            }
        }

        /// <summary>
        /// 管理端：编辑自动任务——原地更新配置与调度（不删除重建），保留任务主键/创建时间/历史执行记录归属；
        /// 改名时同步迁移 Hangfire 作业（新作业注册成功后才拆旧作业，注册失败旧调度原样保留）
        /// </summary>
        public async Task<string> UpdateTask(dtoAITaskSave par)
        {
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作自动任务");
            }
            if (IsAnyTaskRunning(CurrentUser.UserId))
            {
                throw new UserFriendlyException("更新任务失败：您有自动任务正在执行中，请等待执行完成后再操作");
            }
            if (par == null)
            {
                throw new UserFriendlyException("更新任务失败：参数不能为空");
            }
            if (par.id <= 0 && string.IsNullOrWhiteSpace(par.oldName))
            {
                throw new UserFriendlyException("更新任务失败：缺少任务ID或原任务名称");
            }
            if (string.IsNullOrWhiteSpace(par.name))
            {
                throw new UserFriendlyException("更新任务失败：任务名称不能为空");
            }
            if (string.IsNullOrWhiteSpace(par.content))
            {
                throw new UserFriendlyException("更新任务失败：任务内容不能为空，请描述让智能体做什么");
            }
            TAITaskConfig? config;
            if (par.id > 0)
            {
                config = await _aITaskConfigRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.IsDelete == false && t.UserId == CurrentUser.UserId && t.Id == par.id)
                    .FirstOrDefaultAsync();
            }
            else
            {
                config = await GetTaskConfigAsync(CurrentUser.UserId, par.oldName);
            }
            if (config == null)
            {
                throw new UserFriendlyException(par.id > 0
                    ? $"更新任务失败：未找到ID为「{par.id}」的任务，可先查询任务列表确认任务"
                    : $"更新任务失败：未找到任务「{par.oldName}」，可先查询任务列表确认任务名称");
            }
            if (!string.Equals(par.name, config.Name, StringComparison.Ordinal) && await GetTaskConfigAsync(CurrentUser.UserId, par.name) != null)
            {
                throw new UserFriendlyException($"更新任务失败：已存在同名任务「{par.name}」，请换一个名称");
            }
            // 先校验入参，全部通过后才动调度与配置
            var newTaskType = par.taskType == "once" ? "once" : (par.taskType == "range" ? "range" : "cron");
            DateTime? newExecuteTime = null;
            DateTime? newStartTime = null;
            DateTime? newEndTime = null;
            if (newTaskType == "once")
            {
                newExecuteTime = TryParseExecuteTime(par.executeTime);
                if (newExecuteTime == null)
                {
                    throw new UserFriendlyException("更新任务失败：执行时间格式无法识别，请使用格式如：2026-08-27 09:00");
                }
                if (newExecuteTime.Value <= DateTime.Now)
                {
                    throw new UserFriendlyException("更新任务失败：执行时间必须大于当前时间");
                }
            }
            else if (newTaskType == "range")
            {
                var rangeError = ValidateRangePlan(TryParseExecuteTime(par.startTime), TryParseExecuteTime(par.endTime), out var rangeStart, out var rangeEnd);
                if (rangeError != null)
                {
                    throw new UserFriendlyException("更新任务失败：" + rangeError);
                }
                newStartTime = rangeStart;
                newEndTime = rangeEnd;
            }
            else
            {
                if (IsValidCronExpression(par.cron) == false)
                {
                    throw new UserFriendlyException("更新任务失败：cron表达式格式错误：" + par.cron);
                }
                var validityError = ValidateCronValidity(TryParseExecuteTime(par.startTime), TryParseExecuteTime(par.endTime), out var validStart, out var validEnd);
                if (validityError != null)
                {
                    throw new UserFriendlyException("更新任务失败：" + validityError);
                }
                newStartTime = validStart;
                newEndTime = validEnd;
            }
            AIShareInfoDto taskdata;
            try
            {
                // 更新时以旧快照为基底，只更新绑定智能体ID，保留 ai_chats_id / ai_chat_historys_id 等执行上下文字段
                var baseSnapshot = string.IsNullOrWhiteSpace(config.TaskData)
                    ? new AIShareInfoDto()
                    : config.TaskData.ToObject<AIShareInfoDto>() ?? new AIShareInfoDto();
                var incoming = string.IsNullOrWhiteSpace(par.taskData)
                    ? new AIShareInfoDto()
                    : par.taskData.ToObject<AIShareInfoDto>() ?? new AIShareInfoDto();
                if (incoming.AIAppsId <= 0)
                {
                    throw new UserFriendlyException("请选择要执行任务的智能体");
                }
                if (baseSnapshot.AIAppsId <= 0)
                {
                    // 旧快照缺失或无效：用智能体配置补全整个快照
                    taskdata = await BuildTaskSnapshotAsync(par.taskData);
                }
                else
                {
                    taskdata = baseSnapshot;
                    taskdata.AIAppsId = incoming.AIAppsId;
                    taskdata.TenantId = CurrentUser.TenantId;
                    taskdata.UserId = CurrentUser.UserId;
                    taskdata.UserName = CurrentUser.UserName;
                }
            }
            catch (UserFriendlyException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new UserFriendlyException("更新任务失败：" + ex.Message);
            }
            try
            {
                var oldType = config.TaskType;
                var oldName = config.Name;
                // 先记录旧的非周期调度作业（必须在注册新作业前取，否则新作业会混入旧列表）
                var oldScheduledJobIds = oldType == "cron"
                    ? new List<string>()
                    : GetOnceJobIds(CurrentUser.UserId, oldName, IndexOnceJobs());
                // 1. 按新配置注册新调度（失败则旧调度原样保留，直接返回）
                var newScheduledJobIds = new HashSet<string>();
                if (newTaskType == "once")
                {
                    newScheduledJobIds.Add(_backgroundJobClient.Schedule<IKevinAITaskService>(
                        (s) => s.RunTask(CurrentUser.UserId.ToString(), par.name, par.content, taskdata),
                        DateTime.SpecifyKind(newExecuteTime!.Value, DateTimeKind.Local)));
                }
                else if (newTaskType == "range")
                {
                    foreach (var occurrence in BuildRangeOccurrences(newStartTime!.Value, newEndTime!.Value))
                    {
                        if (occurrence <= DateTime.Now) continue;
                        newScheduledJobIds.Add(_backgroundJobClient.Schedule<IKevinAITaskService>(
                            (s) => s.RunTask(CurrentUser.UserId.ToString(), par.name, par.content, taskdata),
                            DateTime.SpecifyKind(occurrence, DateTimeKind.Local)));
                    }
                }
                else
                {
                    _recurringJobManager.AddOrUpdate<IKevinAITaskService>(
                        recurringJobId: CurrentUser.UserId + par.name,
                        (s) => s.RunTask(CurrentUser.UserId.ToString(), par.name, par.content, taskdata),
                        par.cron, new RecurringJobOptions
                        {
                            TimeZone = TimeZoneInfo.Local,
                        });
                }
                // 2. 原地更新配置（保留 Id/CreateTime/LastRunTime，执行记录按任务主键保持归属）
                config.Name = par.name;
                config.TaskType = newTaskType;
                config.CronExpression = config.TaskType == "cron" ? par.cron : "";
                config.ExecuteTime = config.TaskType == "once" ? newExecuteTime : null;
                config.StartTime = (config.TaskType == "range" || config.TaskType == "cron") ? newStartTime : null;
                config.EndTime = (config.TaskType == "range" || config.TaskType == "cron") ? newEndTime : null;
                config.TaskContent = par.content;
                config.TaskData = taskdata.ToJson();
                config.IsPaused = false;
                await _aITaskConfigRp.SaveChangesAsync();
                // 3. 拆旧调度：改名或类型变化时清理旧作业；同类型未改名的周期性任务已被 AddOrUpdate 原地覆盖，无需处理
                var nameChanged = !string.Equals(oldName, par.name, StringComparison.Ordinal);
                var typeChanged = !string.Equals(oldType, config.TaskType, StringComparison.Ordinal);
                if (nameChanged || typeChanged)
                {
                    if (oldType == "cron")
                    {
                        _recurringJobManager.RemoveIfExists(CurrentUser.UserId + oldName);
                    }
                    else
                    {
                        foreach (var jobId in oldScheduledJobIds)
                        {
                            _backgroundJobClient.Delete(jobId);
                        }
                    }
                }
                else if (oldType == "once" || oldType == "range")
                {
                    // 一次性/按日期任务同名更新：删除旧的未执行作业，只保留本次新排的作业
                    foreach (var jobId in oldScheduledJobIds)
                    {
                        if (!newScheduledJobIds.Contains(jobId))
                        {
                            _backgroundJobClient.Delete(jobId);
                        }
                    }
                }
                InvalidateRecurringIndexCache();
                return "更新任务成功：" + par.name;
            }
            catch (UserFriendlyException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("更新自动任务失败：" + par.oldName + "，异常信息：" + ex.Message, ex);
                throw new UserFriendlyException("更新任务失败：" + par.oldName + "，异常信息：" + ex.Message);
            }
        }

        /// <summary>
        /// 管理端：分页查询任务执行记录（按任务配置主键关联，任务改名不影响历史记录归属）
        /// </summary>
        public async Task<dtoAITaskRunLogPage> GetTaskRunLogPage(dtoAITaskRunLogPagePar par)
        {
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作自动任务");
            }
            par ??= new dtoAITaskRunLogPagePar();
            if (par.pageSize <= 0) par.pageSize = 10;
            if (par.pageNum <= 0) par.pageNum = 1;
            var query = _aITaskRunLogRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.UserId == CurrentUser.UserId && t.TaskConfigId == par.taskConfigId);
            var result = new dtoAITaskRunLogPage
            {
                total = await query.CountAsync(),
                list = new List<dtoAITaskRunLogItem>()
            };
            var pageData = await query
                .OrderByDescending(t => t.CreateTime)
                .Skip((par.pageNum - 1) * par.pageSize)
                .Take(par.pageSize)
                .ToListAsync();
            foreach (var log in pageData)
            {
                result.list.Add(new dtoAITaskRunLogItem
                {
                    id = log.Id,
                    taskName = log.TaskName,
                    chatId = log.ChatId,
                    status = log.Status,
                    resultContent = log.ResultContent ?? "",
                    runTime = FormatDisplayTime(log.CreateTime, isUtcSource: false),
                    durationSeconds = log.DurationSeconds
                });
            }
            return result;
        }

        /// <summary>
        /// 写入任务执行记录（异常吞掉只记日志：执行记录失败不能拖垮任务本身）
        /// </summary>
        private async Task WriteTaskRunLogAsync(TAITaskConfig? config, long userId, string taskName, string taskContent, long chatId, string status, string? resultContent, double? durationSeconds)
        {
            try
            {
                var log = new TAITaskRunLog
                {
                    Id = SnowflakeIdService.GetNextId(),
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    TenantId = config?.TenantId ?? 0,
                    UserId = userId,
                    TaskConfigId = config?.Id ?? 0,
                    TaskName = taskName,
                    TaskType = config?.TaskType ?? "cron",
                    ChatId = chatId,
                    TaskContent = CharLimits.Truncate(taskContent ?? "", 500, "..."),
                    Status = status,
                    ResultContent = CharLimits.Truncate(resultContent ?? "", 1000, "..."),
                    DurationSeconds = durationSeconds
                };
                _aITaskRunLogRp.Add(log);
                await _aITaskRunLogRp.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("写入自动任务执行记录失败：" + taskName + "，异常信息：" + ex.Message, ex);
            }
        }

        /// <summary>
        /// 执行任务
        /// </summary>
        /// <param name="taskName">任务名称</param>
        /// <param name="taskContent">任务内容</param>
        /// <returns></returns>
        public async Task<string> RunTask(string userId, string taskName, string taskContent, AIShareInfoDto taskdata)
        {
            var lock1 = distLock.TryAcquireLock("kevin.Application.Services.AI.RunTask:" + userId + taskName);
            if (lock1 == null)
            {
                return "执行定时任务失败：" + userId + taskName + ",异常信息：任务正在执行中，请勿重复执行";
            }
            using (lock1)
            {
                var runStart = DateTime.UtcNow;
                var userIdL = userId.ToTryInt64();
                var taskConfig = await GetTaskConfigAsync(userIdL, taskName);
                try
                {
                    // 暂停守卫：暂停瞬间的在途作业直接跳过（正常情况下暂停时 Hangfire 侧作业已移除，此为兜底）
                    if (taskConfig != null && taskConfig.IsPaused)
                    {
                        await WriteTaskRunLogAsync(taskConfig, userIdL, taskName, taskContent, 0, "fail", "任务处于暂停状态", (DateTime.UtcNow - runStart).TotalSeconds);
                        return "执行定时任务跳过：" + userId + taskName + "，任务处于暂停状态";
                    }
                    // 周期性任务生效期守卫：仅在生效日期范围内执行；生效期结束后移除周期调度，避免继续触发
                    if (taskConfig != null && taskConfig.TaskType == "cron")
                    {
                        var nowCheck = DateTime.Now;
                        if (taskConfig.StartTime != null && nowCheck < taskConfig.StartTime.Value)
                        {
                            return "执行定时任务跳过：" + userId + taskName + "，任务尚未到生效开始时间";
                        }
                        if (taskConfig.EndTime != null && nowCheck > taskConfig.EndTime.Value)
                        {
                            _recurringJobManager.RemoveIfExists(userId + taskName);
                            InvalidateRecurringIndexCache();
                            LogHelper.logger.Info("自动任务生效期已结束，已停止周期调度：" + userId + taskName);
                            return "执行定时任务跳过：" + userId + taskName + "，任务生效期已结束";
                        }
                    }
                    taskdata ??= new AIShareInfoDto();
                    // 解析绑定智能体：优先快照 AIAppsId，回退旧数据（快照仅有会话ID时从会话反查智能体）
                    var appId = ResolveBoundAppId(taskdata);
                    var _aIAppsService = _serviceProvider?.GetService<IAIAppsService>();
                    if (appId <= 0 || _aIAppsService == null)
                    {
                        var failMsg = "任务未绑定智能体，无法执行，请编辑任务选择智能体";
                        await WriteTaskRunLogAsync(taskConfig, userIdL, taskName, taskContent, 0, "fail", failMsg, (DateTime.UtcNow - runStart).TotalSeconds);
                        await NotifyTaskCompletedAsync(userId, taskName, failMsg, 0, 0, "");
                        return "执行定时任务失败：" + userId + taskName + "，" + failMsg;
                    }
                    var aiapp = await _aIAppsService.GetNoPerDetails(appId);
                    // 每次执行新建一个隐藏对话（不进入聊天列表），本次的问题与回复都留存到该对话供执行记录查看详情
                    var tenantId = taskdata.TenantId > 0 ? taskdata.TenantId : (taskConfig?.TenantId ?? 0);
                    var (chat, answerRow) = await CreateHiddenTaskChatAsync(userIdL, tenantId, appId, taskName, taskContent);
                    // 更新共享上下文：工具/记忆按本次新建的隐藏对话上下文运行
                    taskdata.AIChatsId = chat.Id;
                    taskdata.AIChatHistorysId = answerRow.Id;
                    taskdata.AIAppsId = appId;
                    taskdata.UserId = userIdL;
                    _aIShareInfoService.InitData(taskdata);
                    // Auto模式解析：与聊天链路（AIChatHistorysService）同语义——随机选主模型，其余全部进备选池。
                    // 失败（限流429/网络/5xx）时由 AIAgentService 自动换未用过的备选模型整轮重试，避免任务卡死在被打满的模型上；参数类错误不浪费备选
                    var taskFallbackModels = await ResolveTaskFallbackModelsAsync(aiapp);
                    var aIModels = _aIModelsRp.FirstOrDefault(t => t.Id == aiapp.ChatModelID.ToTryInt64(), isDataPer: false, isTenant: false);
                    var aIPrompts = _aIPromptsRp.FirstOrDefault(t => t.Id == aiapp.AIPromptID, isDataPer: false, isTenant: false).MapTo<AIPromptsDto>();
                    var systemPrompt = await BuildTaskSystemPromptAsync(aIPrompts, userIdL);
                    var chatAgOs = await _aIAppsService.GetAppAIAgentOptions(aiapp, aIPrompts, systemPrompt, new AIChatHistorysDto
                    {
                        AIChatsId = chat.Id,
                        Id = answerRow.Id,
                        CreateTime = DateTime.Now
                    }, userQuery: taskContent, aIChatHistorysId: answerRow.Id);
                    var (messageContent, tokens, runModelName) = await SendTaskMessageAsync(aiapp, aIModels, chatAgOs, taskContent, taskFallbackModels);
                    // 回填回复记录（含token统计与耗时）与对话摘要
                    await PersistTaskReplyAsync(chat, answerRow, messageContent, tokens, runModelName, runStart);
                    await NotifyTaskCompletedAsync(userId, taskName, messageContent, chat.Id, aiapp.Id, aiapp.Name);
                    // 执行记录：关联本次新建的隐藏对话，可在任务执行记录里点击查看 AI 对话详情
                    await WriteTaskRunLogAsync(taskConfig, userIdL, taskName, taskContent, chat.Id, "success", messageContent, (DateTime.UtcNow - runStart).TotalSeconds);
                    await UpdateTaskLastRunTimeAsync(taskConfig);
                    return $"执行任务：{taskName}，内容：{taskContent} 执行结果：成功";
                }
                catch (Exception ex)
                {
                    LogHelper.logger.Error("执行定时任务失败：" + userId + taskName + ",异常信息：" + ex.Message, ex);
                    await WriteTaskRunLogAsync(taskConfig, userIdL, taskName, taskContent, 0, "fail", ex.Message, (DateTime.UtcNow - runStart).TotalSeconds);
                    return "执行定时任务失败：" + userId + taskName + ",异常信息：" + ex.Message;
                }
            }
        }

        /// <summary>
        /// 解析任务绑定的智能体 Id：优先快照 AIAppsId，回退旧数据（快照仅有会话ID时从会话反查智能体）
        /// </summary>
        private long ResolveBoundAppId(AIShareInfoDto taskdata)
        {
            long appId = taskdata.AIAppsId;
            if (appId <= 0)
            {
                var legacyChatId = JsonHelper.GetValueByKeyTry(taskdata.ToJson(), "ai_chats_id").ToTryInt64();
                if (legacyChatId != default)
                {
                    var legacyChat = aIChatsRp.FirstOrDefault(t => t.Id == legacyChatId, isDataPer: false, isTenant: false);
                    appId = legacyChat?.AppId ?? 0;
                }
            }
            return appId;
        }

        /// <summary>
        /// 新建本次执行的隐藏对话与提问/回复记录（不进入聊天列表，供执行记录查看详情）
        /// </summary>
        private async Task<(TAIChats Chat, TAIChatHistorys AnswerRow)> CreateHiddenTaskChatAsync(long userIdL, int tenantId, long appId, string taskName, string taskContent)
        {
            var chat = new TAIChats
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = userIdL,
                TenantId = tenantId,
                UserId = userIdL,
                AppId = appId,
                Name = "[自动任务] " + taskName,
                IsHidden = true
            };
            aIChatsRp.Add(chat);
            var askRow = new TAIChatHistorys
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = userIdL,
                TenantId = tenantId,
                AIChatsId = chat.Id,
                Content = taskContent,
                IsSend = true,
                SendStatus = AIChatHistorysSendStatusEnums.Success
            };
            var answerRow = new TAIChatHistorys
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = userIdL,
                TenantId = tenantId,
                AIChatsId = chat.Id,
                IsSend = false,
                SendStatus = AIChatHistorysSendStatusEnums.Fail,
                FailReason = "任务执行中断"
            };
            aIChatHistorysRp.Add(askRow);
            aIChatHistorysRp.Add(answerRow);
            await aIChatHistorysRp.SaveChangesAsync();
            return (chat, answerRow);
        }

        /// <summary>
        /// Auto 模式解析主模型并构造备选模型池；非 auto 时返回空备选池
        /// </summary>
        private async Task<List<AIFallbackModel>> ResolveTaskFallbackModelsAsync(AIAppsDto aiapp)
        {
            List<AIFallbackModel> taskFallbackModels = new();
            if (AIAppsService.IsAutoChatModel(aiapp.ChatModelID))
            {
                var _aIModelsService = _serviceProvider?.GetService<IAIModelsService>();
                var allModels = _aIModelsService == null ? new System.Collections.Generic.List<AIModelsDto>() : await _aIModelsService.GetNoPerALLList(1);
                if (allModels.Count == 0)
                    throw new UserFriendlyException("当前没有可用的聊天模型，请联系管理员配置模型。");
                // 自选模型 Auto（auto:模型ID列表）只从选中的模型中选主模型与备选池
                allModels = AIAppsService.FilterAutoChatModels(allModels, aiapp.ChatModelID);
                var mainIndex = Random.Shared.Next(allModels.Count);
                aiapp.ChatModelID = allModels[mainIndex].Id.ToString();
                taskFallbackModels = allModels
                    .Where((m, i) => i != mainIndex)
                    .Select(m => new AIFallbackModel
                    {
                        AIUrl = m.EndPoint,
                        AIKeySecret = m.ModelKey,
                        AIDefaultModel = m.ModelName,
                        MaxAskPromptSize = m.MaxAskPromptSize,
                        AnswerTokens = m.AnswerTokens
                    }).ToList();
            }
            return taskFallbackModels;
        }

        /// <summary>
        /// 拼装定时任务的系统提示词：基础提示词 + 用户 AI 上下文（身份设定/用户偏好）+ 智能体提示词
        /// </summary>
        private async Task<string> BuildTaskSystemPromptAsync(AIPromptsDto aIPrompts, long userIdL)
        {
            string systemPrompt = SystemPrompt.SystemPromptText;
            // 用户 AI 上下文（个人中心的身份设定/用户偏好）：定时任务按任务归属用户注入，无请求上下文仍可读库
            var userContextPrompt = await _userAIContextService.BuildUserContextPromptAsync(userIdL);
            if (!string.IsNullOrWhiteSpace(userContextPrompt)) systemPrompt += "\n" + userContextPrompt;
            systemPrompt += "\n 智能体提示词规则：\n" + aIPrompts.Prompt;
            return systemPrompt;
        }

        /// <summary>
        /// 调用模型执行任务并返回回复内容与 Token 统计
        /// </summary>
        private async Task<(string MessageContent, TokenConsumptionInfo? Tokens, string? ModelName)> SendTaskMessageAsync(AIAppsDto aiapp, TAIModels aIModels, ChatClientAgentOptions chatAgOs, string taskContent, List<AIFallbackModel> taskFallbackModels)
        {
            string messageContent;
            TokenConsumptionInfo? tokens = null;
            string? modelName = aIModels.ModelName;
            switch (aIModels.AIType)
            {
                case Domain.Share.Enums.AIType.OpenAI:
                case Domain.Share.Enums.AIType.ZhiPuAI:
                case Domain.Share.Enums.AIType.AzureOpenAI:
                default:
                    var aiSetting = new AISetting
                    {
                        AIUrl = aIModels.EndPoint,
                        AIKeySecret = aIModels.ModelKey,
                        AIDefaultModel = aIModels.ModelName,
                        IsStreame = false,
                        IsHttpLog = aiapp.IsHttpLog,
                        MaxRetries = aiapp.MaxRetries,
                        IsAISkills = aiapp.IsSkill,
                        IsAITools = aiapp.IsAITools,
                        IsMcpTools = aiapp.IsMcp,
                        IsMemory = aiapp.IsMemory,
                        IsKnowledgeBase = aiapp.KmsId.HasValue && aiapp.KmsId.Value > 0,
                        NetworkTimeout = aiapp.NetworkTimeout,
                        FallbackModels = taskFallbackModels,
                    };
                    var sendResult = await _aIAgentService.CreateOpenAIAgentAndSendMSG(aiSetting, chatAgOs, new ChatMessage(ChatRole.User, [new TextContent($"{taskContent} \n 必须根据相关技能，一次性完成所有步骤在返回结果")]));
                    messageContent = sendResult.Item4 ?? "（模型未返回内容）";
                    tokens = sendResult.Item5;
                    // 备用模型切换后以实际使用的模型为准
                    modelName = aiSetting.AIDefaultModel;
                    break;
            }
            return (messageContent, tokens, modelName);
        }

        /// <summary>
        /// 回填回复记录（含token统计与耗时）与对话摘要
        /// </summary>
        private async Task PersistTaskReplyAsync(TAIChats chat, TAIChatHistorys answerRow, string messageContent, TokenConsumptionInfo? tokens, string? modelName, DateTime runStart)
        {
            answerRow.Content = messageContent;
            answerRow.SendStatus = AIChatHistorysSendStatusEnums.Success;
            answerRow.FailReason = null;
            answerRow.ModelName = modelName;
            answerRow.InputTokenCount = tokens?.InputTokenCount;
            answerRow.OutputTokenCount = tokens?.OutputTokenCount;
            answerRow.TotalTokenCount = tokens?.TotalTokenCount;
            answerRow.CachedInputTokenCount = tokens?.CachedInputTokenCount;
            answerRow.ReasoningTokenCount = tokens?.ReasoningTokenCount;
            answerRow.DurationSeconds = (DateTime.UtcNow - runStart).TotalSeconds;
            // 自动任务回复落库前发布 Token 记账事件：与单聊/群聊同路径写入使用明细并累加当月额度
            // 回复行先建后改，此处 SaveChanges 时实体状态为 Modified，需按 Modified 事件发布
            if ((answerRow.InputTokenCount ?? 0) + (answerRow.OutputTokenCount ?? 0) > 0)
            {
                answerRow.AddDomainEvent(new TAIChatHistorysCreatedEvent(answerRow), EventBusEnums.Modified);
            }
            await aIChatHistorysRp.SaveChangesAsync();
            chat.LastMessage = CharLimits.Truncate(messageContent, CharLimits.ChatPreview, "...");
            await aIChatsRp.SaveChangesAsync();
        }

        /// <summary>
        /// 发送任务执行结果站内消息（有关联隐藏对话时一并带上，便于从消息直接定位到执行过程）
        /// </summary>
        private async Task NotifyTaskCompletedAsync(string userId, string taskName, string messageContent, long chatId, long appId, string appName)
        {
            var message = new Domain.Share.Dtos.Msg.MessageDto
            {
                SendUserId = userId,
                Title = "AI:RunTask：执行任务" + taskName,
                MessageContent = messageContent,
                SysMsgType = MessageType.AI,
                RecipientUserId = userId,
                AppId = appId,
                AppName = appName ?? ""
            };
            if (chatId > 0)
            {
                // 关联本次执行的隐藏对话：从站内消息可直接定位到该次任务执行的全过程（消息存储/聊天记录）
                message.AssociatedId = chatId.ToString();
                message.AssociatedTable = "TAIChats";
            }
            await _messageService.AddAIMessage(message);
        }

        /// <summary>
        /// 收尾记账：原子 UPDATE 只刷 LastRunTime（不跑变更跟踪，避免并发修改导致乐观并发令牌过期）
        /// </summary>
        private async Task UpdateTaskLastRunTimeAsync(TAITaskConfig? taskConfig)
        {
            if (taskConfig != null)
            {
                // 收尾记账不走变更跟踪：执行期间该行可能被并发修改（手动触发归档/暂停恢复等），
                // 乐观并发令牌必然过期导致 0 行异常；改为原子 UPDATE 只刷 LastRunTime，行被删时静默跳过
                await _aITaskConfigRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.Id == taskConfig.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastRunTime, DateTime.Now));
            }
        }

    }
}
