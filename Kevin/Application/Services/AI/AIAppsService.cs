using kevin.AI.AgentFramework.Agent.KevinChatMessageStore;
using kevin.AI.AgentFramework.Const;
using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.ImageGeneration;
using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.ScriptRunners;
using kevin.AI.AgentFramework.TextLimits;
using kevin.AI.AgentFramework.TokenEstimation;
using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using Kevin.AI.Dto;
using Kevin.Common.Extension;
using Kevin.log4Net;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace kevin.Application.Services.AI
{
    public class AIAppsService : BaseService, IAIAppsService
    {
        public IAIAppsRp aIAppsRp { get; set; }

        public readonly IAISkillToolManagementService aISkillToolManagementService;

        public readonly IAISkillToolBindIdService aISkillToolBindIdService;

        public readonly IAIAppsBindIdService aIAppsBindIdService;
        public readonly IAIAgentService aIAgentService;
        public IAIModelsService aIModelsService { get; set; }

        public IAIPromptsService aIPromptsService { get; set; }
        public IKevinAIChatMessageStore kevinAIChatMessageStore { get; set; }
        private readonly IAIAgentToolSkillService _aIAgentToolSkillService;
        public readonly IAIChatMessageStoreRp _aIChatMessageStoreRp;

        public readonly IAIChatMessageStoreCompactionRp _aIChatMessageStoreCompactionRp;
        public readonly IAIChatMessageStoreCompactionService _aIChatMessageStoreCompactionService;
        public readonly IPySubprocessScriptRunner _pySubprocessScriptRunner;

        /// <summary>
        /// 文生图工具工厂：按智能体绑定的模型配置生成 GenerateImage AIFunction。
        /// <para>
        /// 独立于 <see cref="IAIAgentToolSkillService"/> 的通用工具管道：文生图工具依赖具体模型配置（endpoint/key/model），
        /// 需要在挂载时按 <c>aiapp.ImageGenModelID</c> 动态解析，不适合作为静态工具库注册。
        /// </para>
        /// </summary>
        private readonly IImageGenToolFactory _imageGenToolFactory;

        /// <summary>
        /// 知识库搜索工具工厂：智能体绑定了知识库（KmsId）时挂载一个 SearchKnowledge 可搜索工具，
        /// 由模型按需检索，替代旧版发消息前固定预注入知识库上下文的方案。
        /// </summary>
        private readonly IAKnowledgeSearchToolService _knowledgeSearchToolService;

        /// <summary>
        /// 记忆服务：用于按当前提问自动召回高相关记忆（不依赖模型主动调用 SearchMemory）
        /// </summary>
        private readonly IAIAgentMemoryService _aIAgentMemoryService;

        /// <summary>用户 AI 上下文服务：把个人中心的身份设定/用户偏好注入子智能体系统提示词</summary>
        private readonly IUserAIContextService _userAIContextService;

        /// <summary>子智能体调用记录器：每次子智能体工具调用写一条隐藏对话 + TAIChatHistorys 完成展示与 token 记账</summary>
        private readonly SubAgentChatRecorder _subAgentChatRecorder;

        /// <summary>技能调用日志记录器：包装智能体挂载的工具/上下文提供器，记录每次技能/工具调用的操作人/智能体/对话/耗时</summary>
        private readonly SkillCallLogRecorder _skillCallLogRecorder;

        public AIAppsService(IHttpContextAccessor _httpContextAccessor, IAIAppsRp _aIAppsRp,
            IAISkillToolManagementService aISkillToolManagementService, IAISkillToolBindIdService aISkillToolBindIdService, IAIAppsBindIdService aIAppsBindIdService,
            IKevinAIChatMessageStore kevinAIChatMessageStore, IAIAgentToolSkillService aIAgentToolSkillService, IAIModelsService aIModelsService, IAIPromptsService aIPromptsService,
            IAIAgentService aIAgentService, IAIChatMessageStoreRp aIChatMessageStoreRp, IAIChatMessageStoreCompactionRp aIChatMessageStoreCompactionRp,
            IAIChatMessageStoreCompactionService aIChatMessageStoreCompactionService, IPySubprocessScriptRunner pySubprocessScriptRunner,
            IImageGenToolFactory imageGenToolFactory, IAKnowledgeSearchToolService knowledgeSearchToolService, IAIAgentMemoryService aIAgentMemoryService,
            IUserAIContextService userAIContextService, IServiceScopeFactory serviceScopeFactory, IAIShareInfoService aIShareInfoService) : base(_httpContextAccessor)
        {
            this.aIAppsRp = _aIAppsRp;
            this.aISkillToolManagementService = aISkillToolManagementService;
            this.aISkillToolBindIdService = aISkillToolBindIdService;
            this.aIAppsBindIdService = aIAppsBindIdService;
            this.kevinAIChatMessageStore = kevinAIChatMessageStore;
            _aIAgentToolSkillService = aIAgentToolSkillService;
            this.aIModelsService = aIModelsService;
            this.aIPromptsService = aIPromptsService;
            this.aIAgentService = aIAgentService;
            this._aIChatMessageStoreRp = aIChatMessageStoreRp;
            this._aIChatMessageStoreCompactionRp = aIChatMessageStoreCompactionRp;
            this._aIChatMessageStoreCompactionService = aIChatMessageStoreCompactionService;
            this._pySubprocessScriptRunner = pySubprocessScriptRunner;
            this._imageGenToolFactory = imageGenToolFactory;
            this._knowledgeSearchToolService = knowledgeSearchToolService;
            this._aIAgentMemoryService = aIAgentMemoryService;
            this._userAIContextService = userAIContextService;
            this._subAgentChatRecorder = new SubAgentChatRecorder(serviceScopeFactory, aIShareInfoService, CurrentUser);
            this._skillCallLogRecorder = new SkillCallLogRecorder(serviceScopeFactory, aIShareInfoService, CurrentUser);
        }

        /// <summary>
        /// 获取ai应用列表
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<dtoPageData<AIAppsDto>> GetPageData(dtoPagePar<string> dtoPage)
        {
            var result = new dtoPageData<AIAppsDto>();
            int skip = dtoPage.GetSkip();
            var data = aIAppsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => t.Name.Contains(dtoPage.searchKey) || t.Describe.Contains(dtoPage.searchKey));
            }
            if (dtoPage.StartTime != null)
            {
                var start = dtoPage.StartTime.Value;
                data = data.Where(t => t.CreateTime >= start);
            }
            if (dtoPage.EndTime != null)
            {
                var end = dtoPage.EndTime.Value;
                var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                data = data.Where(t => t.CreateTime < endExclusive);
            }
            if (dtoPage is dtoAIAppsQuery query)
            {
                if (!string.IsNullOrWhiteSpace(query.Type))
                {
                    var type = query.Type;
                    data = data.Where(t => (t.Type ?? "").Contains(type));
                }
                if (!string.IsNullOrWhiteSpace(query.ChatModelID))
                {
                    var chatModelId = query.ChatModelID;
                    data = data.Where(t => t.ChatModelID == chatModelId);
                }
                if (!string.IsNullOrWhiteSpace(query.CreateUser))
                {
                    var createUser = query.CreateUser;
                    data = data.Where(t => t.CreateUser != null && (t.CreateUser.Name ?? "").Contains(createUser));
                }
            }
            result.total = await data.CountAsync();
            var dbdata = await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPage.pageSize).Include(t => t.CreateUser).Include(t => t.UpdateUser).ToListAsync();
            result.data = dbdata.MapToList<TAIApps, AIAppsDto>();
            result.data.ForEach(t =>
            {
                t.CreateUser = dbdata.FirstOrDefault(d => d.Id == t.Id)?.CreateUser?.Name;
                t.UpdateUser = dbdata.FirstOrDefault(d => d.Id == t.Id)?.UpdateUser?.Name;
            });
            return result;
        }


        /// <summary>
        /// 获取ai应用
        /// </summary>
        /// <param name="id"></param> 
        /// <returns></returns> 
        public async Task<AIAppsDto> GetDetails(long id)
        {
            var data = (await aIAppsRp.Query(isDataPer: false).FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Id == id)).MapTo<AIAppsDto>();
            if (data == default)
            {
                throw new UserFriendlyException("ai应用数据不存在或已删除");
            }
            await FillBindIdsAsync(data);
            return data;
        }
        /// <summary>
        /// 获取ai应用
        /// </summary>
        /// <param name="id"></param> 
        /// <returns></returns> 
        public async Task<AIAppsDto> GetNoPerDetails(long id)
        {
            var data = (await aIAppsRp.Query(isDataPer: false, isTenant: false).FirstOrDefaultAsync(t => t.IsDelete == false && t.Id == id)).MapTo<AIAppsDto>();
            if (data == default)
            {
                throw new UserFriendlyException("ai应用数据不存在或已删除");
            }
            await FillBindIdsAsync(data);
            return data;
        }

        /// <summary>
        /// 回填智能体绑定的权限对象（BindIds）与技能/工具/MCP 绑定（AISkillsToolsBindIds）
        /// </summary>
        private async Task FillBindIdsAsync(AIAppsDto data)
        {
            var myIds = await aISkillToolBindIdService.GetListById(data.Id.ToString());
            data.BindIds = (await aIAppsBindIdService.GetListByBindId(data.Id.ToString())).Select(t => t.BindId).ToList();
            data.AISkillsToolsBindIds = myIds.Select(t => t.AISkillToolManagementId.ToString()).ToList();
        }
        /// <summary>
        /// 获取ai应用列表
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<List<AIAppsDto>> GetALLList()
        {
            var result = new List<AIAppsDto>();
            var data = aIAppsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            result = (await data.OrderByDescending(x => x.CreateTime).ToListAsync()).MapToList<TAIApps, AIAppsDto>();
            return result;
        }

        /// <summary>
        /// 获取我可用的ai应用列表
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<List<AIAppsDto>> GetMyALLList()
        {
            if (!CurrentUser.IsSuperAdmin)
            {
                var result = new List<AIAppsDto>();
                List<string> bingIds = new List<string> {
            "user_"+CurrentUser.UserId.ToString()
            };
                if (CurrentUser.RoleIds?.Count > 0)
                {
                    bingIds.AddRange(CurrentUser.RoleIds.Select(t => "role_" + t.ToString()).ToList());
                }
                var appIds = (await aIAppsBindIdService.GetListById(bingIds)).Select(t => t.TAIAppsId).ToList();
                var data = aIAppsRp.Query(isDataPer: false).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && appIds.Contains(t.Id));
                result = (await data.OrderByDescending(x => x.CreateTime).ToListAsync()).MapToList<TAIApps, AIAppsDto>();
                return result;
            }
            else
            {
                return await GetALLList();
            }


        }

        /// <summary>
        /// 编辑或添加ai应用
        /// </summary>
        /// <param name="par"></param>
        /// <returns></returns>
        /// <exception cref="UserFriendlyException"></exception>
        public async Task<bool> AddEdit(AIAppsDto par)
        {
            par.Check();
            var isAdd = par.Id == default;
            if (!isAdd)
            {
                var msg = aIAppsRp.Query().Where(t => t.IsDelete == false && t.Id == par.Id).FirstOrDefault();
                if (msg == default)
                {
                    isAdd = true;
                }
            }
            if (isAdd)
            {
                await EnsureNameUniqueAsync(par.Name, par.Id);
                var add = par.MapTo<TAIApps>();
                add.Id = par.Id == default ? SnowflakeIdService.GetNextId() : par.Id;
                add.IsDelete = false;
                add.CreateTime = DateTime.Now;
                add.CreateUserId = CurrentUser.UserId;
                add.TenantId = CurrentUser.TenantId;
                aIAppsRp.Add(add);
            }
            else
            {
                var msg = aIAppsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == par.Id).FirstOrDefault();
                if (msg == default)
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }
                await EnsureNameUniqueAsync(par.Name, par.Id);
                ApplyEditableFields(msg, par);
            }
            await aIAppsRp.SaveChangesAsync();
            await SaveBindIdsAsync(par);
            return true;
        }

        /// <summary>
        /// 校验智能体名称唯一（排除自身，已删除的智能体不占用名称）
        /// </summary>
        private async Task EnsureNameUniqueAsync(string name, long currentId)
        {
            var appName = await aIAppsRp.Query().Where(t => t.Name == name && t.IsDelete == false).FirstOrDefaultAsync();
            //验证唯一不允许添加
            if (appName != null && currentId != appName.Id)
            {
                throw new UserFriendlyException("智能体名称已存在");
            }
        }

        /// <summary>
        /// 编辑分支：把 DTO 可编辑字段写入实体（归属与创建信息保持原值）
        /// </summary>
        private void ApplyEditableFields(TAIApps msg, AIAppsDto par)
        {
            msg.UpdateTime = DateTime.Now;
            msg.UpdateUserId = CurrentUser.UserId;
            msg.TenantId = CurrentUser.TenantId;
            msg.Name = par.Name;
            msg.Describe = par.Describe;
            msg.Icon = par.Icon;
            msg.Type = par.Type;
            msg.ChatModelID = par.ChatModelID;
            msg.RerankModelID = par.RerankModelID;
            msg.Temperature = par.Temperature;
            msg.KmsId = par.KmsId;
            msg.SecretKey = par.SecretKey;
            msg.Relevance = par.Relevance;
            msg.MsgType = par.MsgType;
            msg.MaxMatchesCount = par.MaxMatchesCount;
            msg.RerankCount = par.RerankCount;
            msg.AIPromptID = par.AIPromptID;
            msg.IsAITools = par.IsAITools;
            msg.IsSkill = par.IsSkill;
            msg.NetworkTimeout = par.NetworkTimeout;
            msg.IsHttpLog = par.IsHttpLog;
            msg.AuthorizedDomains = par.AuthorizedDomains;
            msg.ChatMessageLimit = par.ChatMessageLimit;
            msg.IsToolLog = par.IsToolLog;
            msg.IsThinkingLog = par.IsThinkingLog;
            msg.ContentLengthLimit = par.ContentLengthLimit;
            msg.IsSecurityIntercept = par.IsSecurityIntercept;
            msg.MaxRetries = par.MaxRetries;
            msg.ConversationTurnsExceed = par.ConversationTurnsExceed;
            msg.CompactionTriggerRatio = par.CompactionTriggerRatio;
            msg.IsAIMessageCompaction = par.IsAIMessageCompaction;
            msg.IsAutoGetAIMessageCompaction = par.IsAutoGetAIMessageCompaction;
            msg.AIMessageCompactionPrompt = par.AIMessageCompactionPrompt;
            msg.ResponseFormat = par.ResponseFormat;
            msg.ReasoningEffort = par.ReasoningEffort;
            msg.ReasoningOutput = par.ReasoningOutput;
            msg.IsMcp = par.IsMcp;
            msg.IsMemory = par.IsMemory;
            msg.IsImageGeneration = par.IsImageGeneration;
            msg.ImageGenModelID = par.ImageGenModelID;
        }

        /// <summary>
        /// 智能体描述：子智能体以 AsAIFunction 挂载为工具时作为工具描述暴露给主智能体，
        /// 优先取智能体自身配置的描述，未填写时回落提示词描述，最后使用默认描述
        /// </summary>
        private static string BuildAgentDescription(AIAppsDto aiapp, AIPromptsDto? aIPrompts)
        {
            if (!string.IsNullOrWhiteSpace(aiapp.Describe)) return aiapp.Describe;
            if (!string.IsNullOrWhiteSpace(aIPrompts?.Description)) return aIPrompts!.Description!;
            return "你是一个智能体,请根据你的问题进行相关回答";
        }

        /// <summary>
        /// 保存智能体绑定的技能/工具/MCP 与权限对象
        /// </summary>
        private async Task SaveBindIdsAsync(AIAppsDto par)
        {
            var ids = par.Skills.Where(t => t.IsSelect).Select(t => t.AISkillToolManagementId).ToList();
            ids.AddRange(par.Tools.Where(t => t.IsSelect).Select(t => t.AISkillToolManagementId).ToList());
            ids.AddRange(par.Mcps.Where(t => t.IsSelect).Select(t => t.AISkillToolManagementId).ToList());
            await aISkillToolBindIdService.BatchAddIds(par.Id.ToString(), ids);
            await aIAppsBindIdService.BatchAddIds(par.Id.ToString(), par.BindIds);
        }


        /// <summary>
        ///新增初始化
        /// </summary>
        /// <param name="par"></param>
        /// <returns></returns>
        /// <exception cref="UserFriendlyException"></exception>
        public async Task<AIAppsDto> NewInitialization()
        {
            var data = new AIAppsDto();
            data.Id = SnowflakeIdService.GetNextId();
            data.CreateTime = DateTime.Now;
            data.CreateUserId = CurrentUser.UserId;
            var skills = await aISkillToolManagementService.GetAllSkills();
            var tools = await aISkillToolManagementService.GetAllTools();
            var myIds = await aISkillToolBindIdService.GetListById(data.Id.ToString());
            data.Skills = skills.Select(t => new AIAppsBindSkillToolsDto
            {
                IsSelect = myIds.Any(x => x.AISkillToolManagementId == t.Id),
                AISkillToolManagementName = t.Name,
                AISkillToolManagementDescription = t.Description,
                AISkillToolManagementId = t.Id
            }).ToList();
            data.Tools = tools.Select(t => new AIAppsBindSkillToolsDto
            {
                IsSelect = myIds.Any(x => x.AISkillToolManagementId == t.Id),
                AISkillToolManagementDescription = t.Description,
                AISkillToolManagementName = t.Name,
                AISkillToolManagementId = t.Id
            }).ToList();
            return data;
        }

        /// <summary>
        /// 删除ai应用
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        /// <exception cref="UserFriendlyException"></exception>
        public async Task<bool> Delete(long id)
        {
            var like = await aIAppsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == id).FirstOrDefaultAsync();

            if (like != null)
            {
                like.IsDelete = true;
                like.DeleteTime = DateTime.Now;
                aIAppsRp.SaveChangesWithSaveLog();
            }
            else
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            return true;
        }
        /// <summary>
        /// 获取AI应用的聊天选项配置（实例调用入口，逻辑见 <see cref="BuildChatOptions"/>）
        /// </summary>
        public ChatOptions GetAppChatOptions(AIAppsDto aiapp, AIModelsDto aiModel, string systemPrompt)
            => BuildChatOptions(aiapp, aiModel, systemPrompt);

        /// <summary>
        /// 按智能体配置与模型配置构建聊天选项（Token 上限来自模型配置；供聊天、子智能体、消息压缩共用）
        /// </summary>
        internal static ChatOptions BuildChatOptions(AIAppsDto aiapp, AIModelsDto aiModel, string systemPrompt)
        {
            ReasoningOptions? reasoning = default;
            if (aiapp.ReasoningEffort >= 0 || aiapp.ReasoningOutput >= 0)
            {
                reasoning = new ReasoningOptions();
                if (aiapp.ReasoningEffort >= 0)
                {
                    reasoning.Effort = (ReasoningEffort)(aiapp.ReasoningEffort ?? 0);
                }
                if (aiapp.ReasoningOutput >= 0)
                {
                    reasoning.Output = (ReasoningOutput)(aiapp.ReasoningOutput ?? 0);
                }

            }
            ChatResponseFormat? responseFormat = default;
            if (!string.IsNullOrEmpty(aiapp.ResponseFormat))
            {
                switch (aiapp.ResponseFormat)
                {
                    case "Json":
                        responseFormat = ChatResponseFormat.Json;
                        break;
                    case "Text":
                        responseFormat = ChatResponseFormat.Text;
                        break;
                    default:
                        break;
                }
            }
            return new Microsoft.Extensions.AI.ChatOptions
            {
                MaxOutputTokens = aiModel.AnswerTokens,
                Temperature = (float)(aiapp.Temperature / 100),
                Instructions = systemPrompt,
                Reasoning = reasoning,
                ResponseFormat = responseFormat
            };
        }

        /// <summary>
        /// 压缩摘要的字符上限：可用提问预算的 1/5（摘要也占 systemPrompt 预算），最少 2000 字符；
        /// 模型未配置提问预算时给 20000（仅作兜底，不代表真实预算）。
        /// </summary>
        internal static int GetCompactionMaxLength(int maxAskPromptSize, int answerTokens, string? systemPrompt)
        {
            var promptBudget = TokenEstimator.ResolveAskBudget(maxAskPromptSize, answerTokens, systemPrompt);
            return promptBudget > 0 ? Math.Max(CharLimits.CompactionSummaryMin, TokenEstimator.ToCharCount(promptBudget / 5)) : CharLimits.CompactionSummaryNoBudget;
        }

        /// <summary>
        /// 把会话标识转成稳定随机种子（SHA256 前 4 字节）：同一会话得到同一模型，跨轮命中提示词缓存；
        /// 不同会话种子不同，仍能随机分摊到不同模型，不破坏 auto 模型的负载均衡。
        /// </summary>
        internal static int StableSeed(string text)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text ?? ""));
            return BitConverter.ToInt32(bytes, 0);
        }

        /// <summary>
        /// auto 模型的统一解析入口：按 scopeId 稳定种子洗牌后取第一个模型。
        /// <para>
        /// ⭐ 所有 auto 解析调用点必须经本方法，禁止各自 new Random() 或换选择算法——
        /// 此前「对话主路径洗牌取首 / 压缩路径取随机下标 / 预热与绑定智能体压缩无种子随机」三种实现并存，
        /// 同一会话在不同链路解析出不同模型：压缩摘要与主对话模型错位导致提示词缓存失效，
        /// 无种子路径每轮换模型。scopeId 约定：主对话/预热用 AIChatsId；
        /// 绑定智能体的独立上下文用 "{AIChatsId}_agent_{appId}"（与 MessageStoreCompaction 的 key 一致）。
        /// </para>
        /// </summary>
        internal static string ResolveAutoChatModelId(List<AIModelsDto> allModels, string scopeId)
        {
            var random = new Random(StableSeed(scopeId));
            return allModels.OrderBy(_ => random.Next()).First().Id.ToString();
        }

        /// <summary>
        /// 是否 Auto 模式：全部模型 auto 或自选模型 auto:模型ID1,模型ID2
        /// </summary>
        internal static bool IsAutoChatModel(string? chatModelId)
        {
            if (string.IsNullOrWhiteSpace(chatModelId)) return false;
            var value = chatModelId.Trim();
            return string.Equals(value, AIAppsDto.AutoChatModelId, StringComparison.OrdinalIgnoreCase)
                || value.StartsWith(AIAppsDto.AutoChatModelPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 解析自选 Auto 模式选定的候选模型 ID；全部模型 auto 返回空列表（表示不限制）
        /// </summary>
        internal static List<long> GetAutoCandidateModelIds(string? chatModelId)
        {
            if (string.IsNullOrWhiteSpace(chatModelId)) return new List<long>();
            var value = chatModelId.Trim();
            if (!value.StartsWith(AIAppsDto.AutoChatModelPrefix, StringComparison.OrdinalIgnoreCase)) return new List<long>();
            return value.Substring(AIAppsDto.AutoChatModelPrefix.Length)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToTryInt64())
                .Where(t => t > 0)
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// 按 Auto 模式候选范围过滤可用聊天模型：auto 用全量，auto:模型ID列表 仅保留选中的模型；
        /// 选中的模型全部被删除/停用时回退用全量，避免智能体因配置失效无法对话
        /// </summary>
        internal static List<AIModelsDto> FilterAutoChatModels(List<AIModelsDto> allModels, string? chatModelId)
        {
            var candidateIds = GetAutoCandidateModelIds(chatModelId);
            if (candidateIds.Count == 0) return allModels;
            var selected = allModels.Where(m => candidateIds.Contains(m.Id)).ToList();
            return selected.Count > 0 ? selected : allModels;
        }

        /// <summary>
        /// Auto 模式统一解析入口（带候选范围）：先按 ChatModelID（auto / auto:模型ID列表）过滤候选模型，再按 scopeId 稳定种子取主模型
        /// </summary>
        internal static string ResolveAutoChatModelId(List<AIModelsDto> allModels, string? chatModelId, string scopeId)
        {
            return ResolveAutoChatModelId(FilterAutoChatModels(allModels, chatModelId), scopeId);
        }
        /// <summary>
        /// 获取ai应用配置
        /// </summary>
        /// <param name="aiapp"></param>
        /// <param name="aIPrompts"></param>
        /// <param name="systemPrompt"></param>
        /// <param name="par"></param>
        /// <param name="parAi"></param>
        /// <param name="withCapabilities">是否挂载工具/技能/记忆/文生图：一次性元任务（如推荐问题）传 false，省掉一轮工具枚举</param>
        /// <param name="readOnlyHistory">会话历史是否只读：true 时本次调用读得到历史但不写回去，不至于把元指令污染进对话</param>
        /// <param name="userQuery">当前用户提问：开启记忆时用于自动召回高相关记忆，为空则跳过召回</param>
        /// <param name="perRound">本轮覆盖上下文：聊天发送时由 DTO 字段构造的临时知识库/Skill 追加配置（不落库、仅本轮生效），为 null 表示沿用智能体默认绑定</param>
        /// <param name="aIChatHistorysId">本轮回复对应的聊天历史记录Id（TAIChatHistorys.Id），写入消息时携带</param>
        /// <returns></returns>
        public async Task<ChatClientAgentOptions> GetAppAIAgentOptions(AIAppsDto aiapp, AIPromptsDto aIPrompts, string systemPrompt, AIChatHistorysDto par, CancellationToken cancellationToken = default, bool withCapabilities = true, bool readOnlyHistory = false, string? userQuery = null, AIPerRoundOverride? perRound = null, long? aIChatHistorysId = null)
        {
            #region 能力协议提示词（记忆管理协议 / 文生图透传约束）
            systemPrompt = AppendCapabilityPrompts(systemPrompt, aiapp);
            #endregion
            #region 记忆自动召回（按当前提问召回高相关记忆，追加在历史尾部注入，避免依赖模型主动调用 SearchMemory）
            // 不拼进 system prompt：召回文本每轮随提问变化，注入会让提示词前缀每轮漂移、跨轮缓存全部失效
            var recallContext = string.Empty;
            if (aiapp.IsMemory && withCapabilities && !string.IsNullOrWhiteSpace(userQuery))
            {
                recallContext = await _aIAgentMemoryService.BuildAutoRecallContextAsync(userQuery!);
            }
            #endregion
            // Token配置来自模型配置（提问最大token数/回答最大token数）
            // Auto模式（全部模型 auto / 自选模型 auto:模型ID列表）：解析为实际模型。按会话固定随机种子：同一会话稳定命中同一模型（跨轮命中提示词缓存），
            // 不同会话仍随机分摊到不同模型，不破坏负载均衡
            if (IsAutoChatModel(aiapp.ChatModelID))
            {
                var allModels = await aIModelsService.GetNoPerALLList(1);
                if (allModels.Count == 0)
                {
                    throw new UserFriendlyException("当前没有可用的聊天模型，请联系管理员配置模型。");
                }
                aiapp.ChatModelID = ResolveAutoChatModelId(allModels, aiapp.ChatModelID, par.AIChatsId.ToString());
            }
            var aiModel = await aIModelsService.GetNoPerDetails(aiapp.ChatModelID.ToTryInt64());
            #region 获取压缩聊天记录提示词
            // 摘要不再拼进 system prompt，改为追加在历史尾部（与记忆召回同口径）：
            // 摘要随历史增长每轮重算，拼进 system prompt 会让前缀每轮漂移、跨轮缓存失效；放尾部则前缀稳定
            var compactionContext = string.Empty;
            if (aiapp.IsAutoGetAIMessageCompaction && aiapp.IsAIMessageCompaction && par.ExternalMessages is not { Count: > 0 })
            {
                // 摘要也占模型输入预算：按不含摘要的提示词估算可用预算，摘要最多占其中的 1/5
                var compactionMaxLength = GetCompactionMaxLength(aiModel.MaxAskPromptSize, aiModel.AnswerTokens, systemPrompt);
                compactionContext = await _aIChatMessageStoreCompactionService.GetThreadPrompt(par.AIChatsId.ToString(), compactionMaxLength);
            }
            #endregion
            #region 本轮动态挂载说明（用户 / 面板动态选择的知识库/技能/MCP，按选择顺序，历史尾部注入）
            var dynamicMountContext = withCapabilities ? await BuildDynamicMountContextAsync(aiapp, perRound) : string.Empty;
            #endregion
            // 召回文本/摘要/动态挂载说明都在历史尾部注入、不在 systemPrompt 里，但同样占模型输入：必须并入提问预算，
            // 否则历史裁剪按“不含它们”的预算放行，加上后就会顶过模型窗口（表现为模型报输入长度越界）
            var promptForBudget = systemPrompt
                + (string.IsNullOrWhiteSpace(recallContext) ? "" : "\n" + recallContext)
                + (string.IsNullOrWhiteSpace(compactionContext) ? "" : "\n" + compactionContext)
                + (string.IsNullOrWhiteSpace(dynamicMountContext) ? "" : "\n" + dynamicMountContext);
            var historyProvider = new KevinChatMessageStore(kevinAIChatMessageStore, par.AIChatsId.ToString(), aiapp.IsAIMessageCompaction ? aiapp.ConversationTurnsExceed : 0, TokenEstimator.ResolveAskBudget(aiModel.MaxAskPromptSize, aiModel.AnswerTokens, promptForBudget), aiapp.ContentLengthLimit)
            {
                AIChatHistorysId = aIChatHistorysId,
                ReadOnlyHistory = readOnlyHistory,
                RecallContext = recallContext,
                CompactionContext = compactionContext,
                DynamicMountContext = string.IsNullOrWhiteSpace(dynamicMountContext) ? null : dynamicMountContext
            };
            var chatAgOs = new ChatClientAgentOptions
            {
                Name = aiapp.Name,
                Description = BuildAgentDescription(aiapp, aIPrompts),
                ChatOptions = GetAppChatOptions(aiapp, aiModel, systemPrompt),
                ChatHistoryProvider = historyProvider
            };
            #region AI配置
            // 一次性元任务（推荐问题等）不挂能力：既要工具也没用，还会白跑一轮 MCP 工具枚举；
            // 下面全部能力挂载都在本 region 内，到这里 chatAgOs 已经完整，直接返回即可
            if (!withCapabilities) return chatAgOs;
            if (aiapp.IsAITools)
            {
                await MountUserToolsAsync(aiapp, chatAgOs);
                await MountSubAgentToolsAsync(aiapp, par, chatAgOs, cancellationToken);
                MountCompactionHistoryTool(aiapp, chatAgOs);
            }
            if (aiapp.IsMcp)
            {
                await MountMcpToolsAsync(aiapp, chatAgOs, perRound?.SelectedMcpIds);
            }
            await TryMountKnowledgeSearchToolAsync(aiapp, chatAgOs, perRound);
            await MountMemoryToolsAsync(aiapp, chatAgOs);
            MountUserPreferenceTool(chatAgOs);
            await TryMountImageGenToolAsync(aiapp, chatAgOs);
            await MountSkillsAsync(aiapp, chatAgOs, perRound?.SelectedSkillIds, perRound?.ExcludeDefaultSkills ?? false);
            MountPlanContextProviders(chatAgOs);
            ApplyExternalToolConstraints(chatAgOs, par);
            DedupeAndSortTools(chatAgOs);
            WrapSkillCallLog(aiapp, par, chatAgOs, aIChatHistorysId);
            #endregion
            return chatAgOs;
        }

        /// <summary>
        /// 一次性调用当前智能体用的配置：与主对话同模型、同系统提示词、同会话历史窗口，
        /// 但不挂工具/技能/记忆，且会话历史只读。
        /// <para>
        /// 用于“推荐问题”这类元任务：它的输入输出不是真实对话，写回去会污染后续上下文；
        /// 又必须是一份独立实例，因为 CreateOpenAIAgentAndSendMSG 会按入参就地清空传入 options 的工具与技能上下文，
        /// 与主回答共用同一个对象会把本轮回答的能力一起清掉。
        /// </para>
        /// </summary>
        public Task<ChatClientAgentOptions> GetOneShotAIAgentOptions(AIAppsDto aiapp, AIPromptsDto aIPrompts, string systemPrompt, AIChatHistorysDto par, CancellationToken cancellationToken = default)
            => GetAppAIAgentOptions(aiapp, aIPrompts, systemPrompt, par, cancellationToken, withCapabilities: false, readOnlyHistory: true);

        /// <summary>
        /// 获取子ai应用
        /// </summary>
        /// <param name="aiapp"></param>
        /// <param name="parAi"></param>
        /// <param name="par"></param>
        /// <param name="cancellationToken"></param>
        /// <param name="referenceDepth">深度为0时可以获取到子ai应用，深度为1时可以获取到子ai应用的子ai应用，以此类推 最多八级引用</param>
        /// <param name="callerAppName">调用方（父）智能体名称，仅用于子智能体调用记录里隐藏对话标题</param>
        /// <returns></returns>
        public async Task<AIAgent> GetAppAIAgent(AIAppsDto aiapp, AIChatHistorysDto par, CancellationToken cancellationToken = default, int referenceDepth = 0, int MaxReferenceDepth = 8, string? callerAppName = null)
        {
            // Auto模式（全部模型 auto / 自选模型 auto:模型ID列表）：子智能体按会话与子智能体 ID 稳定选择一个模型
            if (IsAutoChatModel(aiapp.ChatModelID))
            {
                var allModels = await aIModelsService.GetNoPerALLList(1);
                if (allModels.Count == 0)
                {
                    throw new UserFriendlyException("当前没有可用的聊天模型，请联系管理员配置模型。");
                }
                aiapp.ChatModelID = ResolveAutoChatModelId(allModels, aiapp.ChatModelID, par.AIChatsId.ToString() + "_agent_" + aiapp.Id.ToString());
            }
            var aIModels = await aIModelsService.GetNoPerDetails(aiapp.ChatModelID.ToTryInt64());
            var aIPrompts = await aIPromptsService.GetNoPerDetails(aiapp.AIPromptID);
            string systemPrompt = SystemPrompt.SystemPromptText;
            // 用户 AI 上下文（个人中心的身份设定/用户偏好）：子智能体与主对话同会话同用户，注入同一份用户级上下文
            var userContextPrompt = await _userAIContextService.BuildUserContextPromptAsync(CurrentUser?.UserId ?? 0);
            if (!string.IsNullOrWhiteSpace(userContextPrompt)) systemPrompt += "\n" + userContextPrompt;
            systemPrompt += "\n 智能体提示词规则：\n" + aIPrompts.Prompt;
            systemPrompt = AppendCapabilityPrompts(systemPrompt, aiapp);
            // 获取压缩聊天记录提示词：追加在历史尾部（与主路径同口径），摘要每轮重算，放 system prompt 会让前缀漂移、缓存失效
            var compactionContext = string.Empty;
            if (aiapp.IsAutoGetAIMessageCompaction && aiapp.IsAIMessageCompaction)
            {
                // 摘要也占模型输入预算：按不含摘要的提示词估算可用预算，摘要最多占其中的 1/5
                var compactionMaxLength = GetCompactionMaxLength(aIModels.MaxAskPromptSize, aIModels.AnswerTokens, systemPrompt);
                compactionContext = await _aIChatMessageStoreCompactionService.GetThreadPrompt(par.AIChatsId.ToString() + "_agent_" + aiapp.Id.ToString(), compactionMaxLength);
            }
            var promptForBudget = systemPrompt + (string.IsNullOrWhiteSpace(compactionContext) ? "" : "\n" + compactionContext);
            var chatAgOs = new ChatClientAgentOptions
            {
                Name = aiapp.Name,
                Description = BuildAgentDescription(aiapp, aIPrompts),
                ChatOptions = GetAppChatOptions(aiapp, aIModels, systemPrompt),
                ChatHistoryProvider = new KevinChatMessageStore(kevinAIChatMessageStore, par.AIChatsId.ToString() + "_agent_" + aiapp.Id.ToString(), aiapp.IsAIMessageCompaction ? aiapp.ConversationTurnsExceed : 0, TokenEstimator.ResolveAskBudget(aIModels.MaxAskPromptSize, aIModels.AnswerTokens, promptForBudget), aiapp.ContentLengthLimit)
                {
                    CompactionContext = compactionContext
                }
            };
            #region AI配置
            if (aiapp.IsAITools)
            {
                await MountUserToolsAsync(aiapp, chatAgOs);
                if (referenceDepth < MaxReferenceDepth)
                {
                    // 深度为 0 可获取子智能体，为 1 可获取子智能体的子智能体，以此类推，最多 MaxReferenceDepth 级
                    await MountSubAgentToolsAsync(aiapp, par, chatAgOs, cancellationToken, referenceDepth + 1, MaxReferenceDepth);
                }
            }
            if (aiapp.IsMcp)
            {
                await MountMcpToolsAsync(aiapp, chatAgOs);
            }
            await TryMountKnowledgeSearchToolAsync(aiapp, chatAgOs);
            await MountMemoryToolsAsync(aiapp, chatAgOs);
            MountUserPreferenceTool(chatAgOs);
            await TryMountImageGenToolAsync(aiapp, chatAgOs);
            await MountSkillsAsync(aiapp, chatAgOs);
            DedupeAndSortTools(chatAgOs);
            WrapSkillCallLog(aiapp, par, chatAgOs, null);
            #endregion

            var aiAgent = await aIAgentService.CreateOpenAIAgent(new AISetting
            {
                AIUrl = aIModels.EndPoint,
                AIKeySecret = aIModels.ModelKey,
                AIDefaultModel = aIModels.ModelName,
                IsStreame = aiapp.MsgType == 2,
                IsHttpLog = aiapp.IsHttpLog,
                MaxRetries = aiapp.MaxRetries,
                NetworkTimeout = aiapp.NetworkTimeout,
                IsAISkills = aiapp.IsSkill,
                IsAITools = aiapp.IsAITools,
                IsMcpTools = aiapp.IsMcp,
                IsMemory = aiapp.IsMemory,
                IsKnowledgeBase = aiapp.KmsId.HasValue && aiapp.KmsId.Value > 0,
                // 子智能体用量上报：模型请求 usage 累加到本次调用自己的累加器（AsyncLocal 按次隔离）
                TokenUsageCallback = TokenUsageCollector.Report,
            }, chatAgOs,
          cancellationToken: cancellationToken);
            // 包一层记录代理：每次工具调用前后写隐藏对话 + TAIChatHistorys（含 token），AsAIFunction 元数据仍取子智能体自身的名称/描述
            return new SubAgentChatRecordingAgent(aiAgent, _subAgentChatRecorder, new SubAgentCallDescriptor
            {
                AppId = aiapp.Id,
                AppName = aiapp.Name ?? "",
                ModelName = aIModels.ModelName ?? "",
                CallerAppName = callerAppName
            });
        }

        /// <summary>
        /// 追加能力相关协议提示词（记忆管理协议、文生图透传约束），对应能力未开启时不追加
        /// </summary>
        private static string AppendCapabilityPrompts(string systemPrompt, AIAppsDto aiapp)
        {
            if (aiapp.IsMemory)
            {
                systemPrompt += "\n" + SystemPrompt.MemoryPromptText;
            }
            if (aiapp.IsImageGeneration)
            {
                systemPrompt += "\n" + SystemPrompt.ImageGenerationPromptText;
            }
            return systemPrompt;
        }

        /// <summary>
        /// 挂载智能体自身配置的工具（IsAITools 开关控制）
        /// </summary>
        private async Task MountUserToolsAsync(AIAppsDto aiapp, ChatClientAgentOptions chatAgOs)
        {
            if (chatAgOs.ChatOptions == default) return;
            // 🔑 能力层：工具
            chatAgOs.ChatOptions.Tools ??= new List<AITool>();
            chatAgOs.ChatOptions.Tools.AddRange(await _aIAgentToolSkillService.GetUserAIAgentToolsAsync(aiapp.Id.ToString(), (CurrentUser?.UserId ?? 0).ToString()));
        }

        /// <summary>
        /// 挂载绑定子智能体工具（IsAITools 开关与引用深度由调用方控制）
        /// </summary>
        /// <param name="childReferenceDepth">子智能体的引用深度；为 null 表示主配置路径（沿用 GetAppAIAgent 默认深度），否则传入递归深度</param>
        private async Task MountSubAgentToolsAsync(AIAppsDto aiapp, AIChatHistorysDto par, ChatClientAgentOptions chatAgOs, CancellationToken cancellationToken, int? childReferenceDepth = null, int maxReferenceDepth = 8)
        {
            if (chatAgOs.ChatOptions == default) return;
            var agentIds = (aiapp.BindIds ?? new List<string>())
                .Where(x => !string.IsNullOrEmpty(x) && x.Contains("agent_"))
                .Select(t => t.Replace("agent_", ""))
                .ToList();
            if (agentIds.Count == 0) return;
            chatAgOs.ChatOptions.Tools ??= new List<AITool>();
            foreach (var item in agentIds)
            {
                var appitem = await GetNoPerDetails(item.ToTryInt64());
                var aIAgent = childReferenceDepth.HasValue
                    ? await GetAppAIAgent(appitem, par, cancellationToken, childReferenceDepth.Value, maxReferenceDepth, aiapp.Name)
                    : await GetAppAIAgent(appitem, par, cancellationToken, callerAppName: aiapp.Name);
                chatAgOs.ChatOptions.Tools.AddRange(aIAgent.AsAIFunction());
            }
        }

        /// <summary>
        /// 挂载聊天记录压缩摘要查询工具（关闭自动压缩但开启压缩时，由模型按需调用 GetAIToolThreadPrompt）
        /// </summary>
        private void MountCompactionHistoryTool(AIAppsDto aiapp, ChatClientAgentOptions chatAgOs)
        {
            if (chatAgOs.ChatOptions == default) return;
            if (aiapp.IsAutoGetAIMessageCompaction || !aiapp.IsAIMessageCompaction) return;
            chatAgOs.ChatOptions.Tools ??= new List<AITool>();
            chatAgOs.ChatOptions.Tools.Add(AIFunctionFactory.Create(_aIChatMessageStoreCompactionService.GetAIToolThreadPrompt, new AIFunctionFactoryOptions
            {
                Name = "GetAIToolThreadPrompt",
                Description = "获取用户历史对话（压缩摘要版本）；用户询问聊天记录时调用。"
            }));
        }

        /// <summary>
        /// 挂载 MCP 工具（IsMcp 开关控制）
        /// </summary>
        private async Task MountMcpToolsAsync(AIAppsDto aiapp, ChatClientAgentOptions chatAgOs, List<long>? selectedMcpIds = null)
        {
            if (chatAgOs.ChatOptions == default) return;
            chatAgOs.ChatOptions.Tools ??= new List<AITool>();
            chatAgOs.ChatOptions.Tools.AddRange(await _aIAgentToolSkillService.GetUserAIAgentMcpToolsAsync(aiapp.Id.ToString(), (CurrentUser?.UserId ?? 0).ToString(), selectedMcpIds));
        }

        /// <summary>
        /// 挂载记忆工具（仅在开启智能体记忆 IsMemory 时，独立于 IsAITools）
        /// </summary>
        private async Task MountMemoryToolsAsync(AIAppsDto aiapp, ChatClientAgentOptions chatAgOs)
        {
            if (!aiapp.IsMemory) return;
            chatAgOs.ChatOptions.Tools ??= new List<AITool>();
            chatAgOs.ChatOptions.Tools.AddRange(await _aIAgentToolSkillService.GetMemoryToolsAsync());
        }

        /// <summary>
        /// 挂载用户 AI 偏好工具（平台级：用户说“记住...”时写入个人中心的身份设定/用户偏好，与系统提示词注入的用户上下文配套）
        /// </summary>
        private void MountUserPreferenceTool(ChatClientAgentOptions chatAgOs)
        {
            chatAgOs.ChatOptions.Tools ??= new List<AITool>();
            chatAgOs.ChatOptions.Tools.Add(AIFunctionFactory.Create(_userAIContextService.SaveUserAIPreferenceAsync, new AIFunctionFactoryOptions
            {
                Name = "SaveUserAIPreference",
                Description = "写入用户个人资料的身份设定（type=identity）或用户偏好（type=preference），写入后所有智能体对话自动生效。identity：系统提示词无「当前用户身份设定」段时，用户自述/纠正身份、职业、工作背景无需说“记住”直接调用写入；已有该段时不要自动覆盖，须先询问用户同意后再传 overwrite=true 覆盖，否则引导用户到个人中心编辑。preference：用户明确要求长期记住某偏好（如“记住：…”“以后…”“我希望你总是…”）时追加，调用前对照已有偏好去重。content 为精炼的一句话；overwrite 仅 identity 使用，默认 false。仅当前智能体/项目相关的记忆用 SaveMemory。"
            }));
        }

        /// <summary>
        /// 挂载技能提供器（IsSkill 开关控制）
        /// </summary>
        private async Task MountSkillsAsync(AIAppsDto aiapp, ChatClientAgentOptions chatAgOs, List<long>? additionalSkillIds = null, bool excludeDefault = false)
        {
            if (!aiapp.IsSkill) return;
            var skillPaths = await _aIAgentToolSkillService.GetUserAIAgentSkillsAsync(aiapp.Id.ToString(), (CurrentUser?.UserId ?? 0).ToString(), additionalSkillIds, excludeDefault);
            var skillsProvider = new AgentSkillsProviderBuilder()
                                     .UseOptions(t =>
                                     {
                                         t.DisableLoadSkillApproval = true;
                                         t.DisableReadSkillResourceApproval = true;
                                         t.DisableRunSkillScriptApproval = true;
                                     })
                                     .UseFileScriptRunner(_pySubprocessScriptRunner.StaticRunAsync);
            foreach (var skillPath in skillPaths)
            {
                skillsProvider.UseFileSkill(Path.Combine(AppContext.BaseDirectory, "Skills", skillPath), new AgentFileSkillsSourceOptions
                {
                    SearchDepth = 2
                });
            }
            var sk = skillsProvider.Build();
            chatAgOs.AIContextProviders = [sk];
        }

        /// <summary>
        /// 挂载官方规划/待办提供器（平台级恒挂：plan/execute 模式 + todos 待办，状态随 AgentSession 跨轮落库恢复）
        /// </summary>
        private static void MountPlanContextProviders(ChatClientAgentOptions chatAgOs)
        {
            var todoProvider = new TodoProvider(new TodoProviderOptions());
            var modeProvider = new AgentModeProvider(new AgentModeProviderOptions
            {
                // 默认直接执行（与现有默认轮一致）；计划轮由应用侧 SetModeAsync 切换，用户确认后再切回 execute
                DefaultMode = "execute",
                // 官方默认说明要求把计划写入文件内存，本平台无文件内存工具，必须自定义模式说明
                Instructions = "## 工作模式协议\n- plan（规划）：分析需求，用 todos_add 建立待办清单，向用户展示计划并征求确认；未获用户确认前禁止执行任何实际操作。\n- execute（执行）：任务较复杂或涉及多个步骤时，无需用户要求，先调用 todos_add 拆分为待办清单，再按清单逐项执行；每完成一项必须立即调用 todos_complete 标记（reason 写明完成原因），全部完成后输出最终结果；已有待办时先调用 get_remaining 查看进度再继续；细节不明时作出合理选择；用户调整需求时用 todos_add 追加新项。\n用户明确要求切换模式时用 mode_set，其余时候不主动切换。"
            });
            // 与技能提供器合并挂载：无技能时同样挂上（todo/mode 与技能开关无关，AI 技能关闭时框架层也会保留这两个提供器）
            chatAgOs.AIContextProviders = chatAgOs.AIContextProviders == null
                ? new List<AIContextProvider> { todoProvider, modeProvider }
                : new List<AIContextProvider>(chatAgOs.AIContextProviders) { todoProvider, modeProvider };
        }

        /// <summary>
        /// 应用调用方外部工具白名单与 ToolMode（OpenAI 兼容接口 tools 字段：客户端声明收敛本轮工具集）
        /// </summary>
        private static void ApplyExternalToolConstraints(ChatClientAgentOptions chatAgOs, AIChatHistorysDto par)
        {
            // 声明非空时只保留智能体已配置工具中命中声明的部分（命中即由服务端执行），未声明的工具本轮不挂载；未命中的声明直接忽略
            if (par.ExternalTools is { Count: > 0 } && chatAgOs.ChatOptions?.Tools is { Count: > 0 } tools)
            {
                var declared = new HashSet<string>(par.ExternalTools.Where(t => t != default && !string.IsNullOrWhiteSpace(t.Name)).Select(t => t.Name), StringComparer.Ordinal);
                chatAgOs.ChatOptions.Tools = tools.Where(t => declared.Contains(t.Name)).ToList();
            }
            if (chatAgOs.ChatOptions != default && !string.IsNullOrWhiteSpace(par.ToolMode))
            {
                chatAgOs.ChatOptions.ToolMode = par.ToolMode switch
                {
                    "none" => ChatToolMode.None,
                    "required" => ChatToolMode.RequireAny,
                    "function" when !string.IsNullOrWhiteSpace(par.ToolModeFunctionName) => ChatToolMode.RequireSpecific(par.ToolModeFunctionName!),
                    _ => ChatToolMode.Auto,
                };
            }
        }

        /// <summary>
        /// 工具列表顺序稳定化 + 全局兜底去重：工具来自多个挂载入口（智能体默认工具/子智能体/MCP/知识库/记忆/偏好等），
        /// 与外部动态选择合并后可能出现同名工具，框架要求工具名唯一、重名直接抛错；
        /// 先按 Name 去重（保留先挂载的默认版本，后到的同名工具跳过），再按 Name 排序：
        /// 工具定义属于提示词前缀的一部分，顺序抖动会导致缓存前缀变化、命中率下降，统一排序保证跨轮稳定
        /// </summary>
        private static void DedupeAndSortTools(ChatClientAgentOptions chatAgOs)
        {
            if (chatAgOs.ChatOptions?.Tools is { Count: > 1 })
            {
                chatAgOs.ChatOptions.Tools = chatAgOs.ChatOptions.Tools
                    .GroupBy(t => t.Name, StringComparer.Ordinal)
                    .Select(g => g.First())
                    .OrderBy(t => t.Name, StringComparer.Ordinal)
                    .ToList();
            }
        }

        /// <summary>
        /// 技能调用日志包装：把本轮挂载的工具（ChatOptions.Tools）与上下文提供器（AIContextProviders，动态提供技能/待办/模式工具）
        /// 统一包上一层记录代理，记录每次调用的操作人/智能体/对话/耗时。
        /// 包装失败只记日志，不影响智能体正常构建。
        /// </summary>
        private void WrapSkillCallLog(AIAppsDto aiapp, AIChatHistorysDto? par, ChatClientAgentOptions chatAgOs, long? aIChatHistorysId)
        {
            try
            {
                var hasTools = chatAgOs.ChatOptions?.Tools is { Count: > 0 };
                var hasProviders = chatAgOs.AIContextProviders != null && chatAgOs.AIContextProviders.Any();
                if (!hasTools && !hasProviders) return;
                var context = _skillCallLogRecorder.BuildContext(aiapp.Id, aiapp.Name ?? "", par?.AIChatsId ?? 0, aIChatHistorysId);
                if (hasTools)
                {
                    var tools = chatAgOs.ChatOptions!.Tools!;
                    for (var i = 0; i < tools.Count; i++)
                    {
                        if (tools[i] is AIFunction function && function is not SkillCallLoggingAIFunction)
                        {
                            tools[i] = new SkillCallLoggingAIFunction(function, _skillCallLogRecorder, context, SkillCallLogClassifier.ResolveSkillType(function));
                        }
                    }
                }
                if (hasProviders)
                {
                    chatAgOs.AIContextProviders = chatAgOs.AIContextProviders!
                        .Select(p => p is SkillCallLoggingAIContextProvider ? p : new SkillCallLoggingAIContextProvider(p, _skillCallLogRecorder, context))
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error($"技能调用日志：包装智能体 {aiapp?.Name}(Id={aiapp?.Id}) 工具失败（已忽略）：{ex.Message}", ex);
            }
        }

        /// <summary>
        /// 按合并后的知识库集合挂载 SearchKnowledge AIFunction（<see cref="GetAppAIAgentOptions"/> 与 <see cref="GetAppAIAgent"/> 共用）。
        /// <para>
        /// 集合 = 智能体默认绑定 KmsId（可被 perRound.ExcludeDefaultKmss 排除）∪ perRound.SelectedKmsIds（本轮追加），
        /// 去重后逐个挂载；perRound 为 null 时即原单库挂载行为。合并集合为空 → 不挂载任何知识库工具。
        /// </para>
        /// <para>
        /// 容错策略与文生图工具一致：知识库不存在/无数据权限或构建异常都不抛错打断主流程，只写警告日志跳过该库。
        /// </para>
        /// </summary>
        private async Task TryMountKnowledgeSearchToolAsync(AIAppsDto aiapp, ChatClientAgentOptions chatAgOs, AIPerRoundOverride? perRound = null)
        {
            if (chatAgOs.ChatOptions == null) return;
            // 合并挂载集合：默认绑定（可被“忽略默认”开关排除）∪ 本轮追加，去重
            var kmsIds = new List<long>();
            if ((perRound == null || !perRound.ExcludeDefaultKmss) && aiapp.KmsId > 0)
            {
                kmsIds.Add(aiapp.KmsId.GetValueOrDefault());
            }
            if (perRound != null) kmsIds.AddRange(perRound.SelectedKmsIds);
            kmsIds = kmsIds.Distinct().ToList();
            // 硬上限：防止本轮工具列表无限膨胀拖慢模型调用，超出部分跳过并告警
            const int MaxPerRoundKmsMountCount = 20;
            if (kmsIds.Count > MaxPerRoundKmsMountCount)
            {
                LogHelper.logger.Warn($"智能体 {aiapp.Name}(Id={aiapp.Id}) 本轮知识库挂载数 {kmsIds.Count} 超上限 {MaxPerRoundKmsMountCount}，仅挂载前 {MaxPerRoundKmsMountCount} 个");
                kmsIds = kmsIds.Take(MaxPerRoundKmsMountCount).ToList();
            }
            if (kmsIds.Count == 0) return;
            foreach (var kmsId in kmsIds)
            {
                try
                {
                    var kmsTool = await _knowledgeSearchToolService.BuildSearchFunction(aiapp, kmsId);
                    if (kmsTool != null)
                    {
                        chatAgOs.ChatOptions.Tools ??= new List<AITool>();
                        chatAgOs.ChatOptions.Tools.Add(kmsTool);
                    }
                    else
                    {
                        LogHelper.logger.Warn($"智能体 {aiapp.Name}(Id={aiapp.Id}) 的知识库 KmsId={kmsId} 不存在、已删除或无数据权限，跳过 SearchKnowledge 工具挂载");
                    }
                }
                catch (Exception ex)
                {
                    LogHelper.logger.Warn($"智能体 {aiapp.Name}(Id={aiapp.Id}) 挂载知识库 KmsId={kmsId} 搜索工具失败，跳过: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 本轮动态挂载说明（<see cref="KevinChatMessageStore.DynamicMountContext"/>，历史尾部注入）：
        /// 把用户 / 面板动态选择的知识库/技能/MCP 按【前端点击选择顺序】解析出名称，合成为面向模型的提示文本，
        /// 让模型知道本轮临时挂载了什么——用户问"我选了哪些技能/MCP/知识库"时模型可以按清单如实回答。
        /// <para>
        /// 名称解析不出来（无数据权限/已删除）的 Id 按实际挂载结果跳过；技能/MCP 受智能体开关管控，
        /// 开关关闭时按未生效如实标注，避免模型对已挂载/未挂载产生错觉。
        /// </para>
        /// </summary>
        private async Task<string> BuildDynamicMountContextAsync(AIAppsDto aiapp, AIPerRoundOverride? perRound)
        {
            if (perRound == null) return string.Empty;
            var lines = new List<string>();
            if (perRound.SelectedKmsIds is { Count: > 0 })
            {
                var kmsNames = await _knowledgeSearchToolService.GetKmsNamesByIds(perRound.SelectedKmsIds);
                lines.Add($"- 追加知识库（按选择顺序）：{(kmsNames.Count > 0 ? string.Join("、", kmsNames) : "（所选知识库均不可用）")}");
            }
            if (perRound.SelectedSkillIds is { Count: > 0 })
            {
                if (aiapp.IsSkill)
                {
                    var skills = await aISkillToolManagementService.GetDataPerSkillsByIds(perRound.SelectedSkillIds);
                    var nameById = skills.ToDictionary(t => t.Id, t => t.Name);
                    var skillNames = perRound.SelectedSkillIds.Where(nameById.ContainsKey).Select(t => nameById[t]).ToList();
                    lines.Add($"- 追加技能（按选择顺序）：{(skillNames.Count > 0 ? string.Join("、", skillNames) : "（所选技能均不可用）")}");
                }
                else
                {
                    lines.Add("- 用户追加了技能，但本智能体未开启技能能力，本轮技能选择未生效");
                }
            }
            if (perRound.SelectedMcpIds is { Count: > 0 })
            {
                if (aiapp.IsMcp)
                {
                    var mcps = await aISkillToolManagementService.GetDataPerMcpsByIds(perRound.SelectedMcpIds);
                    var nameById = mcps.ToDictionary(t => t.Id, t => t.Name);
                    var mcpNames = perRound.SelectedMcpIds.Where(nameById.ContainsKey).Select(t => nameById[t]).ToList();
                    lines.Add($"- 追加MCP服务（按选择顺序）：{(mcpNames.Count > 0 ? string.Join("、", mcpNames) : "（所选MCP均不可用）")}");
                }
                else
                {
                    lines.Add("- 用户追加了MCP服务，但本智能体未开启MCP能力，本轮MCP选择未生效");
                }
            }
            if (perRound.ExcludeDefaultKmss) lines.Add("- 本轮已忽略智能体默认绑定的知识库");
            if (perRound.ExcludeDefaultSkills) lines.Add("- 本轮已忽略智能体默认绑定的技能");
            if (lines.Count == 0) return string.Empty;
            var text = "# 本轮动态挂载说明\n用户在本轮对话前通过面板动态选择了以下内容（仅本轮生效，不改变智能体默认配置）：\n"
                + string.Join("\n", lines)
                + "\n回答时优先使用以上本轮挂载的能力；当用户询问\"我本轮挂载/选择了哪些知识库、技能或MCP\"时，按本清单如实回答。";
            return text.Length > CharLimits.AskCapabilityList ? text.Substring(0, CharLimits.AskCapabilityList) + "\n（清单已截断）" : text;
        }

        /// <summary>
        /// 按智能体配置挂载 GenerateImage AIFunction（<see cref="GetAppAIAgentOptions"/> 与 <see cref="GetAppAIAgent"/> 共用）。
        /// <para>
        /// 容错策略：任何一环缺失都不抛异常打断主流程 ——
        /// <list type="bullet">
        ///   <item><description><c>IsImageGeneration=false</c>：直接跳过</description></item>
        ///   <item><description><c>ImageGenModelID</c> 未设置：跳过并写警告日志（避免用户开了开关没选模型时对话直接失败）</description></item>
        ///   <item><description>模型不存在或类型不含 <see cref="AIModelType.ImageGeneration"/> 标记：跳过并写警告日志</description></item>
        ///   <item><description>模型 EndPoint 为空：跳过并写警告日志</description></item>
        /// </list>
        /// 只有配置齐全时才真正把工具加进 <see cref="ChatClientAgentOptions"/>，避免模型看到工具但调用时才发现配置错误。
        /// </para>
        /// </summary>
        private async Task TryMountImageGenToolAsync(AIAppsDto aiapp, ChatClientAgentOptions chatAgOs)
        {
            if (!aiapp.IsImageGeneration) return;
            if (chatAgOs.ChatOptions == null) return;

            if (!aiapp.ImageGenModelID.HasValue || aiapp.ImageGenModelID.Value <= 0)
            {
                LogHelper.logger.Warn($"智能体 {aiapp.Name}(Id={aiapp.Id}) 开启了 IsImageGeneration 但未绑定 ImageGenModelID，跳过 GenerateImage 工具挂载");
                return;
            }

            AIModelsDto imageModel;
            try
            {
                imageModel = await aIModelsService.GetNoPerDetails(aiapp.ImageGenModelID.Value);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn($"智能体 {aiapp.Name}(Id={aiapp.Id}) 绑定的文生图模型 Id={aiapp.ImageGenModelID} 解析失败，跳过 GenerateImage 工具挂载: {ex.Message}");
                return;
            }

            if (!imageModel.AIModelType.HasFlag(AIModelType.ImageGeneration))
            {
                LogHelper.logger.Warn($"智能体 {aiapp.Name}(Id={aiapp.Id}) 绑定的模型 {imageModel.ModelName} AIModelType={imageModel.AIModelType} 不含 ImageGeneration 标记，跳过挂载");
                return;
            }
            if (string.IsNullOrWhiteSpace(imageModel.EndPoint))
            {
                LogHelper.logger.Warn($"智能体 {aiapp.Name}(Id={aiapp.Id}) 绑定的文生图模型 {imageModel.ModelName} EndPoint 为空，跳过挂载");
                return;
            }

            var config = new ImageGenModelConfig(imageModel.EndPoint, imageModel.ModelName, imageModel.ModelKey);
            chatAgOs.ChatOptions.Tools ??= new List<AITool>();
            chatAgOs.ChatOptions.Tools.Add(_imageGenToolFactory.BuildGenerateFunction(config));
        }
    }
}
