using kevin.AI.AgentFramework.Interfaces;
using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories.AI;
using Kevin.log4Net;
using Kevin.SnowflakeId.Service;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Text.Json;
using Web.Global.User;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 技能调用日志上下文（一次智能体构建内所有工具调用共享：操作人/智能体/对话）
    /// </summary>
    internal sealed class SkillCallLogContext
    {
        public long UserId { get; init; }
        public int TenantId { get; init; }
        public long? AppId { get; init; }
        public string AppName { get; init; } = "";
        public long AIChatsId { get; init; }
        public long? AIChatHistorysId { get; init; }
    }

    /// <summary>
    /// 技能调用日志记录器：把每次工具/技能调用写成一条 TAISkillCallLog（操作人/智能体/对话/技能/耗时）。
    /// <para>
    /// 落库使用独立 DI 作用域（独立 DbContext）：智能体可能并行调用多个工具，复用请求作用域的 DbContext 会并发冲突；
    /// 落库异常只记日志，绝不影响工具本身的正常执行与异常传播。
    /// </para>
    /// </summary>
    internal sealed class SkillCallLogRecorder
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAIShareInfoService _aIShareInfoService;
        private readonly ICurrentUser _currentUser;

        public SkillCallLogRecorder(IServiceScopeFactory scopeFactory, IAIShareInfoService aIShareInfoService, ICurrentUser currentUser)
        {
            _scopeFactory = scopeFactory;
            _aIShareInfoService = aIShareInfoService;
            _currentUser = currentUser;
        }

        /// <summary>
        /// 解析本次调用的归属用户/租户：HTTP 请求用 CurrentUser；后台任务（无 HttpContext）回退
        /// <see cref="IAIShareInfoService"/> 注入的会话身份（与子智能体调用记录同一做法）
        /// </summary>
        private (long UserId, int TenantId) ResolveIdentity()
        {
            var userId = _currentUser?.UserId ?? 0;
            var tenantId = _currentUser?.TenantId ?? 0;
            if (userId <= 0 || tenantId <= 0)
            {
                var share = _aIShareInfoService?.GetData();
                if (share != null)
                {
                    if (userId <= 0) userId = share.UserId;
                    if (tenantId <= 0) tenantId = share.TenantId;
                }
            }
            return (userId, tenantId);
        }

        /// <summary>
        /// 构建本轮技能调用日志上下文：只解析操作人/租户身份，不查库
        /// （操作人与对话名称在查询日志时关联用户表/对话表获取）
        /// </summary>
        public SkillCallLogContext BuildContext(long? appId, string appName, long aIChatsId, long? aIChatHistorysId)
        {
            var (userId, tenantId) = ResolveIdentity();
            return new SkillCallLogContext
            {
                UserId = userId,
                TenantId = tenantId,
                AppId = appId,
                AppName = appName ?? "",
                AIChatsId = aIChatsId,
                AIChatHistorysId = aIChatHistorysId
            };
        }

        /// <summary>
        /// 写入一条技能调用日志；无法确定归属用户（UserId=0）时跳过，异常只记日志不抛出
        /// </summary>
        public async Task WriteAsync(SkillCallLogContext context, string skillName, string toolName, string skillType, double durationMs, bool isSuccess, string? errorMessage)
        {
            try
            {
                if (context == null || context.UserId <= 0 || context.TenantId <= 0)
                {
                    LogHelper.logger.Warn($"技能调用日志跳过：无法确定归属用户（技能 {skillName}/{toolName}）");
                    return;
                }
                using var scope = _scopeFactory.CreateScope();
                var logRp = scope.ServiceProvider.GetRequiredService<IAISkillCallLogRp>();
                var snowflakeIdService = scope.ServiceProvider.GetRequiredService<ISnowflakeIdService>();
                var entity = new TAISkillCallLog
                {
                    Id = snowflakeIdService.GetNextId(),
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    TenantId = context.TenantId,
                    UserId = context.UserId,
                    AppId = context.AppId,
                    AppName = Truncate(context.AppName, 200),
                    AIChatsId = context.AIChatsId,
                    AIChatHistorysId = context.AIChatHistorysId,
                    SkillName = Truncate(string.IsNullOrWhiteSpace(skillName) ? toolName : skillName, 200),
                    ToolName = Truncate(toolName, 200),
                    SkillType = Truncate(string.IsNullOrWhiteSpace(skillType) ? "Tool" : skillType, 30),
                    DurationMs = Math.Round(durationMs, 2),
                    IsSuccess = isSuccess,
                    ErrorMessage = Truncate(errorMessage, 500)
                };
                logRp.Add(entity);
                await logRp.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error($"技能调用日志落库失败（已忽略）：技能 {skillName}/{toolName}，{ex.Message}", ex);
            }
        }

        private static string Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Length <= maxLength ? value : value[..maxLength];
        }
    }

    /// <summary>
    /// 技能调用日志参数读取（异常安全）
    /// </summary>
    internal static class SkillCallLogSerializer
    {
        /// <summary>
        /// 从工具参数中取字符串值（兼容 string / JsonElement）
        /// </summary>
        public static string? GetStringArgument(AIFunctionArguments? arguments, string name)
        {
            if (arguments == null) return null;
            foreach (var kv in arguments)
            {
                if (!string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) continue;
                var value = kv.Value;
                if (value == null) return null;
                if (value is string s) return s;
                if (value is JsonElement je)
                {
                    return je.ValueKind == JsonValueKind.String ? je.GetString() : je.ToString();
                }
                return value.ToString();
            }
            return null;
        }
    }

    /// <summary>
    /// 技能/工具类型分类：Agent Skill（load_skill 等）按 skillName 参数归属到具体技能，
    /// 其余按工具名/类型归类为 Tool / Mcp / Memory / Knowledge / ImageGen / Preference / Compaction / Plan
    /// </summary>
    internal static class SkillCallLogClassifier
    {
        private static readonly HashSet<string> AgentSkillToolNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "load_skill", "read_skill_resource", "run_skill_script"
        };

        public static bool IsAgentSkillTool(string? name)
        {
            return !string.IsNullOrWhiteSpace(name) && AgentSkillToolNames.Contains(name);
        }

        public static string ResolveSkillType(AITool? tool)
        {
            if (tool is ModelContextProtocol.Client.McpClientTool) return "Mcp";
            var name = tool?.Name ?? "";
            if (IsAgentSkillTool(name)) return "Skill";
            switch (name)
            {
                case "SaveMemory":
                case "SearchMemory":
                case "UpdateMemory":
                case "DeleteMemory":
                    return "Memory";
                case "GenerateImage":
                    return "ImageGen";
                case "SaveUserAIPreference":
                    return "Preference";
                case "GetAIToolThreadPrompt":
                    return "Compaction";
                case "todos_add":
                case "todos_complete":
                case "todos_get_remaining":
                case "todos_get_all":
                case "todos_remove":
                case "mode_set":
                    return "Plan";
            }
            if (name.StartsWith("SearchKnowledge_", StringComparison.OrdinalIgnoreCase)) return "Knowledge";
            return "Tool";
        }
    }

    /// <summary>
    /// 技能调用日志工具代理：在不改变工具元数据（名称/描述/参数 Schema 均由基类转发内层工具）的前提下，
    /// 拦截每次工具调用，计时并记录耗时/成败，异常原样抛出。
    /// </summary>
    internal sealed class SkillCallLoggingAIFunction : DelegatingAIFunction
    {
        private readonly SkillCallLogRecorder _recorder;
        private readonly SkillCallLogContext _context;
        private readonly string _skillType;
        private readonly bool _isAgentSkillTool;

        public SkillCallLoggingAIFunction(AIFunction innerFunction, SkillCallLogRecorder recorder, SkillCallLogContext context, string skillType) : base(innerFunction)
        {
            _recorder = recorder;
            _context = context;
            _skillType = skillType;
            _isAgentSkillTool = SkillCallLogClassifier.IsAgentSkillTool(innerFunction.Name);
        }

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();
            var skillName = ResolveSkillName(arguments);
            try
            {
                var result = await base.InvokeCoreAsync(arguments, cancellationToken);
                stopwatch.Stop();
                await _recorder.WriteAsync(_context, skillName, Name, _skillType,
                    stopwatch.Elapsed.TotalMilliseconds, true, null);
                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                var error = $"{ex.GetType().Name}: {ex.GetBaseException().Message}";
                await _recorder.WriteAsync(_context, skillName, Name, _skillType,
                    stopwatch.Elapsed.TotalMilliseconds, false, error);
                throw;
            }
        }

        /// <summary>
        /// Agent Skill 提供器的三个工具按 skillName 参数归属到具体技能，其余工具直接以工具名作为技能名
        /// </summary>
        private string ResolveSkillName(AIFunctionArguments? arguments)
        {
            if (_isAgentSkillTool)
            {
                var name = SkillCallLogSerializer.GetStringArgument(arguments, "skillName");
                if (!string.IsNullOrWhiteSpace(name)) return name!.Trim();
            }
            return Name;
        }
    }

    /// <summary>
    /// 技能调用日志上下文提供器代理：转发内层提供器的 Invoking/Invoked/StateKeys/GetService/Dispose，
    /// 并在 Invoking 后把内层动态提供的工具（如 AgentSkillsProvider 的 load_skill/read_skill_resource/run_skill_script、
    /// TodoProvider/AgentModeProvider 的 todos_*/mode_set）包上 <see cref="SkillCallLoggingAIFunction"/> 记录代理。
    /// 已包装过的工具跳过，避免 ChatOptions 工具在合并上下文里被重复包装。
    /// </summary>
    internal sealed class SkillCallLoggingAIContextProvider : AIContextProvider, IDisposable, IAIContextProviderWrapper
    {
        private readonly AIContextProvider _inner;
        private readonly SkillCallLogRecorder _recorder;
        private readonly SkillCallLogContext _context;

        public SkillCallLoggingAIContextProvider(AIContextProvider inner, SkillCallLogRecorder recorder, SkillCallLogContext context)
        {
            _inner = inner;
            _recorder = recorder;
            _context = context;
        }

        /// <summary>被包装的真实提供器实例（供 AIAgentService 按具体类型查找 TodoProvider / AgentModeProvider 等）</summary>
        public AIContextProvider InnerProvider => _inner;

        public override IReadOnlyList<string> StateKeys => _inner.StateKeys;

        protected override async ValueTask<AIContext> InvokingCoreAsync(InvokingContext context, CancellationToken cancellationToken = default)
        {
            var aiContext = await _inner.InvokingAsync(context, cancellationToken);
            if (aiContext?.Tools != null)
            {
                var tools = aiContext.Tools.ToList();
                var changed = false;
                for (var i = 0; i < tools.Count; i++)
                {
                    if (tools[i] is AIFunction function && function is not SkillCallLoggingAIFunction)
                    {
                        tools[i] = new SkillCallLoggingAIFunction(function, _recorder, _context, SkillCallLogClassifier.ResolveSkillType(function));
                        changed = true;
                    }
                }
                if (changed)
                {
                    aiContext.Tools = tools;
                }
            }
            return aiContext!;
        }

        protected override ValueTask InvokedCoreAsync(InvokedContext context, CancellationToken cancellationToken = default)
        {
            return _inner.InvokedAsync(context, cancellationToken);
        }

        public override object? GetService(Type serviceType, object? serviceKey = null)
        {
            if (serviceKey == null && serviceType.IsInstanceOfType(this))
            {
                return this;
            }
            return _inner.GetService(serviceType, serviceKey);
        }

        public override string ToString()
        {
            return _inner.ToString() ?? base.ToString()!;
        }

        public void Dispose()
        {
            (_inner as IDisposable)?.Dispose();
        }
    }
}
