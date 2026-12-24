using kevin.AI.AgentFramework.Interfaces;
using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Enums;
using Kevin.RAG.Ollama;
using Kevin.RAG.Qdrant.Models;
using Kevin.RAG.Rerank;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace kevin.Application.Services.AI.Tools
{
    /// <summary>
    /// 智能体记忆向量服务 —— 基于 Qdrant 向量数据库的语义检索层。
    /// <para>
    /// 由 <see cref="AIAgentMemoryService"/> 调用，作为记忆的「优先通道」：
    /// 写入时同步生成向量并存入 Qdrant，搜索时优先语义检索，失败时由调用方降级到数据库关键词搜索。
    /// </para>
    /// <para>
    /// 依赖链：OllamaApiService（Embedding 生成）→ QdrantClient（向量存取）→ AliRerankService（可选重排）
    /// </para>
    /// </summary>
    public class AIQdrantAgentMemoryService : IAIQdrantAgentMemoryService
    {
        #region 字段与构造

        private readonly QdrantClient? _qdrantClient;
        private readonly IOllamaApiService? _ollamaApiService;
        private readonly IRerankService? _rerankService;
        private readonly int _embeddingSize;

        /// <summary>
        /// 记忆集合名前缀，完整名称为 {前缀}_{tenantId}_{aiAppsId}_{userId}（租户+智能体+用户三维隔离）
        /// </summary>
        private const string CollectionPrefix = "ai_memory";

        /// <summary>
        /// 搜索时从 Qdrant 拉取的候选数（大于最终返回数，留出防御性校验与 Rerank 重排余量）
        /// </summary>
        private const int SearchFetchLimit = 50;

        /// <summary>
        /// 最终返回给调用方的最大记忆条数
        /// </summary>
        private const int MaxReturnCount = 10;

        /// <summary>
        /// Qdrant 相似度阈值：低于该值的候选视为无关噪声直接丢弃（余弦相似度 0~1，可按 embedding 模型调整）
        /// </summary>
        private const float MinVectorScore = 0.4f;

        /// <summary>
        /// 综合排序权重：相关性得分占 70%，importance（0-10 归一化）占 30%
        /// </summary>
        private const double RelevanceWeight = 0.7;
        private const double ImportanceWeight = 0.3;

        public AIQdrantAgentMemoryService(IServiceProvider serviceProvider)
        {
            // 从服务容器安全解析依赖：未注册时为 null，服务自动降级而非启动报错
            _ollamaApiService = serviceProvider.GetService<IOllamaApiService>();
            _rerankService = serviceProvider.GetService<IRerankService>();

            var qdrantConfig = serviceProvider.GetService<IOptionsMonitor<QdrantClientSetting>>();
            if (qdrantConfig == null) return;

            _embeddingSize = qdrantConfig.CurrentValue.MemoryEmbeddingSize;

            var url = qdrantConfig.CurrentValue.Url;
            if (string.IsNullOrEmpty(url)) return;

            try
            {
                var apiKey = qdrantConfig.CurrentValue.ApiKey;
                var thumbprint = qdrantConfig.CurrentValue.CertificateThumbprint;

                if (!string.IsNullOrEmpty(apiKey))
                {
                    var channel = QdrantChannel.ForAddress(url, new ClientConfiguration
                    {
                        ApiKey = apiKey,
                        CertificateThumbprint = thumbprint
                    });
                    _qdrantClient = new QdrantClient(new QdrantGrpcClient(channel));
                }
                else
                {
                    _qdrantClient = new QdrantClient(url);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIQdrantMemory] Qdrant 客户端初始化失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 服务是否可用（Qdrant 客户端已初始化 且 Embedding 服务已注册）
        /// </summary>
        public bool IsAvailable => _qdrantClient != null && _ollamaApiService != null;

        /// <summary>
        /// 获取非空 Qdrant 客户端（调用前必须先检查 IsAvailable）
        /// </summary>
        private QdrantClient Client => _qdrantClient!;

        #endregion

        #region 向量写入

        /// <summary>
        /// 将记忆向量写入 Qdrant（新增或覆盖，使用 Upsert）。
        /// 调用方应先完成数据库持久化，再调用本方法同步向量。
        /// </summary>
        public async Task UpsertMemoryVectorAsync(TAIAgentMemory memory)
        {
            if (!IsAvailable) return;

            var embedding = await _ollamaApiService!.GetEmbedding(BuildEmbeddingText(memory.Content, memory.Keywords));
            var collectionName = GetCollectionName(memory.TenantId, memory.AIAppsId, memory.UserId);

            await EnsureCollectionExistsAsync(collectionName);

            var point = new PointStruct
            {
                Id = (ulong)memory.Id,
                Vectors = embedding.Vector.ToArray(),
                Payload =
                {
                    ["userId"] = memory.UserId.ToString(),
                    ["aiAppsId"] = memory.AIAppsId.ToString(),
                    ["tenantId"] = memory.TenantId.ToString(),
                    ["memoryType"] = memory.MemoryType ?? "other",
                    ["keywords"] = memory.Keywords ?? "",
                    ["content"] = memory.Content ?? "",
                    ["importance"] = memory.Importance.ToString(),
                    ["createTime"] = memory.CreateTime.ToString("yyyy-MM-dd HH:mm:ss"),
                    ["expireTime"] = memory.ExpireTime?.ToString("O") ?? "",
                    ["isResolved"] = memory.IsResolved ? "1" : "0",
                    ["lastVerifiedTime"] = memory.LastVerifiedTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""
                }
            };

            await Client.UpsertAsync(collectionName, new List<PointStruct> { point });
        }

        /// <summary>
        /// 仅更新记忆向量 payload 中的确认状态字段（isResolved/lastVerifiedTime），不重算 embedding。
        /// 用于管理端「确认有效/标记已解决/恢复有效」等只改状态不改内容的场景。
        /// </summary>
        public async Task UpdateMemoryMetadataAsync(TAIAgentMemory memory)
        {
            if (!IsAvailable) return;

            var collectionName = GetCollectionName(memory.TenantId, memory.AIAppsId, memory.UserId);
            if (!await IsCollectionExistsAsync(collectionName)) return;

            var payload = new Dictionary<string, Value>
            {
                ["isResolved"] = memory.IsResolved ? "1" : "0",
                ["lastVerifiedTime"] = memory.LastVerifiedTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""
            };
            await Client.SetPayloadAsync(collectionName, payload, new List<ulong> { (ulong)memory.Id });
        }

        #endregion

        #region 向量搜索

        /// <summary>
        /// 语义搜索记忆（Qdrant 向量检索 + 可选 Rerank 重排）。
        /// <para>
        /// 流程：生成查询向量 → memoryType 下推为 Qdrant filter + 相似度阈值 → 防御性校验(userId/tenantId/aiAppsId) → 过期过滤 → Rerank 重排 → 相关性+importance 综合排序 → 取 TopN
        /// </para>
        /// </summary>
        /// <returns>格式化的记忆文本，可直接返回给 AI；null 表示无结果或异常（调用方应降级）</returns>
        public async Task<string?> SearchMemoryVectorAsync(string keyword, long userId, int tenantId, long aiAppsId, string? memoryType = null, int maxReturnCount = MaxReturnCount)
        {
            var topResults = await SearchVectorCoreAsync(keyword, userId, tenantId, aiAppsId, memoryType, SearchFetchLimit, MinVectorScore, useRerank: true, topN: maxReturnCount);
            if (topResults.Count == 0)
                return null;

            return FormatSearchResults(keyword, topResults);
        }

        /// <summary>
        /// 语义搜索记忆并返回结构化命中（自动召回用）。
        /// <para>
        /// 与工具搜索的区别：相似度阈值更高（减少噪声）、不做 Rerank（省一次模型调用，控制每轮时延）、只取 TopN。
        /// </para>
        /// </summary>
        public async Task<List<AIQdrantMemoryHit>> SearchMemoryVectorHitsAsync(string keyword, long userId, int tenantId, long aiAppsId, int topN = 3, float minScore = 0.55f)
        {
            if (topN <= 0)
                return new List<AIQdrantMemoryHit>();

            var points = await SearchVectorCoreAsync(keyword, userId, tenantId, aiAppsId, memoryType: null, fetchLimit: Math.Max(topN * 4, 10), minScore: minScore, useRerank: false, topN: topN);
            var hits = new List<AIQdrantMemoryHit>(points.Count);
            foreach (var point in points)
            {
                long.TryParse(point.Id.Num.ToString(), out var id);
                var importance = int.TryParse(GetPayloadString(point, "importance"), out var value) ? value : 5;
                hits.Add(new AIQdrantMemoryHit(
                    Id: id,
                    Content: GetPayloadString(point, "content"),
                    Keywords: GetPayloadString(point, "keywords"),
                    MemoryType: GetPayloadString(point, "memoryType"),
                    Importance: importance,
                    Score: GetCombinedScore(point)));
            }
            return hits;
        }

        /// <summary>
        /// 向量检索核心流程：Embedding → Qdrant 过滤检索 → 三维归属校验 → 过期过滤 → 可选 Rerank → 综合排序取 TopN。
        /// 供工具搜索（带 Rerank、默认阈值）与自动召回（高阈值、无 Rerank）复用。
        /// </summary>
        private async Task<List<ScoredPoint>> SearchVectorCoreAsync(string keyword, long userId, int tenantId, long aiAppsId, string? memoryType, int fetchLimit, float minScore, bool useRerank, int topN)
        {
            if (!IsAvailable) return new List<ScoredPoint>();

            // ① 生成查询向量
            var queryEmbedding = await _ollamaApiService!.GetEmbedding(keyword);
            var collectionName = GetCollectionName(tenantId, aiAppsId, userId);

            if (!await IsCollectionExistsAsync(collectionName))
                return new List<ScoredPoint>();

            // ② 构建过滤条件：memoryType 下推到 Qdrant 层（多类型为 OR），
            // 避免“先取候选再过滤”导致目标类型记忆被其他类型挤出召回范围
            Filter? filter = null;
            var validTypes = ParseMemoryTypes(memoryType ?? "");
            if (validTypes.Count > 0)
            {
                filter = new Filter { Must = { Conditions.Match("memoryType", validTypes) } };
            }

            // ③ Qdrant 相似度检索（集合已按 租户+智能体+用户 隔离，候选均为当前用户记忆；
            // scoreThreshold 过滤低相似度噪声，避免无关记忆进入结果）
            // SearchAsync 已弃用，统一改走 QueryAsync：传 float[] 即按 Nearest 稠密向量做最近邻检索
            var searchResults = await Client.QueryAsync(
                collectionName,
                query: queryEmbedding.Vector.ToArray(),
                filter: filter,
                limit: (ulong)fetchLimit,
                // 显式要求返回 payload，避免服务端默认值变化导致过滤与内容展示失效
                payloadSelector: new WithPayloadSelector { Enable = true },
                scoreThreshold: minScore);

            // ④ 防御性校验并过滤过期短期记忆（集合已三维隔离，此处为双重保险）
            var candidates = FilterByOwnerScope(searchResults, userId, tenantId, aiAppsId);
            candidates = FilterUnexpired(candidates);

            if (candidates.Count == 0)
                return candidates;

            // ⑤ 可选 Rerank 重排（自动召回关闭，省一次模型调用）
            if (useRerank && _rerankService != null)
            {
                candidates = await RerankCandidatesAsync(keyword, candidates);
            }

            // ⑥ 综合排序（相关性为主 + importance 为辅）后取 TopN
            return candidates
                .OrderByDescending(GetCombinedScore)
                .Take(topN)
                .ToList();
        }

        #endregion

        #region 向量删除

        /// <summary>
        /// 从 Qdrant 删除记忆向量（记忆被删除或软删除时调用）
        /// </summary>
        public async Task DeleteMemoryVectorAsync(long memoryId, int tenantId, long aiAppsId, long userId)
        {
            if (!IsAvailable) return;

            var collectionName = GetCollectionName(tenantId, aiAppsId, userId);
            if (!await IsCollectionExistsAsync(collectionName)) return;

            await Client.DeleteAsync(collectionName, new List<ulong> { (ulong)memoryId });
        }

        #endregion

        #region 私有方法 —— 集合管理

        /// <summary>
        /// 获取记忆集合名称（按 租户+智能体+用户 三维隔离，每个用户在每个智能体下拥有独立集合）
        /// </summary>
        private static string GetCollectionName(int tenantId, long aiAppsId, long userId)
            => $"{CollectionPrefix}_{tenantId}_{aiAppsId}_{userId}";

        /// <summary>
        /// 确保集合存在，不存在则自动创建（余弦距离）
        /// </summary>
        private async Task EnsureCollectionExistsAsync(string collectionName)
        {
            if (await IsCollectionExistsAsync(collectionName)) return;

            await Client.CreateCollectionAsync(collectionName, new VectorParams
            {
                Size = (ulong)_embeddingSize,
                Distance = Distance.Cosine
            });
        }

        /// <summary>
        /// 检查集合是否存在
        /// </summary>
        private async Task<bool> IsCollectionExistsAsync(string collectionName)
        {
            try
            {
                await Client.GetCollectionInfoAsync(collectionName);
                return true;
            }
            catch
            {
                return false;
            }
        }

        #endregion

        #region 私有方法 —— 搜索辅助

        /// <summary>
        /// 构建用于 Embedding 的文本（内容 + 关键词拼接，增强语义覆盖）
        /// </summary>
        private static string BuildEmbeddingText(string content, string keywords)
        {
            if (string.IsNullOrWhiteSpace(keywords)) return content;
            return $"{keywords} {content}";
        }

        /// <summary>
        /// 防御性校验：按 userId、tenantId、aiAppsId 筛选 Qdrant 搜索结果。
        /// 集合本身已按三维隔离，此处为双重保险，防止集合数据错位导致越权读取。
        /// </summary>
        private static List<ScoredPoint> FilterByOwnerScope(IEnumerable<ScoredPoint> results, long userId, int tenantId, long aiAppsId)
        {
            var userIdStr = userId.ToString();
            var tenantIdStr = tenantId.ToString();
            var aiAppsIdStr = aiAppsId.ToString();

            return results
                .Where(r => GetPayloadString(r, "userId") == userIdStr
                         && GetPayloadString(r, "tenantId") == tenantIdStr
                         && GetPayloadString(r, "aiAppsId") == aiAppsIdStr)
                .ToList();
        }

        /// <summary>
        /// 过滤过期短期记忆。缺少 expireTime 的历史向量按永久有效兼容处理。
        /// </summary>
        private static List<ScoredPoint> FilterUnexpired(IEnumerable<ScoredPoint> results)
        {
            var now = DateTime.Now;
            return results.Where(result =>
            {
                var expireTime = GetPayloadString(result, "expireTime");
                if (string.IsNullOrWhiteSpace(expireTime)) return true;
                return DateTime.TryParse(expireTime, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var parsedExpireTime)
                    && parsedExpireTime > now;
            }).ToList();
        }

        /// <summary>
        /// 使用 Rerank 模型对候选结果重排序
        /// </summary>
        private async Task<List<ScoredPoint>> RerankCandidatesAsync(string query, List<ScoredPoint> candidates)
        {
            try
            {
                var documents = candidates.Select(c => GetPayloadString(c, "content")).ToList();
                var rerankResult = await _rerankService!.RerankAsync(query, documents, MaxReturnCount);

                if (rerankResult?.results == null || rerankResult.results.Count == 0)
                    return candidates;

                // 把 Rerank 分数写回 Score，供后续综合排序（相关性 + importance）使用
                foreach (var r in rerankResult.results)
                {
                    if (r.index >= 0 && r.index < candidates.Count)
                    {
                        candidates[r.index].Score = (float)r.relevance_score;
                    }
                }

                // 按 relevance_score 降序取重排结果，再用 index 映射回候选；
                // 若按 index 排序会打回 Qdrant 原始相似度顺序，等于重排失效
                return rerankResult.results
                    .Where(r => r.index >= 0 && r.index < candidates.Count)
                    .OrderByDescending(r => r.relevance_score)
                    .Select(r => candidates[r.index])
                    .ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AIQdrantMemory] Rerank 失败，使用原始排序: {ex.Message}");
                return candidates;
            }
        }

        /// <summary>
        /// 解析 memoryType 过滤参数（逗号分隔多类型）
        /// </summary>
        private static List<string> ParseMemoryTypes(string memoryType)
        {
            return memoryType
                .Split(new[] { ',', '，', '|', '、', ' ', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToLowerInvariant())
                .Where(t => MemoryTypes.IsValid(t))
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// 安全获取 ScoredPoint 的 Payload 字符串值
        /// </summary>
        private static string GetPayloadString(ScoredPoint point, string key)
        {
            if (point.Payload == null || !point.Payload.ContainsKey(key))
                return string.Empty;
            return point.Payload[key].StringValue ?? string.Empty;
        }

        /// <summary>
        /// 综合排序分：相关性得分 × 70% + importance（0-10 归一化）× 30%。
        /// 让“重要约束”在同等相关性下优先出现，但不喧宾夺主。
        /// </summary>
        private static double GetCombinedScore(ScoredPoint point)
        {
            var importance = int.TryParse(GetPayloadString(point, "importance"), out var value) ? value : 5;
            return point.Score * RelevanceWeight + Math.Clamp(importance, 0, 10) / 10.0 * ImportanceWeight;
        }

        /// <summary>
        /// 将搜索结果格式化为 AI 可读的文本
        /// </summary>
        private static string FormatSearchResults(string keyword, List<ScoredPoint> results)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"共找到 {results.Count} 条语义相关记忆：");

            for (int i = 0; i < results.Count; i++)
            {
                var r = results[i];
                var id = long.Parse(r.Id.Num.ToString());
                var memoryType = GetPayloadString(r, "memoryType");
                var importance = GetPayloadString(r, "importance");
                var content = GetPayloadString(r, "content");
                var keywords = GetPayloadString(r, "keywords");
                // 类型与确认状态标注：观察型记忆仅作历史线索，已解决/失效的不得当作当前状态
                var isResolved = GetPayloadString(r, "isResolved") == "1";
                var lastVerifiedTime = GetPayloadString(r, "lastVerifiedTime");
                var createTime = GetPayloadString(r, "createTime");
                var createdDate = createTime.Length >= 10 ? createTime.Substring(0, 10) : createTime;
                var typeFlags = MemoryTypes.IsRuleType(memoryType)
                    ? " [规则型]"
                    : (isResolved
                        ? " [观察型·仅作线索] [已确认失效/已解决]"
                        : (string.IsNullOrWhiteSpace(lastVerifiedTime)
                            ? $" [观察型·仅作线索] [未验证·记录于{createdDate}]"
                            : $" [观察型·仅作线索] [最近确认:{(lastVerifiedTime.Length >= 10 ? lastVerifiedTime.Substring(0, 10) : lastVerifiedTime)}]"));

                sb.AppendLine($"{i + 1}. [Id:{id}] [类型:{memoryType}] [重要度:{importance}]{typeFlags} {content}");
                if (!string.IsNullOrWhiteSpace(keywords))
                {
                    sb.AppendLine($"   关键词：{keywords}");
                }
            }

            sb.AppendLine("观察型记忆（fact/task/pitfall/other）仅作历史线索，涉及接口/服务/配置现状须先核实，未验证不得当作现状；标有 [已确认失效/已解决] 的仅为历史记录。如需更新或删除某条记忆，请使用对应的 Id。");
            return sb.ToString();
        }

        #endregion
    }
}
