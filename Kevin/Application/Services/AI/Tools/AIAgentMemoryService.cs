using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.TextLimits;
using kevin.Domain.Entities.AI;
using kevin.Domain.EventBus;
using kevin.Domain.Events;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 智能体记忆服务（用户级长期与短期记忆）
    /// <para>
    /// 搜索策略：优先通过 <see cref="AIQdrantAgentMemoryService"/> 进行 Qdrant 向量语义检索，
    /// 若 Qdrant 不可用或搜索无结果则降级到数据库关键词搜索。
    /// 写入/更新/删除操作以数据库为主，成功后异步同步向量到 Qdrant（失败不影响主流程）。
    /// </para>
    /// </summary>
    public class AIAgentMemoryService : BaseService, IAIAgentMemoryService
    {
        public IAIAgentMemoryRp AIAgentMemoryRp { get; set; }

        public IAIShareInfoService AIShareInfoService { get; set; }

        /// <summary>
        /// Qdrant 向量记忆服务（可选，为 null 时自动降级到数据库关键词搜索）
        /// </summary>
        public IAIQdrantAgentMemoryService? QdrantVectorService { get; set; }

        /// <summary>
        /// 独立作用域工厂：SaveMemory/UpdateMemory/DeleteMemory 是模型在对话中途调用的工具，
        /// 写入必须与请求作用域的 DbContext 解耦——共用同一上下文时，任意一次写失败都会让本请求
        /// 后续所有 SaveChanges（含本轮回复落库）跟着失败，整轮对话内容丢失。
        /// </summary>
        private readonly IServiceScopeFactory _scopeFactory;

        /// <summary>
        /// 数据库无精确匹配时 fallback 返回的最低重要度（9-10 核心约束 / 7-8 重要决策偏好）
        /// </summary>
        private const int FallbackMinImportance = 7;

        /// <summary>
        /// 自动召回：注入上下文的最大条数（过多会挤占 token 并引入噪声）
        /// </summary>
        private const int AutoRecallTopN = 3;

        /// <summary>
        /// 自动召回：Qdrant 相似度阈值（高于工具搜索的 0.4，宁可不召回也不注入无关记忆）
        /// </summary>
        private const float AutoRecallMinScore = 0.55f;

        /// <summary>
        /// 自动召回：Qdrant 候选池条数（先多取候选，剔除已解决/已失效后用数据库元信息过滤再取 TopN，
        /// 避免 TopN 正好被失效记忆占满导致漏召回）
        /// </summary>
        private const int AutoRecallCandidateN = 6;

        /// <summary>
        /// 自动召回：去掉空白/标点后的有效字符数低于该值（“嗯”“好”“ok”）不检索，避免无意义开销。
        /// 这是快速过滤下界，中文 2 字、英文 2 位即可承载信息，不再用统一的 4 字门槛
        /// </summary>
        private const int AutoRecallMinQueryLength = 2;

        /// <summary>
        /// 自动召回：有效字符数低于该值的算短查询。短查询默认不召回，
        /// 只有命中记忆触发词（<see cref="AutoRecallCueWords"/>）或含英文/数字词（Go、AI、NY、v2）时才放行
        /// </summary>
        private const int AutoRecallShortQueryLength = 6;

        /// <summary>
        /// 自动召回：纯寒暄、确认、继续类输入（按有效字符精确匹配）直接跳过。
        /// 用词表而不是长度排除，避免误杀“怕冷”“用Go”这类短但含信息的提问
        /// </summary>
        private static readonly string[] AutoRecallFillerQueries =
        {
            "嗯", "嗯嗯", "哦", "哦哦", "啊", "好", "好的", "好滴", "好吧", "行", "行吧", "可以",
            "继续", "对的", "是的", "是", "收到", "明白", "了解了", "谢谢", "多谢", "哈哈", "在吗", "你好", "早",
            "ok", "okay", "k", "yes", "no", "hi", "hello", "thanks", "thx"
        };

        /// <summary>
        /// 自动召回：短查询放行的记忆触发词。
        /// 覆盖回忆意图（之前/上次/记得）、删除与纠正意图（别记/忘记/删除/不对）、
        /// 第一人称稳定陈述（我/用/怕/住）和偏好/项目类话题——出现这些词时短句也可能承载关键信息
        /// </summary>
        private static readonly string[] AutoRecallCueWords =
        {
            "之前", "上次", "上回", "以前", "刚才", "刚刚", "还是按",
            "记得", "记住", "别忘了", "别记", "不要记", "不用记", "忘记", "忘掉",
            "删除", "删掉", "更正", "纠正", "我说过", "不是这样", "不对",
            "我的", "我有", "偏好", "喜欢", "讨厌", "习惯", "项目", "以后", "将来",
            "我", "怕", "用", "住"
        };

        public AIAgentMemoryService(IHttpContextAccessor _httpContextAccessor, IAIAgentMemoryRp _AIAgentMemoryRp, IAIShareInfoService aIShareInfoService, IServiceScopeFactory scopeFactory, IServiceProvider serviceProvider) : base(_httpContextAccessor)
        {
            this.AIAgentMemoryRp = _AIAgentMemoryRp;
            AIShareInfoService = aIShareInfoService;
            _scopeFactory = scopeFactory;
            // 从服务容器解析 Qdrant 向量服务（可选依赖，未注册时为 null，自动降级到数据库搜索）。
            // HTTP 请求内优先用请求作用域；Hangfire 等无 HttpContext 场景回退到 DI 注入的容器。
            var provider = _serviceProvider ?? serviceProvider;
            QdrantVectorService = provider.GetService(typeof(IAIQdrantAgentMemoryService)) as IAIQdrantAgentMemoryService;
        }

        public async Task<dtoPageData<TAIAgentMemory>> GetPageData(dtoPagePar<string> dtoPagePar)
        {
            int skip = dtoPagePar.GetSkip();
            var result = new dtoPageData<TAIAgentMemory>();
            var now = DateTime.Now;
            // 列表只展示未删除且未过期的记忆（过期短期记忆由清理任务软删除）
            var data = AIAgentMemoryRp.Query(isDataPer: true)
                .Where(t => t.IsDelete == false && (t.ExpireTime == null || t.ExpireTime > now));

            // 管理端记忆查询（dtoAIAgentMemoryQuery）：在 SQL 层叠加 AIAppsId / 重要程度区间 / 当前用户过滤；
            // pattern-match 实现，传普通 dtoPagePar<string> 时行为与现状完全一致（接口签名不变）
            if (dtoPagePar is dtoAIAgentMemoryQuery query)
            {
                if (query.AIAppsId > 0)
                {
                    data = data.Where(t => t.AIAppsId == query.AIAppsId);
                }
                if (query.ImportanceMin.HasValue)
                {
                    data = data.Where(t => t.Importance >= query.ImportanceMin.Value);
                }
                if (query.ImportanceMax.HasValue)
                {
                    data = data.Where(t => t.Importance <= query.ImportanceMax.Value);
                }
                if (!string.IsNullOrWhiteSpace(query.MemoryType))
                {
                    var memoryType = query.MemoryType;
                    data = data.Where(t => t.MemoryType == memoryType);
                }
                if (query.MemoryTerm == "longTerm")
                {
                    data = data.Where(t => t.ExpireTime == null);
                }
                else if (query.MemoryTerm == "shortTerm")
                {
                    data = data.Where(t => t.ExpireTime != null);
                }
                if (query.VerifyStatus == "resolved")
                {
                    data = data.Where(t => t.IsResolved);
                }
                else if (query.VerifyStatus == "verified")
                {
                    data = data.Where(t => !t.IsResolved && t.LastVerifiedTime != null);
                }
                else if (query.VerifyStatus == "unverified")
                {
                    data = data.Where(t => !t.IsResolved && t.LastVerifiedTime == null);
                }
                if (query.StartTime != null)
                {
                    var start = query.StartTime.Value;
                    data = data.Where(t => t.CreateTime >= start);
                }
                if (query.EndTime != null)
                {
                    var end = query.EndTime.Value;
                    var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                    data = data.Where(t => t.CreateTime < endExclusive);
                }
                // “我的记忆”语义：isDataPer 只做租户/数据权限，记忆查询固定叠加当前用户过滤；
                // 管理端纯 HTTP 请求用 CurrentUser（用户架构口径：AIShareInfoService 仅用于 AI 工具调用场景）；
                // 管理端接口必有登录态，取不到用户时禁止静默放大为租户全量（CR-005）
                var myUserId = CurrentUser?.UserId ?? 0;
                if (myUserId <= 0)
                {
                    throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再管理记忆");
                }
                data = data.Where(t => t.UserId == myUserId);
            }

            // searchKey 模糊匹配关键词或内容（原先该参数未生效）
            var keyword = dtoPagePar.searchKey?.Trim();
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                data = data.Where(t => t.Keywords.Contains(keyword) || t.Content.Contains(keyword));
            }

            result.total = await data.CountAsync();
            // 先排序再分页，保证跳页顺序稳定（原实现是先分页再排序）
            result.data = await data
                .OrderByDescending(x => x.CreateTime)
                .Skip(skip)
                .Take(dtoPagePar.pageSize)
                .ToListAsync();
            result.pageSize = dtoPagePar.pageSize;
            result.pageNum = dtoPagePar.pageNum;
            return result;
        }

        /// <summary>
        /// 按智能体分组统计当前用户的有效记忆数（管理端左栏徽标）。
        /// 统计口径与 GetPageData 的记忆查询一致：isDataPer + 未删除 + 未过期 + 当前用户，保证徽标数与列表一致。
        /// </summary>
        public async Task<List<dtoAIAgentMemoryCount>> GetCountGroupByAIApps()
        {
            var now = DateTime.Now;
            var data = AIAgentMemoryRp.Query(isDataPer: true)
                .Where(t => t.IsDelete == false && (t.ExpireTime == null || t.ExpireTime > now));
            // 管理端纯 HTTP 请求用 CurrentUser（用户架构口径：AIShareInfoService 仅用于 AI 工具调用场景）
            var myUserId = CurrentUser?.UserId ?? 0;
            if (myUserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再管理记忆");
            }
            data = data.Where(t => t.UserId == myUserId);
            return await data
                .GroupBy(t => t.AIAppsId)
                .Select(g => new dtoAIAgentMemoryCount { AIAppsId = g.Key, Count = g.Count() })
                .ToListAsync();
        }

        /// <summary>
        /// 保存记忆
        /// </summary>
        /// <remarks>
        /// 校验顺序：用户身份 → content 非空/长度 → memoryType 合法性 → importance 范围 → keywords 非空/长度 → expireTime 解析 → 去重检查 → 写入。
        /// task 是跨会话可复用的短期记忆，必须设置 expireTime；其余类型 expireTime 可选——内容含明确时间范围（本周/今天/未来 X 天等）即为带过期时间的短期记忆，为空则为长期记忆。
        /// 去重规则：用 keywords 查询同用户/租户/智能体下已有记忆，若 content 高度相似（互相包含或前 30 字符相同）则拒绝并提示改用 UpdateMemory。
        /// </remarks>
        public async Task<string> SaveMemoryAsync(string content, string keywords, string memoryType, int importance, string expireTime = "")
        {
            if (AIShareInfoService.GetData().UserId <= 0)
            {
                return "❌ 保存记忆失败：无法获取当前用户，请在登录后使用。";
            }
            if (string.IsNullOrWhiteSpace(content))
            {
                return "❌ 保存记忆失败：记忆内容不能为空。";
            }
            if (content.Trim().Length > CharLimits.MemoryContent)
            {
                return $"❌ 保存记忆失败：内容过长（{content.Trim().Length} 字符），请精简到 {CharLimits.MemoryContent} 字符以内。";
            }
            // memoryType 合法性校验（7 种：preference/fact/task/decision/pitfall/skill/other）
            if (!MemoryTypes.IsValid(memoryType))
            {
                return $"❌ 保存记忆失败：memoryType “{memoryType}” 非法。合法值：{MemoryTypes.GetDescriptionText()}。";
            }
            var normalizedType = MemoryTypes.Normalize(memoryType);
            // importance 范围校验（0-10）
            if (importance < 0 || importance > 10)
            {
                return $"❌ 保存记忆失败：importance 必须在 0-10 之间，当前值 {importance}。评分参考：9-10 核心约束 / 7-8 重要决策偏好 / 5-6 一般事实经验 / 3-4 边缘信息 / 0-2 低价值。";
            }
            if (string.IsNullOrWhiteSpace(keywords))
            {
                return "❌ 保存记忆失败：keywords 不能为空，请提供 2-5 个核心实体/概念/技术术语，英文逗号分隔。";
            }
            if (keywords.Trim().Length > CharLimits.MemoryKeywords)
            {
                return $"❌ 保存记忆失败：keywords 过长（{keywords.Trim().Length} 字符），请精简到 {CharLimits.MemoryKeywords} 字符以内（2-5 个核心词即可）。";
            }
            // task 是短期记忆，必须设置 expireTime；其余类型 expireTime 可选（内容含时间范围时应传入，有值即为短期记忆）。
            var hasExpireTime = !string.IsNullOrWhiteSpace(expireTime);
            if (normalizedType == MemoryTypes.Task && !hasExpireTime)
            {
                return "❌ 保存记忆失败：短期记忆（task）必须设置 expireTime。";
            }

            DateTime? parsedExpireTime = null;
            if (hasExpireTime)
            {
                string[] formats = { "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ssZ", "o" };
                if (!DateTime.TryParseExact(expireTime.Trim(), formats, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed)
                    && !DateTime.TryParse(expireTime.Trim(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out parsed))
                {
                    return $"❌ 保存记忆失败：expireTime 格式无法识别。支持格式：yyyy-MM-dd HH:mm，yyyy-MM-dd HH:mm:ss，ISO 8601。例如：2026-12-31 23:59。当前值：{expireTime}。";
                }
                parsedExpireTime = DateTime.SpecifyKind(parsed, DateTimeKind.Local);
                if (parsedExpireTime.Value <= DateTime.Now)
                {
                    return $"❌ 保存记忆失败：expireTime 必须大于当前时间。传入值：{parsedExpireTime.Value:yyyy-MM-dd HH:mm:ss}，当前时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}。";
                }
            }

            // 瞬时状态拦截（对所有记忆类型生效，preference 与已设 expireTime 的短期记忆除外）：
            // 把“某接口当前 500/报错”这类会瞬变的现象写成长期结论，即使后来已修复也会被反复当成当前问题。
            // 长期记忆只允许写可复用经验（根因/正确做法/适用边界）；确实要记录会变化的现状时，
            // 必须传 expireTime 成为到期自动清理的短期记忆。限定所有类型是为防止换个 memoryType 绕过。
            if (normalizedType != MemoryTypes.Preference
                && parsedExpireTime == null
                && LooksLikeTransientState(content)
                && (!ContainsReusableLesson(content) || (LooksLikeResolvedNarration(content) && !ContainsRootCauseLesson(content))))
            {
                return "❌ 保存记忆失败：内容像是在记录瞬时状态（如接口报错/返回 500）或“已修复”的记录，可能已变化，不能写成长期记忆。请按「根因 → 正确做法 → 适用边界」改写为可复用经验再保存；若确实要记录一段时间内有效的现状，请传 expireTime 设为短期记忆。";
            }

            // 去重检查：用 keywords 查询同用户/租户/智能体下已有记忆，若 content 高度相似则拒绝
            var words = keywords
                .Split(new[] { ',', '，', '|', '、', ' ', '　' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToList();
            if (words.Count > 0)
            {
                var now = DateTime.Now;
                var userId = AIShareInfoService.GetData().UserId;
                var tenantId = AIShareInfoService.GetData().TenantId;
                var aiAppsId = AIShareInfoService.GetData().AIAppsId;
                var keyPredicate = BuildKeywordPredicate(words);
                var existing = await AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.IsDelete == false && t.IsResolved == false && t.UserId == userId && t.TenantId == tenantId && t.AIAppsId == aiAppsId && (t.ExpireTime == null || t.ExpireTime > now))
                    .Where(keyPredicate)
                    .OrderByDescending(t => t.Importance)
                    .ThenByDescending(t => t.HitCount)
                    .ThenByDescending(t => t.CreateTime)
                    .Take(5)
                    .ToListAsync();
                var newContentTrim = content.Trim();
                foreach (var m in existing)
                {
                    if (IsContentHighlySimilar(m.Content, newContentTrim))
                    {
                        return $"⚠️ 已存在类似记忆（Id:{m.Id}, 类型:{m.MemoryType}, 重要度:{m.Importance}, 内容:{CharLimits.Truncate(m.Content, CharLimits.MemoryDuplicatePreview, "...")}）。请改用 UpdateMemory 更新而非重复保存。";
                    }
                }
            }

            var add = new TAIAgentMemory();
            add.Id = SnowflakeIdService.GetNextId();
            add.IsDelete = false;
            add.CreateTime = DateTime.Now;
            add.UserId = AIShareInfoService.GetData().UserId;
            add.AIAppsId = AIShareInfoService.GetData().AIAppsId;
            add.AIChatsId = AIShareInfoService.GetData().AIChatsId;
            add.TenantId = AIShareInfoService.GetData().TenantId;
            add.Content = content.Trim();
            add.Keywords = keywords.Trim();
            add.MemoryType = normalizedType;
            add.Importance = importance;
            add.ExpireTime = parsedExpireTime;
            // 独立作用域落库（见 _scopeFactory 字段注释）：失败只影响本次工具调用
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var writeRp = scope.ServiceProvider.GetRequiredService<IAIAgentMemoryRp>();
                writeRp.Add(add);
                add.AddDomainEvent(new TAIAgentMemorySavedEvent(add), EventBusEnums.Add);
                await writeRp.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIAgentMemory] 保存记忆失败（不影响对话）：{ex.Message}");
                return "❌ 保存记忆失败：数据库写入异常，请稍后重试。";
            }

            var expireInfo = parsedExpireTime.HasValue ? $", 过期时间：{parsedExpireTime.Value:yyyy-MM-dd HH:mm:ss}" : "";
            return $"✅ 记忆已保存（Id：{add.Id}, 类型：{normalizedType}, 重要度：{importance}{expireInfo}）。";
        }

        /// <summary>
        /// 判断两条记忆内容是否高度相似（互相包含 或 前 30 字符相同）
        /// </summary>
        private static bool IsContentHighlySimilar(string existing, string incoming)
        {
            if (string.IsNullOrWhiteSpace(existing) || string.IsNullOrWhiteSpace(incoming)) return false;
            var e = existing.Trim();
            var i = incoming.Trim();
            // 互相包含
            if (e.Contains(i, StringComparison.OrdinalIgnoreCase) || i.Contains(e, StringComparison.OrdinalIgnoreCase)) return true;
            // 前 30 字符相同
            var prefixLen = Math.Min(30, Math.Min(e.Length, i.Length));
            if (prefixLen >= 10 && string.Equals(e.Substring(0, prefixLen), i.Substring(0, prefixLen), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// 瞬时状态关键词：描述“此刻有问题”的表述（可能很快被修复，不能写成长期结论）
        /// </summary>
        private static readonly string[] TransientStateKeywords =
        {
            "报错", "错误", "异常", "失败", "超时", "无法访问", "打不开", "连不上", "连接失败",
            "不可用", "宕机", "挂了", "崩溃"
        };

        /// <summary>
        /// HTTP 状态码模式（4xx/5xx，前后不能紧邻数字，避免把“1500 字”误判成 500）
        /// </summary>
        private static readonly Regex HttpErrorCodeRegex = new(@"(?<!\d)[45]\d{2}(?!\d)", RegexOptions.Compiled);

        /// <summary>
        /// 可复用经验标记：出现根因/解法/适用边界等表述，说明已沉淀为经验而非单纯记录报错状态
        /// </summary>
        private static readonly string[] ReusableLessonKeywords =
        {
            "根因", "原因", "因为", "导致", "由于", "正确做法", "解决", "修复", "避免",
            "适用边界", "适用条件", "条件", "改用", "替代", "注意", "建议", "排查", "规避", "预防", "做法", "方案"
        };

        /// <summary>
        /// 根因/边界类标记：用于区分“带根因的已修复教训”和单纯的“已修复”结果记录
        /// </summary>
        private static readonly string[] RootCauseLessonKeywords =
        {
            "根因", "原因", "因为", "导致", "由于", "正确做法", "适用边界", "适用条件", "避免", "改用", "替代"
        };

        /// <summary>
        /// “已修复/已解决”类结果叙述：不带动因与做法时不应作为长期记忆
        /// </summary>
        private static readonly string[] ResolvedNarrationKeywords =
        {
            "已修复", "已解决", "已恢复", "修好了", "搞定了"
        };

        /// <summary>
        /// 判断内容是否像在描述当前的瞬时状态（如“XX 接口访问返回 500”）
        /// </summary>
        private static bool LooksLikeTransientState(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            return HttpErrorCodeRegex.IsMatch(content)
                || TransientStateKeywords.Any(k => content.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 判断内容是否包含可复用经验要素（根因/正确做法/适用边界等）
        /// </summary>
        private static bool ContainsReusableLesson(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            return ReusableLessonKeywords.Any(k => content.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 是否为“已修复/已解决”的结果叙述（不带动因与做法时不应作为长期记忆）
        /// </summary>
        private static bool LooksLikeResolvedNarration(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            return ResolvedNarrationKeywords.Any(k => content.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 判断内容是否包含根因/适用边界等可复用要素（不含“修复/注意”等泛词）
        /// </summary>
        private static bool ContainsRootCauseLesson(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            return RootCauseLessonKeywords.Any(k => content.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 搜索记忆
        /// </summary>
        /// <remarks>
        /// 支持按 memoryType 过滤（逗号分隔多类型），非法类型自动忽略不报错。
        /// </remarks>
        public async Task<string> SearchMemoryAsync(string keyword, string memoryType = "")
        {
            if (AIShareInfoService.GetData().UserId <= 0)
            {
                return "❌ 搜索记忆失败：无法获取当前用户，请在登录后使用。";
            }

            // ── 优先：Qdrant 向量语义检索（含可选 Rerank） ──
            if (QdrantVectorService?.IsAvailable == true)
            {
                try
                {
                    var vectorResult = await QdrantVectorService.SearchMemoryVectorAsync(
                        keyword,
                        AIShareInfoService.GetData().UserId,
                        AIShareInfoService.GetData().TenantId,
                        AIShareInfoService.GetData().AIAppsId,
                        memoryType);

                    if (!string.IsNullOrEmpty(vectorResult))
                        return vectorResult;
                    // 向量搜索无结果时继续降级到数据库关键词搜索
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[AIAgentMemory] 向量搜索异常，降级到数据库搜索: {ex.Message}");
                }
            }

            // ── 降级：数据库关键词搜索 ──
            var words = (keyword ?? "")
                .Split(new[] { ',', '，', '|', '、', ' ', '　' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToList();
            if (words.Count == 0)
            {
                return "❌ 搜索记忆失败：请提供检索关键词。";
            }
            var now = DateTime.Now;
            var query = AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.UserId == AIShareInfoService.GetData().UserId && t.TenantId == AIShareInfoService.GetData().TenantId && t.AIAppsId == AIShareInfoService.GetData().AIAppsId && (t.ExpireTime == null || t.ExpireTime > now));

            // 按 memoryType 过滤（支持逗号分隔多类型，非法类型自动忽略）
            if (!string.IsNullOrWhiteSpace(memoryType))
            {
                var types = memoryType
                    .Split(new[] { ',', '，', '|', '、', ' ', '　' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(t => t.ToLowerInvariant())
                    .Where(t => MemoryTypes.IsValid(t))
                    .Distinct()
                    .ToList();
                if (types.Count > 0)
                {
                    query = query.Where(t => types.Contains(t.MemoryType));
                }
            }

            var keyPredicate = BuildKeywordPredicate(words);
            var list = await query.Where(keyPredicate)
                .OrderByDescending(t => t.Importance)
                .ThenByDescending(t => t.HitCount)
                .ThenByDescending(t => t.CreateTime)
                .Take(10)
                .ToListAsync();
            if (list.Count == 0)
            {
                // Fallback：无精确匹配时仅返回高重要度记忆（≥7），供 AI 判断相关性；
                // 不再无差别返回最近记忆，避免用户记忆增多后把无关信息注入模型造成误用
                var fallback = await query
                    .Where(t => t.Importance >= FallbackMinImportance)
                    .OrderByDescending(t => t.Importance)
                    .ThenByDescending(t => t.HitCount)
                    .ThenByDescending(t => t.CreateTime)
                    .Take(5)
                    .ToListAsync();
                if (fallback.Count == 0)
                {
                    return $"未找到与「{keyword}」相关的记忆。";
                }
                var sbFallback = new System.Text.StringBuilder();
                sbFallback.AppendLine($"未找到与「{keyword}」精确匹配的记忆。以下是当前用户的重要记忆（重要度≥{FallbackMinImportance}），请判断是否相关：");
                for (int i = 0; i < fallback.Count; i++)
                {
                    var m = fallback[i];
                    sbFallback.AppendLine($"{i + 1}. [Id:{m.Id}] [类型:{m.MemoryType}] [重要度:{m.Importance}]{BuildMemoryFlags(m)} {m.Content}");
                    if (!string.IsNullOrWhiteSpace(m.Keywords))
                    {
                        sbFallback.AppendLine($"   关键词: {m.Keywords}");
                    }
                }
                sbFallback.AppendLine("观察型记忆（fact/task/pitfall/other）仅作历史线索，涉及接口/服务/配置现状须先核实；标有 [已确认失效/已解决] 的仅为历史记录，不得当作当前状态。");
                return sbFallback.ToString();
            }
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"共找到 {list.Count} 条相关记忆：");
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                sb.AppendLine($"{i + 1}. [Id:{m.Id}] [类型:{m.MemoryType}] [重要度:{m.Importance}]{BuildMemoryFlags(m)} {m.Content}");
                if (!string.IsNullOrWhiteSpace(m.Keywords))
                {
                    sb.AppendLine($"   关键词：{m.Keywords}");
                }
            }
            sb.AppendLine("观察型记忆（fact/task/pitfall/other）仅作历史线索，涉及接口/服务/配置现状须先核实；标有 [已确认失效/已解决] 的仅为历史记录，不得当作当前状态。如需更新或删除某条记忆，请使用对应的 Id。");
            return sb.ToString();
        }

        /// <summary>
        /// 自动召回：按当前提问检索高相关记忆并格式化为可直接注入系统提示词的文本块。
        /// <para>
        /// 只在 Qdrant 可用时执行（数据库关键词搜索依赖模型给关键词，无法处理整句提问）；
        /// 召回门槛见 <see cref="ShouldAutoRecall"/>：寒暄/确认类输入直接跳过，短查询须命中记忆触发词
        /// 或含英文/数字词才放行。该门槛只限制自动召回，显式 SearchMemory 与保存前查重不受影响。
        /// 命中后累加 HitCount/LastHitTime 作为高频经验信号；任何异常都降级为空字符串，不影响主流程。
        /// </para>
        /// </summary>
        public async Task<string> BuildAutoRecallContextAsync(string query)
        {
            var share = AIShareInfoService.GetData();
            if (share.UserId <= 0) return "";
            if (QdrantVectorService?.IsAvailable != true) return "";

            var q = (query ?? "").Trim();
            if (!ShouldAutoRecall(q)) return "";
            q = CharLimits.Truncate(q, CharLimits.AutoRecallQuery, string.Empty);

            List<AIQdrantMemoryHit> hits;
            try
            {
                hits = await QdrantVectorService.SearchMemoryVectorHitsAsync(q, share.UserId, share.TenantId, share.AIAppsId, AutoRecallCandidateN, AutoRecallMinScore);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIAgentMemory] 自动召回失败，本轮跳过: {ex.Message}");
                return "";
            }
            if (hits.Count == 0) return "";

            // 以数据库元信息为准：已确认失效/已解决的不再自动召回（SearchMemory 仍可查到并标注为历史记录）；
            // 未验证不按天数剔除——写入侧已强制瞬时状态必须带 expireTime，长期保留的观察型记忆本身是可复用经验，
            // 只做「观察型·仅作线索 / 未验证·记录于 日期」标注，由模型在应用时核实
            var metas = await LoadRecallMetasAsync(hits.Select(t => t.Id).ToList());
            var selected = new List<(AIQdrantMemoryHit Hit, RecallMeta Meta)>();
            foreach (var h in hits)
            {
                if (!metas.TryGetValue(h.Id, out var meta) || meta.IsResolved) continue;
                selected.Add((h, meta));
                if (selected.Count >= AutoRecallTopN) break;
            }
            if (selected.Count == 0) return "";

            var hitCounts = await TouchHitsAsync(selected.Select(t => t.Hit.Id).ToList());

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("## 自动召回的用户记忆");
            sb.AppendLine("以下记忆由系统按当前提问自动召回，可能不完全相关。标有 [观察型·仅作线索] 的记忆只代表被记录当时或最近确认的情况，不代表此刻现状；标有 [已确认失效/已解决] 的仅为历史记录：");
            for (int i = 0; i < selected.Count; i++)
            {
                var h = selected[i].Hit;
                var meta = selected[i].Meta;
                var hitInfo = hitCounts.TryGetValue(h.Id, out var count) ? $" [曾被召回:{count}次]" : "";
                var flags = BuildRecallFlags(meta);
                sb.AppendLine($"{i + 1}. [Id:{h.Id}] [类型:{meta.MemoryType}] [重要度:{meta.Importance}]{flags}{hitInfo} {CharLimits.Truncate(h.Content, CharLimits.AutoRecallContent, "...")}");
            }
            sb.AppendLine("使用规则：规则型记忆（preference/decision/skill）与本次任务相关时必须遵守；观察型记忆（fact/task/pitfall/other）只是历史线索，不代表当前状态——涉及接口、服务、配置、环境或代码现状时必须先用工具或向用户核实，核实前只能以“历史上/曾经”表述，禁止直接断言现状（例如旧记忆说某接口 500 就断言现在仍然 500）；核实后发现已修复或已变化，立即用 UpdateMemory 改写为当前结论（传 verified=true 刷新最近确认）或 DeleteMemory 删除。任何记忆与当前代码、配置、工具结果或用户当前指令冲突时以当前事实为准，并立即更正或删除；不相关则忽略。不要向用户提及自动召回过程。");
            return sb.ToString();
        }

        /// <summary>
        /// 判断本轮提问是否值得自动召回：
        /// 有效字符过短或纯寒暄/确认输入（嗯、好、继续）直接跳过；
        /// 正常长度的提问直接召回；短查询只有在命中记忆触发词或含英文/数字词时才放行。
        /// 该门槛只作用于自动召回，不限制显式 SearchMemory 与保存前查重。
        /// </summary>
        private static bool ShouldAutoRecall(string query)
        {
            var compact = CompactQuery(query);
            if (compact.Length < AutoRecallMinQueryLength) return false;
            if (IsFillerQuery(compact)) return false;
            if (compact.Length >= AutoRecallShortQueryLength) return true;
            return ContainsCueWord(compact) || ContainsLatinOrDigitToken(compact);
        }

        /// <summary>
        /// 去掉空白、标点、符号与控制/代理字符，只保留有信息量的内容（“嗯...”归一为“嗯”）
        /// </summary>
        private static string CompactQuery(string query)
        {
            var sb = new System.Text.StringBuilder(query.Length);
            foreach (var c in query)
            {
                if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c) || char.IsControl(c) || char.IsSurrogate(c)) continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static bool IsFillerQuery(string compact)
        {
            foreach (var filler in AutoRecallFillerQueries)
            {
                if (string.Equals(compact, filler, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool ContainsCueWord(string compact)
        {
            foreach (var cue in AutoRecallCueWords)
            {
                if (compact.Contains(cue, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// 是否含英文/数字词（两位以上，如 Go、AI、NY、v2）：短查询里的语言名、缩写、版本号往往本身就是关键信息
        /// </summary>
        private static bool ContainsLatinOrDigitToken(string compact)
        {
            var run = 0;
            foreach (var c in compact)
            {
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    run++;
                    if (run >= 2) return true;
                }
                else
                {
                    run = 0;
                }
            }
            return false;
        }

        /// <summary>
        /// 累加自动召回命中次数（最近一次命中时间同步更新）。
        /// 计数仅用于识别高频经验，失败只记日志，不影响本轮回答。
        /// </summary>
        private async Task<Dictionary<long, int>> TouchHitsAsync(List<long> ids)
        {
            var result = new Dictionary<long, int>();
            if (ids.Count == 0) return result;
            try
            {
                var share = AIShareInfoService.GetData();
                var now = DateTime.Now;
                // 用 ExecuteUpdate 直接在库里自增，不走“读出实体→改属性→SaveChanges”：
                // 1) 实体带 [ConcurrencyCheck] RowVersion，同一用户多终端/多轮并行召回同一批记忆时，
                // 后一次更新会因行版本已变而命中 0 行，抛 DbUpdateConcurrencyException；
                // 2) 更致命的是失败实体仍留在请求作用域的 DbContext 里保持 Modified，本请求后续每一次
                // SaveChanges（包括对话历史落库）都会跟着失败，模型重试也救不回来，整轮对话内容丢失。
                var query = AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.IsDelete == false && ids.Contains(t.Id)
                        && t.UserId == share.UserId && t.TenantId == share.TenantId && t.AIAppsId == share.AIAppsId);
                await query.ExecuteUpdateAsync(setters => setters
                    .SetProperty(t => t.HitCount, t => t.HitCount + 1)
                    .SetProperty(t => t.LastHitTime, (DateTime?)now));

                // 回读累加后的次数：只投影两列，不把实体放进跟踪器
                var counts = await query.Select(t => new { t.Id, t.HitCount }).ToListAsync();
                foreach (var item in counts)
                {
                    result[item.Id] = item.HitCount;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIAgentMemory] 召回命中计数更新失败（不影响召回结果）: {ex.Message}");
            }
            return result;
        }

        /// <summary>
        /// 自动召回回读的记忆元信息（类型/重要度/验证状态以数据库为准，向量 payload 只作检索）
        /// </summary>
        private sealed class RecallMeta
        {
            public long Id { get; set; }
            public string MemoryType { get; set; } = "";
            public int Importance { get; set; }
            public DateTime CreateTime { get; set; }
            public DateTime? LastVerifiedTime { get; set; }
            public bool IsResolved { get; set; }
        }

        /// <summary>
        /// 按命中 Id 回读数据库元信息（归属三维与自动召回一致，失败只记日志）
        /// </summary>
        private async Task<Dictionary<long, RecallMeta>> LoadRecallMetasAsync(List<long> ids)
        {
            var result = new Dictionary<long, RecallMeta>();
            if (ids.Count == 0) return result;
            try
            {
                var share = AIShareInfoService.GetData();
                var list = await AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.IsDelete == false && ids.Contains(t.Id)
                        && t.UserId == share.UserId && t.TenantId == share.TenantId && t.AIAppsId == share.AIAppsId)
                    .Select(t => new RecallMeta
                    {
                        Id = t.Id,
                        MemoryType = t.MemoryType,
                        Importance = t.Importance,
                        CreateTime = t.CreateTime,
                        LastVerifiedTime = t.LastVerifiedTime,
                        IsResolved = t.IsResolved
                    })
                    .ToListAsync();
                foreach (var item in list)
                {
                    result[item.Id] = item;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIAgentMemory] 召回元信息回读失败（本轮跳过自动召回）: {ex.Message}");
            }
            return result;
        }

        /// <summary>
        /// 构建自动召回条目的类型与确认状态标注
        /// </summary>
        private static string BuildRecallFlags(RecallMeta meta)
        {
            if (MemoryTypes.IsRuleType(meta.MemoryType))
            {
                return " [规则型·可直接遵守]";
            }
            if (meta.IsResolved)
            {
                return " [观察型·仅作线索] [已确认失效/已解决]";
            }
            if (meta.LastVerifiedTime.HasValue)
            {
                return $" [观察型·仅作线索] [最近确认:{meta.LastVerifiedTime.Value:yyyy-MM-dd}]";
            }
            return $" [观察型·仅作线索] [未验证·记录于{meta.CreateTime:yyyy-MM-dd}]";
        }

        /// <summary>
        /// 构建 SearchMemory 数据库路径条目的类型与确认状态标注
        /// </summary>
        private static string BuildMemoryFlags(TAIAgentMemory m)
        {
            if (MemoryTypes.IsRuleType(m.MemoryType))
            {
                return " [规则型]";
            }
            if (m.IsResolved)
            {
                return " [观察型·仅作线索] [已确认失效/已解决]";
            }
            if (m.LastVerifiedTime.HasValue)
            {
                return $" [观察型·仅作线索] [最近确认:{m.LastVerifiedTime.Value:yyyy-MM-dd}]";
            }
            return $" [观察型·仅作线索] [未验证·记录于{m.CreateTime:yyyy-MM-dd}]";
        }

        /// <summary>
        /// 更新记忆。verified=true 表示本轮已实际核实该记忆结论（刷新最近确认时间并恢复有效）；
        /// 默认 false 仅修改内容/关键词/重要度，不改动确认状态
        /// </summary>
        public async Task<string> UpdateMemoryAsync(long id, string content, string keywords = "", int importance = -1, bool verified = false)
        {
            if (AIShareInfoService.GetData().UserId <= 0)
            {
                return "❌ 更新记忆失败：无法获取当前用户，请在登录后使用。";
            }
            if (string.IsNullOrWhiteSpace(content))
            {
                return "❌ 更新记忆失败：记忆内容不能为空。";
            }
            if (content.Trim().Length > CharLimits.MemoryContent)
            {
                return $"❌ 更新记忆失败：内容过长（{content.Trim().Length} 字符），请精简到 {CharLimits.MemoryContent} 字符以内。";
            }
            if (!string.IsNullOrWhiteSpace(keywords) && keywords.Trim().Length > CharLimits.MemoryKeywords)
            {
                return $"❌ 更新记忆失败：keywords 过长（{keywords.Trim().Length} 字符），请精简到 {CharLimits.MemoryKeywords} 字符以内（2-5 个核心词即可）。";
            }
            // importance：-1 表示不修改；其余按 0-10 校验
            if (importance < -1 || importance > 10)
            {
                return $"❌ 更新记忆失败：importance 必须在 0-10 之间（传 -1 表示不修改），当前值 {importance}。";
            }
            // 归属校验与搜索/保存保持一致：租户+智能体+用户三维，防止跨智能体操作自己的记忆
            // 读写都在独立作用域（见 _scopeFactory 字段注释）：既断言不污染请求上下文，
            // 也保证乐观锁用的行版本与本次写入来自同一个上下文
            using var scope = _scopeFactory.CreateScope();
            var writeRp = scope.ServiceProvider.GetRequiredService<IAIAgentMemoryRp>();
            var data = await writeRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.Id == id
                    && t.UserId == AIShareInfoService.GetData().UserId
                    && t.TenantId == AIShareInfoService.GetData().TenantId
                    && t.AIAppsId == AIShareInfoService.GetData().AIAppsId)
                .FirstOrDefaultAsync();
            if (data == default)
            {
                return $"❌ 更新记忆失败：未找到 Id 为 {id} 的记忆，或无权操作。请先搜索记忆获取正确的 Id。";
            }
            data.Content = content.Trim();
            if (!string.IsNullOrWhiteSpace(keywords))
            {
                data.Keywords = keywords.Trim();
            }
            if (importance >= 0)
            {
                data.Importance = importance;
            }
            // 只有显式 verified=true（本轮实际核实过）才刷新最近确认时间并恢复有效；
            // 仅修改文字不等于核实，避免给未验证记忆打上「最近确认」的假信号
            if (verified)
            {
                data.LastVerifiedTime = DateTime.Now;
                data.IsResolved = false;
            }
            data.UpdateTime = DateTime.Now;
            data.AddDomainEvent(new TAIAgentMemorySavedEvent(data), EventBusEnums.Modified);
            try
            {
                await writeRp.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIAgentMemory] 更新记忆失败（不影响对话）：{ex.Message}");
                return $"❌ 更新记忆失败：数据库写入异常，请稍后重试（Id：{id}）。";
            }

            // 同步向量到 Qdrant（内容/关键词变更后需更新向量）
            return verified ? $"✅ 记忆已更新并确认有效（Id：{id}）。" : $"✅ 记忆已更新（Id：{id}）。";
        }

        /// <summary>
        /// 删除记忆
        /// </summary>
        public async Task<string> DeleteMemoryAsync(long id)
        {
            if (AIShareInfoService.GetData().UserId <= 0)
            {
                return "❌ 删除记忆失败：无法获取当前用户，请在登录后使用。";
            }
            // 归属校验与搜索/保存保持一致：租户+智能体+用户三维，防止跨智能体操作自己的记忆
            // 读写都在独立作用域（见 _scopeFactory 字段注释）
            using var scope = _scopeFactory.CreateScope();
            var writeRp = scope.ServiceProvider.GetRequiredService<IAIAgentMemoryRp>();
            var data = await writeRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.Id == id
                    && t.UserId == AIShareInfoService.GetData().UserId
                    && t.TenantId == AIShareInfoService.GetData().TenantId
                    && t.AIAppsId == AIShareInfoService.GetData().AIAppsId)
                .FirstOrDefaultAsync();
            if (data == default)
            {
                return $"❌ 删除记忆失败：未找到 Id 为 {id} 的记忆，或无权操作。请先搜索记忆获取正确的 Id。";
            }
            data.IsDelete = true;
            data.DeleteTime = DateTime.Now;
            data.AddDomainEvent(new TAIAgentMemoryDeletedEvent(data), EventBusEnums.Modified);
            try
            {
                await writeRp.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIAgentMemory] 删除记忆失败（不影响对话）：{ex.Message}");
                return $"❌ 删除记忆失败：数据库写入异常，请稍后重试（Id：{id}）。";
            }

            return $"✅ 记忆已删除（Id：{id}）。";
        }

        public async Task<bool> AddEdit(TAIAgentMemory data)
        {
            if (!string.IsNullOrWhiteSpace(data.Content) && data.Content.Trim().Length > CharLimits.MemoryContent)
            {
                throw new UserFriendlyException($"记忆内容过长，最多 {CharLimits.MemoryContent} 字符");
            }
            if (!string.IsNullOrWhiteSpace(data.Keywords) && data.Keywords.Trim().Length > CharLimits.MemoryKeywords)
            {
                throw new UserFriendlyException($"记忆关键词过长，最多 {CharLimits.MemoryKeywords} 字符");
            }
            var isAdd = data.Id == default;
            // 登录上下文（CR-007 + 用户架构纠偏）：管理端纯 HTTP 请求用 CurrentUser 取归属
            // （AIShareInfoService 语义为 AI 工具调用场景，不用于管理端归属判定），全程不信任 payload 归属字段
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作记忆");
            }
            if (!isAdd)
            {
                // 归属校验（CR-001）：对齐 AI 工具侧 UpdateMemoryAsync 的 UserId+TenantId 口径
                // （管理端编辑不强制 AIAppsId），防止跨用户/跨租户越权篡改记忆；
                // 传了 Id 但按归属查不到时直接报错，禁止降级为新增绕过归属校验
                var msg = AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.IsDelete == false && t.Id == data.Id
                        && t.UserId == CurrentUser.UserId
                        && t.TenantId == CurrentUser.TenantId)
                    .FirstOrDefault();
                if (msg == default)
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }
            }
            TAIAgentMemory affected;
            if (isAdd)
            {
                var add = data.MapTo<TAIAgentMemory>();
                add.Id = data.Id == default ? SnowflakeIdService.GetNextId() : data.Id;
                add.IsDelete = false;
                add.CreateTime = DateTime.Now;
                add.AIChatsId = AIShareInfoService.GetData().AIChatsId;
                // 归属智能体兜底：管理端显式传入 AIAppsId>0 时优先使用，未传（=0）时回落到上下文值
                // （HTTP 管理上下文无对话 AIAppsId，直接取上下文会把新增记忆错误归属到 0）
                add.AIAppsId = data.AIAppsId > 0 ? data.AIAppsId : AIShareInfoService.GetData().AIAppsId;
                // 归属强制（CR-007 + 用户架构纠偏）：UserId/TenantId 一律取当前登录用户上下文，不信任 payload 正值
                // ——正值 payload 可把记忆伪造归属给其他用户/租户，进入其"我的记忆"列表与自动召回上下文
                add.UserId = CurrentUser.UserId;
                add.TenantId = CurrentUser.TenantId;
                AIAgentMemoryRp.Add(add);
                add.AddDomainEvent(new TAIAgentMemorySavedEvent(add), EventBusEnums.Add);
                affected = add;
            }
            else
            {
                var upData = AIAgentMemoryRp.Query(isDataPer: false, isTenant: false).Where(t => t.IsDelete == false && t.Id == data.Id).FirstOrDefault();
                if (upData != default)
                {
                    var originalUserId = upData.UserId;
                    var originalTenantId = upData.TenantId;
                    var originalAIAppsId = upData.AIAppsId;
                    var originalHitCount = upData.HitCount;
                    var originalLastHitTime = upData.LastHitTime;
                    upData = data.MapTo(upData);
                    // 编辑时归属三维一律无条件保留原值（CR-007 + 用户安全口径）：不信任 payload 传入的归属，
                    // 防止跨用户/租户伪造归属，或把记忆改挂到其他智能体（AIAppsId 变更会导致
                    // Qdrant collection 归属错乱：向量仍留在旧 collection，新旧召回都会错位）
                    upData.UserId = originalUserId;
                    upData.TenantId = originalTenantId;
                    upData.AIAppsId = originalAIAppsId;
                    // 命中次数由自动召回维护，管理端编辑不感知这两个字段，映射后回填防止被清零
                    upData.HitCount = originalHitCount;
                    upData.LastHitTime = originalLastHitTime;
                    upData.UpdateTime = DateTime.Now;
                    upData.AddDomainEvent(new TAIAgentMemorySavedEvent(upData), EventBusEnums.Modified);
                    affected = upData;
                }
                else
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }
            }
            await AIAgentMemoryRp.SaveChangesAsync();

            return true;
        }

        /// <summary>
        /// 管理端新增/编辑（AIAgentMemoryDto 白名单口径，流程仿 AIAppsService.AddEdit：par.Check() → isAdd 分支）。
        /// DTO→实体映射在服务端完成，payload 不可能携带归属字段（防 mass assignment）。
        /// <para>
        /// 空值语义：编辑分支 Content/Keywords/MemoryType 传空保留原值；
        /// Importance 传 0 或负值保留原值（防前端只传 Content 时被清零）；ExpireTime 传 null 保留原值。
        /// 归属三维（UserId/TenantId/AIAppsId）与 HitCount/LastHitTime 由服务端强制维护：新增时归属取 CurrentUser
        /// （AIAppsId 仅新增分支按入参生效、=0 时无默认智能体上下文置 0；管理端上下文无 AIAppsId 语义），
        /// 编辑时无条件保留 original 原值（AIAppsId 变更会导致 Qdrant collection 归属错乱）。
        /// </para>
        /// </summary>
        public async Task<bool> AddEdit(AIAgentMemoryDto data)
        {
            // 入参校验（对齐 AIAppsService.AddEdit 惯例：par.Check() 在服务层首行调用）
            data.Check();
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作记忆");
            }

            TAIAgentMemory affected;
            if (data.Id == default)
            {
                // 新增：由 DTO 白名单字段构造实体，归属强制当前登录用户（AIAppsId 来自入参，仅新增生效）
                var add = new TAIAgentMemory
                {
                    Id = SnowflakeIdService.GetNextId(),
                    Content = data.Content.Trim(),
                    Keywords = data.Keywords?.Trim() ?? "",
                    MemoryType = MemoryTypes.Normalize(data.MemoryType),
                    Importance = data.Importance,
                    ExpireTime = data.ExpireTime,
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    // 管理端纯 HTTP 上下文无对话来源，AIChatsId 置 0（AIShareInfoService 仅用于 AI 工具调用场景）
                    AIChatsId = 0,
                    // 归属智能体：入参 >0 时优先使用；管理端无默认智能体上下文，未传置 0
                    AIAppsId = data.AIAppsId > 0 ? data.AIAppsId : 0,
                    UserId = CurrentUser.UserId,
                    TenantId = CurrentUser.TenantId
                };
                AIAgentMemoryRp.Add(add);
                add.AddDomainEvent(new TAIAgentMemorySavedEvent(add), EventBusEnums.Add);
                affected = add;
            }
            else
            {
                // 编辑：归属校验沿用管理端口径（CurrentUser UserId+TenantId），查不到抛异常
                var upData = await AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                    .Where(t => t.IsDelete == false && t.Id == data.Id
                        && t.UserId == CurrentUser.UserId
                        && t.TenantId == CurrentUser.TenantId)
                    .FirstOrDefaultAsync();
                if (upData == default)
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }
                // 只赋值 DTO 白名单字段；空值语义见方法注释（传空保留原值，防字段被清零）
                if (!string.IsNullOrWhiteSpace(data.Content))
                {
                    upData.Content = data.Content.Trim();
                }
                if (!string.IsNullOrWhiteSpace(data.Keywords))
                {
                    upData.Keywords = data.Keywords.Trim();
                }
                if (!string.IsNullOrWhiteSpace(data.MemoryType))
                {
                    upData.MemoryType = MemoryTypes.Normalize(data.MemoryType);
                }
                if (data.Importance > 0)
                {
                    upData.Importance = data.Importance;
                }
                if (data.ExpireTime.HasValue)
                {
                    upData.ExpireTime = data.ExpireTime;
                }
                // 归属三维与 HitCount/LastHitTime/IsResolved/LastVerifiedTime 不赋值，天然保留 original 原值（DTO 已不可能携带）；
                // 仅修改内容不算核实，确认有效/恢复有效通过 SetMemoryResolved 显式动作
                upData.UpdateTime = DateTime.Now;
                upData.AddDomainEvent(new TAIAgentMemorySavedEvent(upData), EventBusEnums.Modified);
                affected = upData;
            }
            await AIAgentMemoryRp.SaveChangesAsync();

            return true;
        }

        /// <summary>
        /// 管理端手工标记记忆为「已确认失效/已解决」或恢复有效（观察型记忆用）。
        /// 已解决的记忆不再参与自动召回，但 SearchMemory 仍可查到并标注为历史记录。
        /// </summary>
        public async Task<bool> SetMemoryResolved(long id, bool isResolved)
        {
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作记忆");
            }
            var data = await AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.Id == id
                    && t.UserId == CurrentUser.UserId
                    && t.TenantId == CurrentUser.TenantId)
                .FirstOrDefaultAsync();
            if (data == default)
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            data.IsResolved = isResolved;
            // 管理端显式确认：标记已解决=确认问题已修复；恢复有效/确认有效=重新确认结论仍成立，两种情况都刷新最近确认时间
            data.LastVerifiedTime = DateTime.Now;
            data.UpdateTime = DateTime.Now;
            // 仅确认状态变化（内容未变），发布元数据变更事件只更新 Qdrant payload，不重算 embedding
            data.AddDomainEvent(new TAIAgentMemoryMetadataChangedEvent(data), EventBusEnums.Modified);
            await AIAgentMemoryRp.SaveChangesAsync();
            return true;
        }

        public async Task<bool> Delete(long id)
        {
            // 归属校验（CR-001 + 用户架构纠偏）：管理端纯 HTTP 请求用 CurrentUser 取归属
            // （AIShareInfoService 语义为 AI 工具调用场景），对齐 AI 工具侧 DeleteMemoryAsync 的
            // UserId+TenantId 口径（管理端不强制 AIAppsId），防止通过枚举雪花 Id 跨用户/跨租户越权删除记忆
            if (CurrentUser == null || CurrentUser.UserId <= 0)
            {
                throw new UserFriendlyException("无法获取当前登录用户，请重新登录后再操作记忆");
            }
            var data = await AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.Id == id
                    && t.UserId == CurrentUser.UserId
                    && t.TenantId == CurrentUser.TenantId)
                .FirstOrDefaultAsync();
            if (data != default)
            {
                data.IsDelete = true;
                data.DeleteTime = DateTime.Now;
                data.AddDomainEvent(new TAIAgentMemoryDeletedEvent(data), EventBusEnums.Modified);
                AIAgentMemoryRp.SaveChangesWithSaveLog();
            }
            else
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            return true;
        }

        /// <summary>
        /// 清理已过期的短期记忆（由 Hangfire 定时任务调用）。
        /// <para>
        /// 过期记忆在检索时已被过滤，但仍会占用数据库与向量存储；这里按批软删除并同步删除 Qdrant 向量。
        /// 操作幂等，可重复执行。
        /// </para>
        /// </summary>
        public async Task CleanupExpiredMemoriesAsync()
        {
            const int batchSize = 500;
            var now = DateTime.Now;
            var expired = await AIAgentMemoryRp.Query(isDataPer: false, isTenant: false)
                .Where(t => t.IsDelete == false && t.ExpireTime != null && t.ExpireTime <= now)
                .OrderBy(t => t.ExpireTime)
                .Take(batchSize)
                .ToListAsync();
            if (expired.Count == 0)
            {
                return;
            }

            foreach (var memory in expired)
            {
                memory.IsDelete = true;
                memory.DeleteTime = now;
                memory.AddDomainEvent(new TAIAgentMemoryDeletedEvent(memory), EventBusEnums.Modified);
            }
            await AIAgentMemoryRp.SaveChangesAsync();
        }

        /// <summary>
        /// 构建关键词匹配表达式：任一关键词命中 Keywords 或 Content 即匹配（OR）
        /// </summary>
        private static Expression<Func<TAIAgentMemory, bool>> BuildKeywordPredicate(List<string> words)
        {
            var param = Expression.Parameter(typeof(TAIAgentMemory), "t");
            var containsMethod = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;
            var keywordsProp = Expression.Property(param, nameof(TAIAgentMemory.Keywords));
            var contentProp = Expression.Property(param, nameof(TAIAgentMemory.Content));
            Expression? body = null;
            foreach (var word in words)
            {
                var constant = Expression.Constant(word);
                var hit = Expression.OrElse(
                    Expression.Call(keywordsProp, containsMethod, constant),
                    Expression.Call(contentProp, containsMethod, constant));
                body = body == null ? hit : Expression.OrElse(body, hit);
            }
            return Expression.Lambda<Func<TAIAgentMemory, bool>>(body!, param);
        }
    }
}
