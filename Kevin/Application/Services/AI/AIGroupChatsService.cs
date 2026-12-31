using Common;
using kevin.AI.AgentFramework.Const;
using kevin.AI.AgentFramework.Dto;
using kevin.AI.AgentFramework.Interfaces;
using kevin.AI.AgentFramework.Interfaces.Safety;
using kevin.AI.AgentFramework.Modality;
using kevin.AI.AgentFramework.TextLimits;
using kevin.Domain.Entities.AI;
using kevin.Domain.EventBus;
using kevin.Domain.Events;
using kevin.Domain.Interfaces.IRepositories;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using Kevin.AI.Dto;
using Kevin.log4Net;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 智能体群聊服务：群聊配置 CRUD + 群聊会话创建 + 多智能体协调执行引擎。
    /// <para>
    /// 协调策略（优先级 + 终结者）：成员按 Priority 升序发言；每轮所有非终结者依次发言，
    /// 发言前经共享历史看到此前所有成员的完整发言（共享上下文、互相借鉴迭代改进）；
    /// 循环 MaxRounds 轮后由终结者最后汇总发言并终止；无终结者时最后一轮最后一位成员即最终回答。
    /// </para>
    /// </summary>
    public class AIGroupChatsService : BaseService, IAIGroupChatsService
    {
        public IAIGroupChatsRp aIGroupChatsRp { get; set; }

        public IAIGroupChatMembersRp aIGroupChatMembersRp { get; set; }

        public IAIGroupChatsBindIdService aIGroupChatsBindIdService { get; set; }

        public IAIAppsService aIAppsService { get; set; }

        public IAIPromptsService aIPromptsService { get; set; }

        public IAIModelsService aIModelsService { get; set; }

        public IAIAgentService aIAgentService { get; set; }

        public IKevinAIChatMessageStore kevinAIChatMessageStore { get; set; }

        public IAIChatsService aIChatsService { get; set; }

        public IAIChatsRp aIChatsRp { get; set; }

        public IAIChatHistorysRp aIChatHistorysRp { get; set; }

        public IAIGroupChatGateLogRp aIGroupChatGateLogRp { get; set; }

        private readonly IAIChatHistorysBindLogService _aIChatHistorysBindLogService;

        private readonly IAIChatPlanService _aIChatPlanService;

        private readonly IAIShareInfoService _aIShareInfoService;

        private readonly IAIInputOutputSafetyService _aIInputOutputSafetyService;

        private readonly IUserAIContextService _userAIContextService;

        private readonly IModalityContentBuilder _modalityContentBuilder;

        private readonly IServiceScopeFactory _scopeFactory;

        public AIGroupChatsService(IHttpContextAccessor _httpContextAccessor, IAIGroupChatsRp _aIGroupChatsRp, IAIGroupChatMembersRp _aIGroupChatMembersRp, IAIGroupChatsBindIdService _aIGroupChatsBindIdService,
            IAIAppsService _aIAppsService, IAIPromptsService _aIPromptsService, IAIModelsService _aIModelsService, IAIAgentService _aIAgentService,
            IKevinAIChatMessageStore _kevinAIChatMessageStore, IAIChatsService _aIChatsService, IAIChatsRp _aIChatsRp, IAIChatHistorysRp _aIChatHistorysRp,
            IAIGroupChatGateLogRp _aIGroupChatGateLogRp,
            IAIShareInfoService aIShareInfoService, IAIInputOutputSafetyService aIInputOutputSafetyService, IUserAIContextService userAIContextService,
            IModalityContentBuilder modalityContentBuilder, IAIChatHistorysBindLogService aIChatHistorysBindLogService, IAIChatPlanService aIChatPlanService, IServiceScopeFactory scopeFactory) : base(_httpContextAccessor)
        {
            this.aIGroupChatsRp = _aIGroupChatsRp;
            this.aIGroupChatMembersRp = _aIGroupChatMembersRp;
            this.aIGroupChatsBindIdService = _aIGroupChatsBindIdService;
            this.aIAppsService = _aIAppsService;
            this.aIPromptsService = _aIPromptsService;
            this.aIModelsService = _aIModelsService;
            this.aIAgentService = _aIAgentService;
            this.kevinAIChatMessageStore = _kevinAIChatMessageStore;
            this.aIChatsService = _aIChatsService;
            this.aIChatsRp = _aIChatsRp;
            this.aIChatHistorysRp = _aIChatHistorysRp;
            this.aIGroupChatGateLogRp = _aIGroupChatGateLogRp;
            this._aIShareInfoService = aIShareInfoService;
            this._aIInputOutputSafetyService = aIInputOutputSafetyService;
            this._userAIContextService = userAIContextService;
            this._modalityContentBuilder = modalityContentBuilder;
            this._aIChatHistorysBindLogService = aIChatHistorysBindLogService;
            this._aIChatPlanService = aIChatPlanService;
            this._scopeFactory = scopeFactory;
        }

        #region 群聊配置 CRUD

        /// <summary>
        /// 分页获取群聊配置（管理页，含成员）
        /// </summary>
        public async Task<dtoPageData<AIGroupChatsDto>> GetPageData(dtoPagePar<string> dtoPage)
        {
            var result = new dtoPageData<AIGroupChatsDto>();
            int skip = dtoPage.GetSkip();
            var data = aIGroupChatsRp.Query(isTenant: true, isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => t.Name.Contains(dtoPage.searchKey) || (t.Describe ?? "").Contains(dtoPage.searchKey));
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
            if (dtoPage is dtoAIGroupChatsQuery query)
            {
                if (query.IsSystem != null)
                {
                    var isSystem = query.IsSystem.Value;
                    data = data.Where(t => t.IsSystem == isSystem);
                }
                if (query.MemberAppId != null && query.MemberAppId > 0)
                {
                    var appId = query.MemberAppId.Value;
                    var memberQuery = aIGroupChatMembersRp.Query(isTenant: true, isDataPer: false);
                    data = data.Where(t => memberQuery.Any(m => m.IsDelete == false && m.AppId == appId && m.GroupChatId == t.Id));
                }
                if (!string.IsNullOrWhiteSpace(query.CreateUser))
                {
                    var createUser = query.CreateUser;
                    data = data.Where(t => t.CreateUser != null && (t.CreateUser.Name ?? "").Contains(createUser));
                }
            }
            result.total = await data.CountAsync();
            var dbdata = await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPage.pageSize)
                .Include(t => t.Members).ThenInclude(m => m.App).Include(t => t.CreateUser).Include(t => t.UpdateUser).ToListAsync();
            // Members 嵌套映射不参与 AutoMapper 自动映射（缺少元素级 TypeMap），随后由 BuildMembersDtos 重建
            result.data = dbdata.MapToList<AIGroupChatsDto>(cfg =>
            {
                cfg.CreateMap<TAIGroupChats, AIGroupChatsDto>()
                    .ForMember(d => d.Members, o => o.Ignore());
            });
            foreach (var dto in result.data)
            {
                var entity = dbdata.FirstOrDefault(d => d.Id == dto.Id);
                dto.CreateUser = entity?.CreateUser?.Name;
                dto.UpdateUser = entity?.UpdateUser?.Name;
                dto.Members = BuildMembersDtos(entity);
            }
            return result;
        }

        /// <summary>
        /// 获取当前租户全部可用群聊（成员数 > 0，聊天页选择器用）
        /// </summary>
        public async Task<List<AIGroupChatsDto>> GetMyGroupChats()
        {
            var query = aIGroupChatsRp.Query(isTenant: true, isDataPer: false)
                .Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!CurrentUser.IsSuperAdmin)
            {
                var groupChatIds = await GetMyGroupChatIdsAsync();
                query = query.Where(t => groupChatIds.Contains(t.Id));
            }
            var list = await query
                .Include(t => t.Members).ThenInclude(m => m.App)
                .OrderByDescending(t => t.CreateTime)
                .ToListAsync();
            var result = new List<AIGroupChatsDto>();
            foreach (var item in list)
            {
                if (item.Members == null || !item.Members.Any(m => m.IsDelete == false)) continue;
                var dto = item.MapTo<AIGroupChatsDto>();
                dto.Members = BuildMembersDtos(item);
                result.Add(dto);
            }
            return result;
        }

        /// <summary>
        /// 当前用户绑定的可用群聊Id（user_用户Id / role_角色Id 匹配）
        /// </summary>
        private async Task<List<long>> GetMyGroupChatIdsAsync()
        {
            var bindIds = new List<string> { "user_" + CurrentUser.UserId.ToString() };
            if (CurrentUser.RoleIds?.Count > 0)
            {
                bindIds.AddRange(CurrentUser.RoleIds.Select(t => "role_" + t.ToString()).ToList());
            }
            return (await aIGroupChatsBindIdService.GetListById(bindIds)).Select(t => t.TAIGroupChatsId).ToList();
        }

        /// <summary>
        /// 获取群聊详情（含成员）
        /// </summary>
        public async Task<AIGroupChatsDto> GetDetails(long id)
        {
            var item = await aIGroupChatsRp.Query(isTenant: true, isDataPer: false)
                .Include(t => t.Members).ThenInclude(m => m.App)
                .FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Id == id);
            if (item == default) throw new UserFriendlyException("群聊不存在或已删除");
            var dto = item.MapTo<AIGroupChatsDto>();
            dto.Members = BuildMembersDtos(item);
            dto.BindIds = (await aIGroupChatsBindIdService.GetListByBindId(dto.Id.ToString())).Select(t => t.BindId).ToList();
            return dto;
        }

        /// <summary>
        /// 新增或编辑群聊：成员整体提交，编辑时按 GroupChatId 软删旧成员后全量重建
        /// </summary>
        public async Task<bool> AddEdit(AIGroupChatsDto par)
        {
            if (string.IsNullOrWhiteSpace(par.Name)) throw new UserFriendlyException("群聊名称不能为空");
            if (par.Members == null || par.Members.Count == 0) throw new UserFriendlyException("群聊至少需要一个成员");
            if (par.Members.GroupBy(t => t.AppId).Any(g => g.Count() > 1)) throw new UserFriendlyException("群聊成员不能重复");
            if (await aIGroupChatsRp.Query(isTenant: true, isDataPer: true)
                .AnyAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Name == par.Name && t.Id != par.Id))
            {
                throw new UserFriendlyException("群聊名称已存在");
            }
            var availableApps = await aIAppsService.GetMyALLList();
            foreach (var m in par.Members)
            {
                if (availableApps.Any(t => t.Id == m.AppId) == false) throw new UserFriendlyException($"智能体 {m.AppName ?? m.AppId.ToString()} 不存在或不可用");
            }

            TAIGroupChats add;
            if (par.Id > 0)
            {
                add = await aIGroupChatsRp.Query(isTenant: true, isDataPer: true).Include(t => t.Members)
                    .FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Id == par.Id)
                    ?? throw new UserFriendlyException("群聊不存在或已删除");
                add.UpdateTime = DateTime.Now;
                add.UpdateUserId = CurrentUser.UserId;
            }
            else
            {
                add = new TAIGroupChats
                {
                    Id = SnowflakeIdService.GetNextId(),
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    CreateUserId = CurrentUser.UserId,
                    TenantId = CurrentUser.TenantId,
                };
                aIGroupChatsRp.Add(add);
            }
            add.Name = par.Name;
            add.Describe = par.Describe;
            add.Icon = par.Icon;
            add.MaxRounds = Math.Clamp(par.MaxRounds <= 0 ? 1 : par.MaxRounds, 1, 20);
            // 系统预置标记仅允许由平台侧维护（接口不回传则保持原值，新增默认 false）
            if (par.Id <= 0) add.IsSystem = false;

            // 编辑：软删全部旧成员后按提交清单重建，保证成员与顺序和前端所见一致
            if (par.Id > 0)
            {
                foreach (var old in add.Members.Where(t => t.IsDelete == false))
                {
                    old.IsDelete = true;
                    old.DeleteTime = DateTime.Now;
                }
            }
            foreach (var m in par.Members)
            {
                aIGroupChatMembersRp.Add(new TAIGroupChatMembers
                {
                    Id = SnowflakeIdService.GetNextId(),
                    GroupChatId = add.Id,
                    AppId = m.AppId,
                    Priority = m.Priority,
                    IsTerminator = m.IsTerminator,
                    RolePrompt = m.RolePrompt,
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    CreateUserId = CurrentUser.UserId,
                    TenantId = CurrentUser.TenantId,
                });
            }
            await aIGroupChatsRp.SaveChangesAsync();
            await aIGroupChatsBindIdService.BatchAddIds(add.Id.ToString(), par.BindIds ?? new List<string>());
            return true;
        }

        /// <summary>
        /// 删除群聊：系统预置群聊不可删除；已有会话引用不级联处理（会话保留，后续发言时提示群聊已删除）
        /// </summary>
        public async Task<bool> Delete(long id)
        {
            var item = await aIGroupChatsRp.Query(isTenant: true, isDataPer: true)
                .Include(t => t.Members)
                .FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Id == id);
            if (item == default) throw new UserFriendlyException("数据不存在或已删除");
            if (item.IsSystem) throw new UserFriendlyException("系统预置群聊不可删除");
            item.IsDelete = true;
            item.DeleteTime = DateTime.Now;
            item.DeleteUserId = CurrentUser.UserId;
            foreach (var m in item.Members.Where(t => t.IsDelete == false))
            {
                m.IsDelete = true;
                m.DeleteTime = DateTime.Now;
            }
            await aIGroupChatsRp.SaveChangesAsync();
            return true;
        }

        /// <summary>
        /// 创建群聊会话：TAIChats 挂 GroupChatId（AppId=null 表示非单智能体会话），落欢迎语
        /// </summary>
        public async Task<AIChatsDto> AddChat(long groupChatId)
        {
            var groupChat = await aIGroupChatsRp.Query(isTenant: true, isDataPer: false)
                .Include(t => t.Members).ThenInclude(m => m.App)
                .FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Id == groupChatId);
            if (groupChat == default) throw new UserFriendlyException("群聊不存在或已删除");
            if (!CurrentUser.IsSuperAdmin)
            {
                var groupChatIds = await GetMyGroupChatIdsAsync();
                if (!groupChatIds.Contains(groupChat.Id)) throw new UserFriendlyException("该群聊未授权给当前用户使用");
            }
            var members = groupChat.Members?.Where(t => t.IsDelete == false).OrderBy(t => t.Priority).ThenBy(t => t.Id).ToList() ?? new List<TAIGroupChatMembers>();
            if (members.Count == 0) throw new UserFriendlyException("该群聊没有可用成员，请先配置群聊成员");

            var add = new TAIChats
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                UpdateTime = DateTime.Now,
                CreateUserId = CurrentUser.UserId,
                TenantId = CurrentUser.TenantId,
                UserId = CurrentUser.UserId,
                AppId = null,
                GroupChatId = groupChat.Id,
                Name = groupChat.Name,
                IsHidden = false,
            };
            aIChatsRp.Add(add);
            await aIChatsRp.SaveChangesAsync();

            var memberNames = string.Join("、", members.Select(m => m.App?.Name ?? ("#" + m.AppId)));
            var welcome = new TAIChatHistorys
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = CurrentUser.UserId,
                TenantId = CurrentUser.TenantId,
                IsSend = false,
                AIChatsId = add.Id,
                Content = $"群聊已就绪：{memberNames} 将协作回答你的问题，请开始提问..."
            };
            aIChatHistorysRp.Add(welcome);
            await aIChatHistorysRp.SaveChangesAsync();
            return add.MapTo<AIChatsDto>();
        }

        /// <summary>
        /// 成员 DTO 组装：按优先级升序、补 AppName/AppIcon（智能体名做兜底展示）
        /// </summary>
        private List<AIGroupChatMembersDto>? BuildMembersDtos(TAIGroupChats? entity)
        {
            if (entity?.Members == null) return null;
            return entity.Members.Where(t => t.IsDelete == false)
                .OrderBy(t => t.Priority).ThenBy(t => t.Id)
                .MapToList<TAIGroupChatMembers, AIGroupChatMembersDto>()
                .Select(t =>
                {
                    t.AppName = entity.Members.FirstOrDefault(m => m.Id == t.Id)?.App?.Name ?? ("#" + t.AppId);
                    t.AppIcon = entity.Members.FirstOrDefault(m => m.Id == t.Id)?.App?.Icon;
                    return t;
                })
                .ToList();
        }

        #endregion

        #region 群聊执行引擎

        /// <summary>提问落库时的默认失败原因：本轮收尾若仍是这个值，说明没有成员产出有效回复</summary>
        private const string SendInterruptedReason = "群聊未产出有效回复，可点击重试";

        /// <summary>
        /// 群聊消息存储序列化选项：与 KevinChatMessageStore 入库口径一致（不转义中文），保证共享历史可被正常反序列化
        /// </summary>
        private static readonly JsonSerializerOptions GroupStoreJsonOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = false,
        };

        /// <summary>
        /// 群聊流式事件序列化选项：long（群聊Id、智能体Id 等雪花Id）输出为字符串，避免浏览器 Number 精度丢失
        /// </summary>
        private static readonly JsonSerializerOptions GroupEventJsonOptions = CreateGroupEventJsonOptions();

        private static JsonSerializerOptions CreateGroupEventJsonOptions()
        {
            var options = new JsonSerializerOptions
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            };
            options.Converters.Add(new Common.Json.LongConverter());
            return options;
        }

        /// <summary>
        /// 群聊执行引擎：装配群聊与成员 → 提问落库并写入共享历史 → 优先级+终结者协调循环 → 收尾
        /// </summary>
        public async Task<AIChatHistorysDto> SendToGroupAsync(AIChatHistorysDto par, Func<string, IChatStreamOutput> outputFactory, CancellationToken cancellationToken)
        {
            #region 会话与群聊装配
            var chat = await aIChatsRp.Query(isTenant: true, isDataPer: false)
                .FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Id == par.AIChatsId && t.GroupChatId != null, cancellationToken);
            if (chat == default) throw new UserFriendlyException("群聊会话不存在或已删除");
            if (chat.UserId != CurrentUser.UserId) throw new UserFriendlyException("无权使用该会话");
            var groupChat = await aIGroupChatsRp.Query(isTenant: true, isDataPer: false)
                .Include(t => t.Members).ThenInclude(m => m.App)
                .FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.Id == chat.GroupChatId, cancellationToken);
            if (groupChat == default) throw new UserFriendlyException("群聊不存在或已删除，请新建群聊会话");
            if (!CurrentUser.IsSuperAdmin)
            {
                var groupChatIds = await GetMyGroupChatIdsAsync();
                if (!groupChatIds.Contains(groupChat.Id)) throw new UserFriendlyException("该群聊未授权给当前用户使用");
            }
            var members = groupChat.Members?.Where(t => t.IsDelete == false).OrderBy(t => t.Priority).ThenBy(t => t.Id).ToList() ?? new List<TAIGroupChatMembers>();
            if (members.Count == 0) throw new UserFriendlyException("该群聊没有可用成员，请先配置群聊成员");
            #endregion

            #region 重试废弃（与单聊同口径：废弃上次失败提问及其后回复）
            var retryCount = 0;
            if (par.RetryOfId != default)
            {
                var oldAsk = await aIChatHistorysRp.Query(isTenant: true, isDataPer: false).FirstOrDefaultAsync(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId
                    && t.AIChatsId == par.AIChatsId && t.Id == par.RetryOfId && t.IsSend == true, cancellationToken);
                if (oldAsk != default)
                {
                    var oldAnswers = await aIChatHistorysRp.Query(isTenant: true, isDataPer: false).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId
                            && t.AIChatsId == par.AIChatsId && t.IsSend == false && t.CreateTime >= oldAsk.CreateTime).ToListAsync(cancellationToken);
                    oldAsk.IsDelete = true;
                    oldAsk.DeleteTime = DateTime.Now;
                    foreach (var oldAnswer in oldAnswers)
                    {
                        oldAnswer.IsDelete = true;
                        oldAnswer.DeleteTime = DateTime.Now;
                    }
                    retryCount = oldAsk.RetryCount + 1;
                    await aIChatHistorysRp.SaveChangesAsync(cancellationToken);
                }
            }
            #endregion

            // 提问长度守卫（与单聊同上限）
            var askLength = par.Content?.Length ?? 0;
            if (askLength > CharLimits.AskContent)
            {
                throw new UserFriendlyException($"单条消息内容过长（{askLength} 字符，上限 {CharLimits.AskContent} 字符），请精简或分批发送。");
            }
            if (string.IsNullOrWhiteSpace(par.Content)) throw new UserFriendlyException("请输入要咨询的内容后再发送。");

            // 提问落库（失败态先行，收尾改回）
            var count = await aIChatHistorysRp.Query(isTenant: true, isDataPer: false).Where(t => t.IsDelete == false && t.AIChatsId == par.AIChatsId).CountAsync(cancellationToken);
            var add = par.MapTo<TAIChatHistorys>();
            add.Id = par.Id == default ? SnowflakeIdService.GetNextId() : par.Id;
            add.IsDelete = false;
            add.CreateTime = DateTime.Now;
            add.CreateUserId = CurrentUser.UserId;
            add.TenantId = CurrentUser.TenantId;
            add.IsSend = true;
            add.RetryCount = retryCount;
            add.SendStatus = retryCount > 0 ? AIChatHistorysSendStatusEnums.Retrying : AIChatHistorysSendStatusEnums.Fail;
            add.FailReason = SendInterruptedReason;
            aIChatHistorysRp.Add(add);
            await aIChatHistorysRp.SaveChangesAsync(cancellationToken);

            // 输出通道与"群聊开始"广播（成员名单：前端据此渲染参与成员与发言顺序）
            var output = outputFactory(add.Id.ToString());
            await WriteGroupEventAsync(output, "start", new Dictionary<string, object?>
            {
                ["groupChatId"] = groupChat.Id,
                ["groupChatName"] = groupChat.Name,
                ["maxRounds"] = Math.Max(1, groupChat.MaxRounds),
                ["members"] = members.Select(m => (object)new Dictionary<string, object?>
                {
                    ["appId"] = m.AppId,
                    ["appName"] = m.App?.Name ?? ("#" + m.AppId),
                    ["priority"] = m.Priority,
                    ["isTerminator"] = m.IsTerminator,
                }).ToList(),
            });

            // 附件解析（与单聊共用 IModalityContentBuilder）：文档解析文本拼进共享历史，让每位成员都能看到文件内容；
            // 图片/音频等媒体附件写文件名与地址提示（成员可经远程文件解析工具自行读取）
            var userFileText = await BuildGroupFileContextAsync(par, cancellationToken);

            // 用户提问写入群聊共享历史（AuthorName="用户"，后续成员经历史提供器读出）
            try
            {
                await AppendToGroupHistoryAsync(par.AIChatsId, new ChatMessage(ChatRole.User, (par.Content ?? "") + userFileText) { AuthorName = "用户" }, add.Id, cancellationToken);
            }
            catch (Exception ex)
            {
                // 共享历史写入失败会让成员看不到本轮提问，直接终止并保留失败提问记录
                LogHelper.logger.Error("群聊用户提问写入共享历史失败:", ex);
                throw new UserFriendlyException("群聊共享上下文写入失败，请稍后重试");
            }

            #region 协调循环（优先级 + 终结者）
            var speakers = members.Where(t => t.IsTerminator == false).ToList();
            var terminator = members.FirstOrDefault(t => t.IsTerminator);
            // 全部成员都标了终结者等异常配置下兜底：取优先级最高的成员作唯一发言者
            if (speakers.Count == 0)
            {
                speakers = new List<TAIGroupChatMembers> { terminator ?? members[0] };
                terminator = null;
            }
            var maxRounds = Math.Max(1, groupChat.MaxRounds);
            // 成员名单与职责清单：注入每位成员发言与终结者门控/总结提示词，让成员互相知道存在与分工
            var memberProfile = BuildGroupProfileText(members, terminator);
            TAIChatHistorys? lastReply = null;
            var anySuccess = false;
            try
            {
                if (par.AtAppId.HasValue && par.AtAppId.Value > 0)
                {
                    // @点名直答：用户指定某成员继续回复，跳过主持人开场规划与总结，只让被点名成员发言一次
                    var direct = members.FirstOrDefault(t => t.AppId == par.AtAppId.Value);
                    if (direct == default) throw new UserFriendlyException("被@的成员不在该群聊中，请重新选择");
                    await SaveGateLogAsync(chat.Id, 0, "DIRECT", direct.AppId, direct.App?.Name ?? ("#" + direct.AppId),
                        $"用户@点名{direct.App?.Name ?? ("#" + direct.AppId)}直接回复（跳过主持人规划与总结）", cancellationToken);
                    var reply = await SpeakMemberScopedAsync(direct, 1, 1, false, chat, par, userFileText, memberProfile, "", output, cancellationToken);
                    if (reply != default)
                    {
                        lastReply = reply;
                        if (reply.SendStatus == AIChatHistorysSendStatusEnums.Success) anySuccess = true;
                    }
                }
                else
                {
                // 主持人开场规划发言：先说清任务分工（谁负责干什么、依赖关系），并判断点名单人直答（solo）/并行协作（parallel，可指定参与子集）/串行兜底（serial）
                var mode = "parallel";
                var hostPlan = "";
                var soloSpeakers = new List<TAIGroupChatMembers>();
                var planParticipants = new List<TAIGroupChatMembers>();
                var orderSteps = new List<List<TAIGroupChatMembers>>();
                TAIGroupChatMembers? summarizer = null;
                if (terminator != default)
                {
                    (mode, soloSpeakers, planParticipants, hostPlan, orderSteps, summarizer) = await AskOpeningPlanAsync(terminator, speakers, chat, par, memberProfile, cancellationToken);
                    // 开场模式决策落库：持久化主持人判定（solo/parallel/serial、参与成员子集、依赖接力顺序与总结人），前端回看协调轨迹不依赖实时事件流
                    var planSummary = mode == "solo"
                        ? "主持人判定点名单人直答：" + string.Join("、", soloSpeakers.Select(s => s.App?.Name ?? ("#" + s.AppId)))
                        : (mode == "serial"
                            ? "主持人规划两次输出均非法，回退按优先级串行"
                            : (orderSteps.Count > 0
                                ? "主持人判定存在依赖，按阶段串行接力：" + string.Join(" → ", orderSteps.Select(g => string.Join("+", g.Select(s => s.App?.Name ?? ("#" + s.AppId)))))
                                : (planParticipants.Count > 0 ? "主持人选定部分成员协作：" + string.Join("、", planParticipants.Select(s => s.App?.Name ?? ("#" + s.AppId))) : "主持人判定全员并行执行")));
                    if (summarizer != default)
                    {
                        planSummary += $"；总结由【{summarizer.App?.Name ?? ("#" + summarizer.AppId)}】负责";
                    }
                    await SaveGateLogAsync(chat.Id, 0, "PLAN:" + mode, null, null, planSummary, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(hostPlan))
                    {
                        var planReply = await SpeakPlanAsync(terminator, chat, hostPlan, output, cancellationToken);
                        if (planReply != default)
                        {
                            lastReply = planReply;
                            anySuccess = true;
                        }
                    }
                }
                if (mode == "solo" && soloSpeakers.Count > 0)
                {
                    // 点名直答：只让被点名成员各发言一次，无门控、无总结
                    for (int i = 0; i < soloSpeakers.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var reply = await SpeakMemberScopedAsync(soloSpeakers[i], i + 1, 1, false, chat, par, userFileText, memberProfile, hostPlan, output, cancellationToken);
                        if (reply != default)
                        {
                            lastReply = reply;
                            if (reply.SendStatus == AIChatHistorysSendStatusEnums.Success) anySuccess = true;
                        }
                    }
                }
                else if (mode == "serial")
                {
                    // 串行兜底（主持人规划 JSON 两次解析失败）：按配置优先级逐个发言，每位完成后广播交付给下一位，全部说完后总结
                    var ordered = speakers.OrderBy(s => s.Priority).ToList();
                    for (int i = 0; i < ordered.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var reply = await SpeakMemberScopedAsync(ordered[i], 1, 1, false, chat, par, userFileText, memberProfile, hostPlan, output, cancellationToken);
                        if (reply != default)
                        {
                            lastReply = reply;
                            if (reply.SendStatus == AIChatHistorysSendStatusEnums.Success) anySuccess = true;
                        }
                        // 交接广播：完成即告知全群交付给下一位
                        if (i + 1 < ordered.Count)
                        {
                            await BroadcastHandoffAsync(chat.Id, i + 1, new List<TAIGroupChatMembers> { ordered[i] }, new List<TAIGroupChatMembers> { ordered[i + 1] }, output, cancellationToken);
                        }
                    }
                }
                else if (orderSteps.Count > 0)
                {
                    // 依赖串行接力：按主持人给定的阶段顺序执行，同阶段成员并行开工，阶段间串行（等上游全部完成交付后下游才开工）
                    for (int gi = 0; gi < orderSteps.Count; gi++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var group = orderSteps[gi];
                        var tasks = group.Select(s => SpeakMemberScopedAsync(s, gi + 1, orderSteps.Count, false, chat, par, userFileText, memberProfile, hostPlan, output, cancellationToken)).ToArray();
                        await Task.WhenAll(tasks);
                        foreach (var t in tasks)
                        {
                            var reply = t.Result;
                            if (reply != default)
                            {
                                lastReply = reply;
                                if (reply.SendStatus == AIChatHistorysSendStatusEnums.Success) anySuccess = true;
                            }
                        }
                        // 本阶段完成：若还有下一阶段，广播交付（上游完成交给下游），全群可见
                        if (gi + 1 < orderSteps.Count)
                        {
                            await BroadcastHandoffAsync(chat.Id, gi + 1, group, orderSteps[gi + 1], output, cancellationToken);
                        }
                    }
                }
                else
                {
                    // 并行协作：主持人可选定参与子集（planParticipants 非空时其余成员不发言），成员拿到主持人规划同步开工
                    // （各子作用域独立上下文互不干扰），依赖等待由主持人接力点名实现
                    var participants = planParticipants.Count > 0 ? planParticipants : speakers;
                    var tasks = participants.Select(s => SpeakMemberScopedAsync(s, 1, maxRounds, false, chat, par, userFileText, memberProfile, hostPlan, output, cancellationToken)).ToArray();
                    await Task.WhenAll(tasks);
                    foreach (var t in tasks)
                    {
                        var reply = t.Result;
                        if (reply != default)
                        {
                            lastReply = reply;
                            if (reply.SendStatus == AIChatHistorysSendStatusEnums.Success) anySuccess = true;
                        }
                    }
                    // 依赖接力：主持人判断是否有成员需要基于他人已完成结果继续工作（必须点名，否则直接收尾）；点名范围限定本轮参与成员
                    if (terminator != default)
                    {
                        for (int round = 2; round <= maxRounds; round++)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            var (finalize, nextNominated) = await AskTerminatorGateAsync(terminator, round, maxRounds, participants, chat, par, memberProfile, hostPlan, output, cancellationToken, summarizer?.App?.Name);
                            if (finalize || nextNominated == default) break;
                            var reply = await SpeakMemberScopedAsync(nextNominated, round, maxRounds, false, chat, par, userFileText, memberProfile, hostPlan, output, cancellationToken);
                            if (reply != default)
                            {
                                lastReply = reply;
                                if (reply.SendStatus == AIChatHistorysSendStatusEnums.Success) anySuccess = true;
                            }
                        }
                    }
                }
                // 总结人自由：主持人可指派任意成员总结（开场规划指定），未指定则由主持人自己总结；
                // 点名直答（solo）场景只有明确指定总结人才收尾总结
                var finalSummarizer = summarizer ?? terminator;
                if (finalSummarizer != default && (mode != "solo" || summarizer != default))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var reply = await SpeakMemberScopedAsync(finalSummarizer, maxRounds + 1, maxRounds, true, chat, par, userFileText, memberProfile, hostPlan, output, cancellationToken);
                    if (reply != default)
                    {
                        lastReply = reply;
                        if (reply.SendStatus == AIChatHistorysSendStatusEnums.Success) anySuccess = true;
                    }
                }
                }
            }
            catch (OperationCanceledException)
            {
                // 客户端中止：提问按失败收尾（固定不带请求 token，避免写入时被置位的 token 直接抛回）
                add.SendStatus = AIChatHistorysSendStatusEnums.Fail;
                add.FailReason = "发送已中止（客户端取消或请求超时）";
                await aIChatHistorysRp.SaveChangesAsync(CancellationToken.None);
                return add.MapTo<AIChatHistorysDto>();
            }
            #endregion

            // 收尾：提问状态定稿 + 会话摘要更新
            add.SendStatus = anySuccess ? AIChatHistorysSendStatusEnums.Success : AIChatHistorysSendStatusEnums.Fail;
            if (!anySuccess) add.FailReason = SendInterruptedReason;
            await aIChatHistorysRp.SaveChangesAsync(cancellationToken);
            await aIChatsService.UpdateNameAndMsg(chat.Id, count <= 1 ? (par.Content ?? "") : "", lastReply?.Content ?? "");

            var result = (lastReply ?? add).MapTo<AIChatHistorysDto>();
            return result;
        }

        /// <summary>
        /// 群聊协调流转轨迹：读会话全部落库决策（主持人规划/门控/@点名/阶段交接），按发生时间升序返回，
        /// 前端历史回看据此插入提示条，刷新后与流式展示一致
        /// </summary>
        public async Task<List<dtoAIGroupChatGateLog>> GetGateLogsAsync(long aiChatsId)
        {
            var logs = await aIGroupChatGateLogRp.Query(isTenant: true, isDataPer: false)
                .Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId && t.AIChatsId == aiChatsId)
                .OrderBy(t => t.CreateTime).ThenBy(t => t.Id)
                .ToListAsync();
            return logs.Select(t => new dtoAIGroupChatGateLog
            {
                Id = t.Id,
                AIChatsId = t.AIChatsId,
                Round = t.Round,
                Decision = t.Decision,
                NominatedAppId = t.NominatedAppId,
                NominatedName = t.NominatedName,
                Summary = t.Summary,
                CreateTime = t.CreateTime,
            }).ToList();
        }

        /// <summary>
        /// 解析用户上传附件（与单聊共用 IModalityContentBuilder）：文档解析文本直接拼进共享历史，
        /// 图片/音频等媒体附件写文件名与地址提示（共享历史纯文本传递，媒体二进制不进成员上下文，
        /// 成员可经远程文件解析工具自行读取）；返回以 UploadedFileContextHeader 开头的文本段，
        /// 该前缀同时让 KevinChatMessageStore 的 Token 裁剪把这条提问识别为文件消息优先保护。
        /// </summary>
        private async Task<string> BuildGroupFileContextAsync(AIChatHistorysDto par, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(par.ContentFileUrls)) return "";
            var fileUrls = par.ContentFileUrls.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var fileNames = !string.IsNullOrWhiteSpace(par.FileNames)
                ? par.FileNames.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : new string[fileUrls.Length];

            var tasks = new List<Task<ModalityContentResult>>(fileUrls.Length);
            for (int i = 0; i < fileUrls.Length; i++)
            {
                var url = fileUrls[i].Trim();
                var name = i < fileNames.Length ? fileNames[i].Trim() : null;
                tasks.Add(_modalityContentBuilder.BuildAsync(url, string.IsNullOrWhiteSpace(name) ? null : name, ct));
            }
            var results = await Task.WhenAll(tasks);

            var sb = new StringBuilder();
            sb.Append("\n" + SystemPrompt.UploadedFileContextHeader);
            for (int i = 0; i < results.Length; i++)
            {
                var r = results[i];
                var originalUrl = fileUrls[i].Trim();
                var originalName = i < fileNames.Length && !string.IsNullOrWhiteSpace(fileNames[i])
                    ? fileNames[i].Trim()
                    : r.FileName;
                if (!string.IsNullOrEmpty(r.Error))
                {
                    sb.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】\n({r.Error})");
                }
                else if (r.Kind == ModalityKind.Image || r.Kind == ModalityKind.Audio)
                {
                    sb.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】\n({(r.Kind == ModalityKind.Image ? "图片" : "音频")}附件，如需要请用远程文件解析工具读取该地址)");
                }
                else if (!string.IsNullOrEmpty(r.ExtractedText))
                {
                    sb.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】\n文件内容如下：");
                    sb.AppendLine(r.ExtractedText);
                }
                else
                {
                    sb.AppendLine($"\n文件名：【{originalName}】\n文件地址：【{originalUrl}】");
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// 并行发言包装：每个成员在独立 DI 作用域执行，仓储/Db 上下文/共享信息互不串扰，模型流式推理天然并发
        /// </summary>
        private async Task<TAIChatHistorys?> SpeakMemberScopedAsync(TAIGroupChatMembers member, int round, int maxRounds, bool isFinal, TAIChats chat, AIChatHistorysDto par, string userFileText, string memberProfile, string hostPlan, IChatStreamOutput output, CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<AIGroupChatsService>();
            return await svc.SpeakMemberAsync(member, round, maxRounds, isFinal, chat, par, userFileText, memberProfile, hostPlan, output, ct);
        }

        /// <summary>
        /// 协调决策落库（开场模式判断/门控决策）：持久化供前端回看协调轨迹；落库失败只记日志不阻断群聊流程
        /// </summary>
        private async Task SaveGateLogAsync(long chatId, int round, string decision, long? nominatedAppId, string? nominatedName, string? summary, CancellationToken ct)
        {
            try
            {
                aIGroupChatGateLogRp.Add(new TAIGroupChatGateLog
                {
                    Id = SnowflakeIdService.GetNextId(),
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    CreateUserId = CurrentUser.UserId,
                    TenantId = CurrentUser.TenantId,
                    AIChatsId = chatId,
                    Round = round,
                    Decision = decision,
                    NominatedAppId = nominatedAppId,
                    NominatedName = nominatedName,
                    Summary = summary,
                });
                await aIGroupChatGateLogRp.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                LogHelper.logger.Error("群聊协调决策落库失败:", ex);
            }
        }

        /// <summary>
        /// 依赖交接广播：上游成员全部完成后告知全群“已完成，交付给 @下一位”，并落库 HANDOFF 决策；
        /// 下游成员开工时经共享历史已能看到上游完整发言。失败只记日志不阻断群聊流程
        /// </summary>
        private async Task BroadcastHandoffAsync(long chatId, int round, List<TAIGroupChatMembers> doneGroup, List<TAIGroupChatMembers> nextGroup, IChatStreamOutput output, CancellationToken ct)
        {
            var fromNames = string.Join("、", doneGroup.Select(s => s.App?.Name ?? ("#" + s.AppId)));
            var toNames = string.Join("、", nextGroup.Select(s => s.App?.Name ?? ("#" + s.AppId)));
            var summary = $"【{fromNames}】已完成，交付给 @{toNames}";
            await SaveGateLogAsync(chatId, round, "HANDOFF",
                nextGroup.Count == 1 ? nextGroup[0].AppId : null,
                toNames,
                summary,
                ct);
            await WriteGroupEventAsync(output, "handoff", new Dictionary<string, object?>
            {
                ["round"] = round,
                ["fromNames"] = fromNames,
                ["toNames"] = toNames,
            });
        }

        /// <summary>
        /// 主持人开场规划发言：规划文本直接落库并广播（不经模型推理），同时写回共享历史让并行成员开工前读到分工
        /// </summary>
        private async Task<TAIChatHistorys?> SpeakPlanAsync(TAIGroupChatMembers terminator, TAIChats chat, string planText, IChatStreamOutput output, CancellationToken ct)
        {
            var authorName = terminator.App?.Name ?? ("#" + terminator.AppId);
            await WriteGroupEventAsync(output, "turn_start", new Dictionary<string, object?>
            {
                ["authorAppId"] = terminator.AppId,
                ["authorName"] = authorName,
                ["round"] = 0,
                ["priority"] = terminator.Priority,
                ["isFinal"] = false,
            });
            var content = CharLimits.ShrinkForDb(planText, CharLimits.AnswerContent);
            var reply = new TAIChatHistorys
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = CurrentUser.UserId,
                TenantId = CurrentUser.TenantId,
                IsSend = false,
                AIChatsId = chat.Id,
                AuthorAppId = terminator.AppId,
                AuthorName = authorName,
                Content = content,
                SendStatus = AIChatHistorysSendStatusEnums.Success,
                DurationSeconds = 0,
                Round = 0,
            };
            aIChatHistorysRp.Add(reply);
            await aIChatHistorysRp.SaveChangesAsync(ct);
            await AppendToGroupHistoryAsync(chat.Id, new ChatMessage(ChatRole.Assistant, content) { AuthorName = authorName }, reply.Id, ct);
            await WriteGroupEventAsync(output, "chunk", new Dictionary<string, object?> { ["authorAppId"] = terminator.AppId, ["delta"] = content });
            await WriteGroupEventAsync(output, "turn_end", new Dictionary<string, object?>
            {
                ["authorAppId"] = terminator.AppId,
                ["authorName"] = authorName,
                ["content"] = content,
                ["dbId"] = reply.Id.ToString(),
                ["isSuccess"] = true,
                ["round"] = 0,
                ["durationSeconds"] = 0,
            });
            return reply;
        }

        /// <summary>
        /// 单个成员的一次发言：构建该智能体的系统提示词与能力集 → 流式调用 → 文本写回共享历史 → 落库发言记录。
        /// <para>成员级异常不中断整个群聊：发言失败按失败记录落库并广播，协调循环继续下一位。</para>
        /// </summary>
        private async Task<TAIChatHistorys?> SpeakMemberAsync(TAIGroupChatMembers member, int round, int maxRounds, bool isFinal, TAIChats chat, AIChatHistorysDto par, string userFileText, string memberProfile, string hostPlan, IChatStreamOutput output, CancellationToken ct)
        {
            AIAppsDto aiapp;
            try
            {
                aiapp = await aIAppsService.GetDetails(member.AppId);
            }
            catch (Exception ex)
            {
                await WriteGroupEventAsync(output, "turn_end", new Dictionary<string, object?>
                {
                    ["authorAppId"] = member.AppId,
                    ["authorName"] = "#" + member.AppId,
                    ["content"] = $"成员智能体加载失败：{ex.Message}",
                    ["isSuccess"] = false,
                    ["round"] = round,
                });
                return null;
            }
            var authorName = aiapp.Name ?? ("#" + member.AppId);

            await WriteGroupEventAsync(output, "turn_start", new Dictionary<string, object?>
            {
                ["authorAppId"] = member.AppId,
                ["authorName"] = authorName,
                ["round"] = round,
                ["priority"] = member.Priority,
                ["isFinal"] = isFinal,
            });

            // 发言记录先行落库（失败态），流式过程只更新内存，收尾再改回
            var reply = new TAIChatHistorys
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = CurrentUser.UserId,
                TenantId = CurrentUser.TenantId,
                IsSend = false,
                AIChatsId = chat.Id,
                AuthorAppId = member.AppId,
                AuthorName = authorName,
                SendStatus = AIChatHistorysSendStatusEnums.Fail,
                FailReason = SendInterruptedReason,
                Round = round,
                IsGroupFinal = isFinal, // 总结发言硬标志：后端按此列精确取本轮总结内容
            };
            aIChatHistorysRp.Add(reply);
            await aIChatHistorysRp.SaveChangesAsync(ct);

            var sb = new StringBuilder();
            AISetting? aiSetting = default;
            string? toolsLogBuffer = null;
            string? reasoningLogBuffer = null;
            var turnStart = DateTime.UtcNow;
            try
            {
                // Auto 模式（全部模型 auto / 自选模型 auto:模型ID列表）解析：种子按“群聊会话 + 成员”固定，同一成员跨轮模型稳定（命中提示词缓存）
                if (AIAppsService.IsAutoChatModel(aiapp.ChatModelID))
                {
                    var allModels = await aIModelsService.GetNoPerALLList(1);
                    if (allModels.Count == 0) throw new UserFriendlyException("当前没有可用的聊天模型，请联系管理员配置模型。");
                    aiapp.ChatModelID = AIAppsService.ResolveAutoChatModelId(allModels, aiapp.ChatModelID, chat.Id.ToString() + "_gc_" + member.AppId.ToString());
                }
                var aIModels = await aIModelsService.GetDetails(aiapp.ChatModelID.ToTryInt64());
                var aIPrompts = await aIPromptsService.GetDetails(aiapp.AIPromptID);

                // 共享会话信息：工具（媒体解析等）复用本成员智能体的模型连接
                _aIShareInfoService.InitData(new AIShareInfoDto
                {
                    AIAppsId = aiapp.Id,
                    AIChatsId = chat.Id,
                    AIChatHistorysId = reply.Id,
                    UserId = CurrentUser.UserId,
                    UserName = CurrentUser.UserName,
                    TenantId = CurrentUser.TenantId,
                    AuthorizedDomains = aiapp.AuthorizedDomains,
                    ContentLengthLimit = aiapp.ContentLengthLimit,
                    IsSecurityIntercept = aiapp.IsSecurityIntercept,
                    ChatMessageLimit = aiapp.ChatMessageLimit,
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    EnableAudioInput = aIModels.AIModelType.HasFlag(AIModelType.AudioUnderstanding),
                });

                // 群聊协作提示词：通用规则 + 主持人任务规划（所有成员必须照此执行） + 该成员角色定位（RolePrompt）按角色动态生成
                var systemPrompt = await BuildGroupSystemPromptAsync(aiapp, aIPrompts, member, isFinal, round, maxRounds, memberProfile, hostPlan);
                // 关键：readOnlyHistory=true —— 成员发言由本引擎手动写回共享历史（带 AuthorName），框架不再自动写
                var chatAgOs = await aIAppsService.GetAppAIAgentOptions(aiapp, aIPrompts, systemPrompt, par, ct,
                    readOnlyHistory: true, userQuery: null, aIChatHistorysId: reply.Id);
                // 该成员已有待办快照：实时推送与落库的批次分配继承旧批次（同一成员多次发言不重开批次）
                var memberTodoSnapshot = (await _aIChatPlanService.GetTodoRowsAsync(chat.Id)).Where(t => t.AuthorAppId == member.AppId).ToList();
                aiSetting = new AISetting
                {
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    // 群聊统一流式：前端需要实时看到"谁在发言"
                    IsStreame = true,
                    IsHttpLog = aiapp.IsHttpLog,
                    MaxRetries = aiapp.MaxRetries,
                    NetworkTimeout = aiapp.NetworkTimeout,
                    IsAISkills = aiapp.IsSkill,
                    IsAITools = aiapp.IsAITools,
                    IsMcpTools = aiapp.IsMcp,
                    IsMemory = aiapp.IsMemory,
                    IsKnowledgeBase = aiapp.KmsId.HasValue && aiapp.KmsId.Value > 0,
                    StreameCallback = async (msg) =>
                    {
                        sb.Append(msg);
                        await WriteGroupEventAsync(output, "chunk", new Dictionary<string, object?>
                        {
                            ["authorAppId"] = member.AppId,
                            ["delta"] = msg,
                        });
                    },
                    ToolStreameCallback = async (msg) =>
                    {
                        // 工具调用日志：缓冲落库始终保存，按智能体开关决定是否实时推送（与单聊同口径）
                        var toolLog = CharLimits.Truncate(msg, aiapp.ContentLengthLimit);
                        toolsLogBuffer = CharLimits.AppendWithCap(toolsLogBuffer, toolLog, CharLimits.ToolsLog);
                        if (aiapp.IsToolLog)
                        {
                            await WriteGroupEventAsync(output, "chunk_tool", new Dictionary<string, object?>
                            {
                                ["authorAppId"] = member.AppId,
                                ["delta"] = toolLog,
                            });
                        }
                    },
                    ReasoningStreameCallback = async (msg) =>
                    {
                        // 思考过程：缓冲落库始终保存，按智能体开关决定是否实时推送
                        var reasoningLog = CharLimits.Truncate(msg, aiapp.ContentLengthLimit);
                        reasoningLogBuffer = CharLimits.AppendWithCap(reasoningLogBuffer, reasoningLog, CharLimits.ReasoningLog);
                        if (aiapp.IsThinkingLog)
                        {
                            await WriteGroupEventAsync(output, "chunk_reason", new Dictionary<string, object?>
                            {
                                ["authorAppId"] = member.AppId,
                                ["delta"] = reasoningLog,
                            });
                        }
                    },
                    // 待办实时推送：成员每完成一个 todos_* 工具调用即推送最新清单（带发言人标识），前端挂到对应成员气泡
                    PlanTodosStreameCallback = async (todos) =>
                    {
                        var assigned = AIChatPlanService.AssignTodoBatchIds(todos, memberTodoSnapshot);
                        await WriteGroupEventAsync(output, "plantodosmsg", new Dictionary<string, object?>
                        {
                            ["authorAppId"] = member.AppId,
                            ["authorName"] = authorName,
                            ["todos"] = assigned.Select(a => new
                            {
                                todoId = a.Item.Id,
                                title = a.Item.Title ?? "",
                                description = a.Item.Description,
                                isComplete = a.Item.IsComplete,
                                batchId = a.BatchId
                            }),
                        });
                    },
                };
                // 只传本轮用户提问（含附件解析文本）：完整共享历史由 ChatHistoryProvider（KevinChatMessageStore）按群聊会话读出；
                // withSession=true 让官方待办工具（TodoProvider）可用，轮末待办带出落库
                var (_, _, runTodos, runText, runToken) = await aIAgentService.CreateOpenAIAgentAndSendMSG(aiSetting, chatAgOs,
                    new List<ChatMessage> { new ChatMessage(ChatRole.User, (par.Content ?? "") + userFileText) }, null, null, true, ct);

                // 输出安全审查（与单聊同口径）
                var reslutAiCheck = await _aIInputOutputSafetyService.CheckAIOutput(runText);
                if (!reslutAiCheck.Item1)
                {
                    throw new UserFriendlyException($"AI输出内容非法：{reslutAiCheck.Item2?.SafetyMessage}");
                }

                reply.Content = CharLimits.ShrinkForDb(runText, CharLimits.AnswerContent);
                reply.ModelName = aiSetting.AIDefaultModel;
                if (runToken != default)
                {
                    reply.CachedInputTokenCount = runToken.CachedInputTokenCount;
                    reply.InputTokenCount = runToken.InputTokenCount;
                    reply.OutputTokenCount = runToken.OutputTokenCount;
                    reply.TotalTokenCount = runToken.TotalTokenCount;
                    reply.ReasoningTokenCount = runToken.ReasoningTokenCount;
                }
                var sendFail = aiSetting.LastError != default;
                reply.FailReason = sendFail ? $"发言失败：{aiSetting.LastError!.Message}" : null;
                reply.SendStatus = sendFail ? AIChatHistorysSendStatusEnums.Fail : AIChatHistorysSendStatusEnums.Success;
                if (!sendFail)
                {
                    // 发言写回共享历史（带发言人名称）：后续成员经历史提供器看到本轮完整发言
                    await AppendToGroupHistoryAsync(chat.Id, new ChatMessage(ChatRole.Assistant, reply.Content) { AuthorName = authorName }, reply.Id, ct);
                    // Token 额度领域事件：与单聊同路径记录用量；发言记录先行落库，收尾时为 Modified 状态，
                    // 领域事件总线按实体状态分派事件，需用 Modified 才能被发布
                    if ((reply.InputTokenCount ?? 0) + (reply.OutputTokenCount ?? 0) > 0)
                    {
                        reply.AddDomainEvent(new TAIChatHistorysCreatedEvent(reply), EventBusEnums.Modified);
                    }
                    // 成员待办落库：按会话+发言人覆盖（一次性会话不落主表 Session），失败只记日志不影响发言
                    try
                    {
                        await _aIChatPlanService.SaveMemberTodosAsync(chat.Id, member.AppId, runTodos ?? []);
                    }
                    catch (Exception ex)
                    {
                        LogHelper.logger.Error("群聊成员待办落库失败:", ex);
                    }
                }
                reply.DurationSeconds = Math.Round((DateTime.UtcNow - turnStart).TotalSeconds, 1);
            }
            catch (OperationCanceledException)
            {
                reply.FailReason = "已中止";
                if (sb.Length > 0) reply.Content = CharLimits.ShrinkForDb(sb.ToString(), CharLimits.AnswerContent);
                reply.DurationSeconds = Math.Round((DateTime.UtcNow - turnStart).TotalSeconds, 1);
                await aIChatHistorysRp.SaveChangesAsync(CancellationToken.None);
                throw;
            }
            catch (Exception ex)
            {
                // 成员级异常不中断群聊：按失败发言落库并广播，下一位成员继续
                reply.FailReason = $"发言失败：{ex.GetType().Name}: {ex.InnerException?.Message ?? ex.Message}";
                if (sb.Length > 0) reply.Content = CharLimits.ShrinkForDb(sb.ToString(), CharLimits.AnswerContent);
                reply.DurationSeconds = Math.Round((DateTime.UtcNow - turnStart).TotalSeconds, 1);
                await aIChatHistorysRp.SaveChangesAsync(CancellationToken.None);
            }
            finally
            {
                // 正常路径下把成功/失败状态定稿（保存固定不带请求 token）
                await aIChatHistorysRp.SaveChangesAsync(CancellationToken.None);
            }

            // 工具调用/思考过程日志写绑定日志表：共享历史不能进成员上下文，历史回看从绑定日志还原面板
            await SaveGroupTurnLogsAsync(reply.Id, toolsLogBuffer, reasoningLogBuffer);

            // 发言完成广播：前端据此把流式气泡定稿
            await WriteGroupEventAsync(output, "turn_end", new Dictionary<string, object?>
            {
                ["authorAppId"] = member.AppId,
                ["authorName"] = authorName,
                ["content"] = reply.Content,
                ["dbId"] = reply.Id.ToString(),
                ["isSuccess"] = reply.SendStatus == AIChatHistorysSendStatusEnums.Success,
                ["round"] = round,
                ["durationSeconds"] = reply.DurationSeconds,
                ["cachedInputTokenCount"] = reply.CachedInputTokenCount ?? 0,
                ["inputTokenCount"] = reply.InputTokenCount ?? 0,
                ["outputTokenCount"] = reply.OutputTokenCount ?? 0,
                ["totalTokenCount"] = reply.TotalTokenCount ?? 0,
                ["reasoningTokenCount"] = reply.ReasoningTokenCount ?? 0,
            });
            return reply;
        }

        /// <summary>
        /// 终结者门控：每轮讨论结束后由终结者判断讨论是否已充分（FINALIZE / CONTINUE / CONTINUE:成员名），
        /// 充分则提前收尾进入总结；继续时可点名下一位优先发言成员（名称模糊匹配，匹配不到回退固定顺序）。
        /// 判断不落库、不进共享历史，仅广播 gate 事件供前端提示。门控调用失败一律按继续处理（不因判断失败中断群聊）。
        /// </summary>
        private async Task<(bool Finalize, TAIGroupChatMembers? Nominated)> AskTerminatorGateAsync(TAIGroupChatMembers terminator, int round, int maxRounds, List<TAIGroupChatMembers> members, TAIChats chat, AIChatHistorysDto par, string memberProfile, string hostPlan, IChatStreamOutput output, CancellationToken ct, string? summarizerName = null)
        {
            var sb = new StringBuilder();
            try
            {
                var aiapp = await aIAppsService.GetDetails(terminator.AppId);
                // Auto 模式（含自选模型范围）解析：独立种子（不与他人共用），同群聊门控跨轮模型稳定
                if (AIAppsService.IsAutoChatModel(aiapp.ChatModelID))
                {
                    var allModels = await aIModelsService.GetNoPerALLList(1);
                    if (allModels.Count == 0) return (false, null);
                    aiapp.ChatModelID = AIAppsService.ResolveAutoChatModelId(allModels, aiapp.ChatModelID, chat.Id.ToString() + "_gc_gate_" + terminator.AppId.ToString());
                }
                var aIModels = await aIModelsService.GetDetails(aiapp.ChatModelID.ToTryInt64());
                var aIPrompts = await aIPromptsService.GetDetails(aiapp.AIPromptID);

                _aIShareInfoService.InitData(new AIShareInfoDto
                {
                    AIAppsId = aiapp.Id,
                    AIChatsId = chat.Id,
                    UserId = CurrentUser.UserId,
                    UserName = CurrentUser.UserName,
                    TenantId = CurrentUser.TenantId,
                    AuthorizedDomains = aiapp.AuthorizedDomains,
                    ContentLengthLimit = aiapp.ContentLengthLimit,
                    IsSecurityIntercept = aiapp.IsSecurityIntercept,
                    ChatMessageLimit = aiapp.ChatMessageLimit,
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    EnableAudioInput = aIModels.AIModelType.HasFlag(AIModelType.AudioUnderstanding),
                });

                // 门控提示词：只要求输出单个词，解析稳定（前缀匹配容错模型多余输出）
                var gatePrompt = SystemPrompt.SystemPromptText;
                var userContextPrompt = await _userAIContextService.BuildUserContextPromptAsync(CurrentUser.UserId);
                if (!string.IsNullOrWhiteSpace(userContextPrompt)) gatePrompt += "\n" + userContextPrompt;
                gatePrompt += "\n 智能体提示词规则：\n" + aIPrompts.Prompt;
                gatePrompt += $@"

你是本群聊的主持人（终结者）。本群聊成员与职责分工：
{memberProfile}
你开场时已制定任务规划（所有成员按此执行）：
{hostPlan}
第 {round}/{maxRounds} 轮：全体成员已完成并行工作（或上一位接力成员已发言），你已看到全部发言。请结合任务规划判断是否还需要成员继续接力：
- 若某位成员需要基于其他成员已完成的结果才能继续工作（依赖等待），或某位成员的输出明显有误/不完整需要修正 → 只回复：CONTINUE:成员名（指定该成员继续发言，被点名者能看到此前所有人的完整发言）
- 否则（用户问题已得到回答，无需再接力）→ 只回复：FINALIZE
注意：不要因为轮次未满就强行接力；没有明确需要继续工作的成员就必须 FINALIZE，宁可提前收尾也不要空转。
你的回复必须且只能是 FINALIZE 或 CONTINUE:成员名 之一，不要输出任何其他内容。";

                // readOnlyHistory=true：只读共享历史，门控判断不写回；aIChatHistorysId 传 null 表示不落发言记录
                var chatAgOs = await aIAppsService.GetAppAIAgentOptions(aiapp, aIPrompts, gatePrompt, par, ct,
                    readOnlyHistory: true, userQuery: null, aIChatHistorysId: null);
                var aiSetting = new AISetting
                {
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    IsStreame = true,
                    IsHttpLog = aiapp.IsHttpLog,
                    MaxRetries = aiapp.MaxRetries,
                    NetworkTimeout = aiapp.NetworkTimeout,
                    // 门控只做判断，不挂载工具/技能/MCP，轻量快速
                    IsAISkills = false,
                    IsAITools = false,
                    IsMcpTools = false,
                    IsMemory = aiapp.IsMemory,
                    IsKnowledgeBase = aiapp.KmsId.HasValue && aiapp.KmsId.Value > 0,
                    StreameCallback = async (msg) => { sb.Append(msg); },
                };
                var (_, _, _, runText, _) = await aIAgentService.CreateOpenAIAgentAndSendMSG(aiSetting, chatAgOs,
                    new List<ChatMessage> { new ChatMessage(ChatRole.User, par.Content ?? "") }, null, null, false, ct);

                var decision = (runText ?? "").Trim();
                var finalize = decision.StartsWith("FINALIZE", StringComparison.OrdinalIgnoreCase);
                // 解析点名：CONTINUE:成员名，按名称包含匹配成员；匹配不到保持 null（回退固定顺序）
                TAIGroupChatMembers? nominated = null;
                if (!finalize && decision.Contains(':'))
                {
                    var name = decision.Substring(decision.IndexOf(':') + 1).Trim();
                    nominated = MatchMemberByName(members, name);
                }
                // 门控决策落库：持久化“讨论已充分/继续接力”判断（含总结人），前端回看协调轨迹不依赖实时事件流
                await SaveGateLogAsync(chat.Id, round,
                    finalize ? "FINALIZE" : "CONTINUE",
                    nominated == default ? null : nominated.AppId,
                    nominated == default ? null : nominated.App?.Name ?? ("#" + nominated.AppId),
                    finalize ? (string.IsNullOrWhiteSpace(summarizerName) ? "讨论已充分，主持人开始总结" : $"讨论已充分，由【{summarizerName}】进行总结") : (nominated == default ? "主持人判断：需要继续讨论" : $"主持人点名【{nominated.App?.Name ?? ("#" + nominated.AppId)}】优先发言"),
                    ct);
                await WriteGroupEventAsync(output, "gate", new Dictionary<string, object?>
                {
                    ["round"] = round,
                    ["finalize"] = finalize,
                    ["nominatedName"] = nominated == default ? null : nominated.App?.Name ?? ("#" + nominated.AppId),
                    ["summarizerName"] = finalize ? summarizerName : null,
                    ["summary"] = decision.Length > 200 ? decision.Substring(0, 200) : decision,
                });
                return (finalize, nominated);
            }
            catch (Exception ex)
            {
                // 门控判断失败不阻断群聊：按继续讨论处理
                LogHelper.logger.Error("群聊终结者门控判断失败:", ex);
                return (false, null);
            }
        }

        /// <summary>
        /// 组装群聊成员的系统提示词：基础提示词 + 用户 AI 上下文 + 智能体提示词 + 群聊协作规则 + 成员角色定位；
        /// 终结者收尾轮追加总结职责说明。
        /// </summary>
        private async Task<string> BuildGroupSystemPromptAsync(AIAppsDto aiapp, AIPromptsDto aIPrompts, TAIGroupChatMembers member, bool isFinal, int round, int maxRounds, string memberProfile, string hostPlan)
        {
            var prompt = SystemPrompt.SystemPromptText;
            var userContextPrompt = await _userAIContextService.BuildUserContextPromptAsync(CurrentUser.UserId);
            if (!string.IsNullOrWhiteSpace(userContextPrompt)) prompt += "\n" + userContextPrompt;
            prompt += "\n 智能体提示词规则：\n" + aIPrompts.Prompt;
            // 群聊协作规则：先亮明“你是谁”，再给出全员名单与职责与主持人任务规划，让成员知道彼此存在与分工、不得冒充他人身份、严格按规划执行
            var memberName = member.App?.Name ?? ("#" + member.AppId);
            var hostPlanRule = string.IsNullOrWhiteSpace(hostPlan) ? "" : $@"
主持人已制定本次任务规划，所有成员都必须知道并严格按此执行（只做规划中分配给你的部分，不要越界揽活）：
{hostPlan}";
            prompt += $@"

你是本群聊的成员【{memberName}】，正在多智能体群聊中协作回答用户问题（第 {round}/{maxRounds} 轮讨论）。群聊协作规则：
1. 群聊成员与职责分工如下（名单中的【{memberName}】就是你本人，你必须始终以【{memberName}】的身份发言，不得扮演或自称其他成员）：
{memberProfile}{hostPlanRule}
2. 你拥有此前所有成员（含你自己）的完整发言历史，请充分参考并借鉴其中有效的观点、数据与结论，迭代改进自己的回答；避免简单重复他人已讲过的内容。
3. 发言开头先简短点评你认为值得借鉴的前序观点（如有），再给出你自己的分析与补充。
4. 你的发言应推动最终答案逐步完善，把新信息、新角度或纠错留给下一位成员；需要其他成员接力时，直接点名该成员并明确要对方做什么（如“请【数据分析专家】验证该结论”），对方发言时能看到你的点名。
5. 保持专业、客观，尊重前序成员已有贡献，不要否定他人贡献本身。";
            if (isFinal)
            {
                prompt += $@"

现在由你进行本群聊的最终总结发言：请综合此前所有成员的发言，去重、纠错、补齐，给出完整、可靠的最终答案；可结合成员职责简要说明分工结果（如“任务规划：…；数据分析：…”）。若讨论因信息不足收尾，把成员们需要用户补充的信息整理成简洁清单，直接向用户提问结束。
要求：直接面向用户输出最终答案，不要再点评讨论过程，也不要引入群聊讨论中未出现过的新论据。";
            }
            if (!string.IsNullOrWhiteSpace(member.RolePrompt))
            {
                prompt += "\n 你在本次群聊中的角色定位：\n" + member.RolePrompt;
            }
            return prompt;
        }

        /// <summary>
        /// 开场规划：主持人读用户消息与成员名单，输出 JSON（mode：solo 点名直答 / parallel 协作；members 参与名单（solo 为点名名单、parallel 可指定参与子集，空=全员）；
        /// plan 规划发言文本；steps 依赖接力分组；summarizer 指定总结人，空=主持人自己总结）。
        /// JSON 由代码序列化的模板约束；解析失败重试一次，仍失败回退按优先级串行（serial）。规划不落库、不进共享历史，不因规划失败中断群聊。
        /// </summary>
        private async Task<(string Mode, List<TAIGroupChatMembers> SoloSpeakers, List<TAIGroupChatMembers> ParallelParticipants, string PlanText, List<List<TAIGroupChatMembers>> OrderSteps, TAIGroupChatMembers? Summarizer)> AskOpeningPlanAsync(TAIGroupChatMembers terminator, List<TAIGroupChatMembers> speakers, TAIChats chat, AIChatHistorysDto par, string memberProfile, CancellationToken ct)
        {
            var sb = new StringBuilder();
            try
            {
                var aiapp = await aIAppsService.GetDetails(terminator.AppId);
                // Auto 模式（含自选模型范围）解析：独立种子（不与他人共用），同群聊开场规划模型稳定
                if (AIAppsService.IsAutoChatModel(aiapp.ChatModelID))
                {
                    var allModels = await aIModelsService.GetNoPerALLList(1);
                    if (allModels.Count == 0) return ("serial", new List<TAIGroupChatMembers>(), new List<TAIGroupChatMembers>(), "", new List<List<TAIGroupChatMembers>>(), null);
                    aiapp.ChatModelID = AIAppsService.ResolveAutoChatModelId(allModels, aiapp.ChatModelID, chat.Id.ToString() + "_gc_plan_" + terminator.AppId.ToString());
                }
                var aIModels = await aIModelsService.GetDetails(aiapp.ChatModelID.ToTryInt64());
                var aIPrompts = await aIPromptsService.GetDetails(aiapp.AIPromptID);

                _aIShareInfoService.InitData(new AIShareInfoDto
                {
                    AIAppsId = aiapp.Id,
                    AIChatsId = chat.Id,
                    UserId = CurrentUser.UserId,
                    UserName = CurrentUser.UserName,
                    TenantId = CurrentUser.TenantId,
                    AuthorizedDomains = aiapp.AuthorizedDomains,
                    ContentLengthLimit = aiapp.ContentLengthLimit,
                    IsSecurityIntercept = aiapp.IsSecurityIntercept,
                    ChatMessageLimit = aiapp.ChatMessageLimit,
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    EnableAudioInput = aIModels.AIModelType.HasFlag(AIModelType.AudioUnderstanding),
                });

                var planPrompt = SystemPrompt.SystemPromptText;
                var userContextPrompt = await _userAIContextService.BuildUserContextPromptAsync(CurrentUser.UserId);
                if (!string.IsNullOrWhiteSpace(userContextPrompt)) planPrompt += "\n" + userContextPrompt;
                planPrompt += "\n 智能体提示词规则：\n" + aIPrompts.Prompt;
                // JSON 模板由代码序列化生成，保证模板本身永远合法
                var planTemplate = JsonSerializer.Serialize(new { mode = "parallel", members = new string[0], plan = "规划发言", steps = new string[0][] });
                planPrompt += $@"

你是本群聊的主持人（终结者）。本群聊成员与职责分工：
{memberProfile}
用户刚刚发来一条新消息：""{par.Content}""
请你先规划本次群聊协作，然后只输出一个 JSON 对象（不要输出其他任何文字、不要用 markdown 代码块包裹），JSON 必须严格符合以下模板：
{planTemplate}
字段说明：
- mode：若用户明确点名了某一位或某几位成员（按名字或职责）且该问题只需这些成员直接回答 → ""solo""；否则 → ""parallel""
- members：mode 为 ""solo"" 时填被点名成员的名字列表；mode 为 ""parallel"" 时填参与协作的成员名字列表（任务不需要全员参与时只填需要参与的成员子集，其余成员不发言；需要全员参与时填 []）。名字必须与成员名单完全一致（如 [""数据分析专家""]）
- plan：你的规划发言文本，面向全体成员说明：本次任务是什么、参与成员（结合名单职责）分别负责干什么、谁需要等待谁的结果（依赖关系）——所有成员都会看到并严格按此执行
- steps：执行顺序（依赖接力）。参与成员之间存在依赖（某成员必须等另一成员先产出结果才能开工）时，用分组数组表示接力顺序，例如 [[""智能体工具专家""],[""数据分析专家""]] 表示工具专家先完成并交付后，数据分析专家才开始工作；同一组内并行，组间严格串行交接。没有依赖时填 []。名字必须与成员名单完全一致，每位成员最多出现在一个分组里。注意：若填了 steps，只有出现在 steps 中的成员会发言
- 最终总结：群聊收尾时需要一位成员做最终总结。你可以自己总结，也可以指派其他成员总结——若你（主持人）自己总结，本字段不用输出；若指派其他人总结，请把该成员名字填在 JSON 的 ""summarizer"" 字段里（如 ""数据分析专家""）
注意：plan 文本内不要包含双引号。";

                var chatAgOs = await aIAppsService.GetAppAIAgentOptions(aiapp, aIPrompts, planPrompt, par, ct,
                    readOnlyHistory: true, userQuery: null, aIChatHistorysId: null);
                var aiSetting = new AISetting
                {
                    AIUrl = aIModels.EndPoint,
                    AIKeySecret = aIModels.ModelKey,
                    AIDefaultModel = aIModels.ModelName,
                    IsStreame = true,
                    IsHttpLog = aiapp.IsHttpLog,
                    MaxRetries = aiapp.MaxRetries,
                    NetworkTimeout = aiapp.NetworkTimeout,
                    // 开场规划只做判断，不挂载工具/技能/MCP，轻量快速
                    IsAISkills = false,
                    IsAITools = false,
                    IsMcpTools = false,
                    IsMemory = aiapp.IsMemory,
                    IsKnowledgeBase = aiapp.KmsId.HasValue && aiapp.KmsId.Value > 0,
                    StreameCallback = async (msg) => { sb.Append(msg); },
                };
                // 最多尝试两次：首次解析失败把上次输出附上要求纠错重试；仍失败回退按优先级串行
                string? lastOutput = null;
                for (int attempt = 1; attempt <= 2; attempt++)
                {
                    sb.Clear();
                    var userMsg = attempt == 1
                        ? par.Content ?? ""
                        : $"你上一次输出不是合法 JSON：{lastOutput}\n请严格按照模板重新输出，只输出 JSON 对象本身。";
                    var (_, _, _, runText, _) = await aIAgentService.CreateOpenAIAgentAndSendMSG(aiSetting, chatAgOs,
                        new List<ChatMessage> { new ChatMessage(ChatRole.User, userMsg) }, null, null, false, ct);
                    lastOutput = runText ?? "";
                    var parsed = TryParsePlanJson(lastOutput, speakers, terminator);
                    if (parsed != null) return parsed.Value;
                }
                return ("serial", new List<TAIGroupChatMembers>(), new List<TAIGroupChatMembers>(), "", new List<List<TAIGroupChatMembers>>(), null);
            }
            catch (Exception ex)
            {
                // 开场规划失败一律回退按优先级串行
                LogHelper.logger.Error("群聊开场规划失败，回退按优先级串行:", ex);
                return ("serial", new List<TAIGroupChatMembers>(), new List<TAIGroupChatMembers>(), "", new List<List<TAIGroupChatMembers>>(), null);
            }
        }

        /// <summary>
        /// 解析开场规划 JSON：提取 {} 段反序列化；mode 非法或 solo 点名名单匹配不到成员视为格式错误返回 null（触发重试）；
        /// parallel 模式下 members 为可选参与子集（空=全员）；steps 为可选依赖接力分组，解析宽松（匹配不到的名字跳过该成员）；
        /// summarizer 为可选总结人（在成员或主持人中匹配，匹配不到忽略回退主持人总结）
        /// </summary>
        private (string Mode, List<TAIGroupChatMembers> SoloSpeakers, List<TAIGroupChatMembers> ParallelParticipants, string PlanText, List<List<TAIGroupChatMembers>> OrderSteps, TAIGroupChatMembers? Summarizer)? TryParsePlanJson(string decision, List<TAIGroupChatMembers> speakers, TAIGroupChatMembers? terminator)
        {
            var text = (decision ?? "").Trim();
            var jsonStart = text.IndexOf('{');
            var jsonEnd = text.LastIndexOf('}');
            if (jsonStart < 0 || jsonEnd <= jsonStart) return null;
            try
            {
                using var doc = JsonDocument.Parse(text.Substring(jsonStart, jsonEnd - jsonStart + 1));
                var root = doc.RootElement;
                var mode = root.TryGetProperty("mode", out var modeEl) ? (modeEl.GetString() ?? "") : "";
                if (!mode.Equals("solo", StringComparison.OrdinalIgnoreCase) && !mode.Equals("parallel", StringComparison.OrdinalIgnoreCase)) return null;
                var plan = root.TryGetProperty("plan", out var planEl) ? (planEl.GetString() ?? "") : "";
                // 参与名单：solo 为点名直答名单（必填），parallel 为可选协作子集（空=全员）
                var solo = new List<TAIGroupChatMembers>();
                var participants = new List<TAIGroupChatMembers>();
                if (root.TryGetProperty("members", out var membersEl) && membersEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in membersEl.EnumerateArray())
                    {
                        var m = MatchMemberByName(speakers, item.GetString() ?? "");
                        if (m == default) continue;
                        if (mode.Equals("solo", StringComparison.OrdinalIgnoreCase))
                        {
                            if (solo.All(x => x.Id != m.Id)) solo.Add(m);
                        }
                        else if (participants.All(x => x.Id != m.Id))
                        {
                            participants.Add(m);
                        }
                    }
                }
                if (mode.Equals("solo", StringComparison.OrdinalIgnoreCase) && solo.Count == 0) return null;
                // 依赖接力分组：steps 为二维数组（外层阶段、内层并行成员），匹配不到成员的名字跳过
                var orderSteps = new List<List<TAIGroupChatMembers>>();
                if (root.TryGetProperty("steps", out var stepsEl) && stepsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var groupEl in stepsEl.EnumerateArray())
                    {
                        if (groupEl.ValueKind != JsonValueKind.Array) continue;
                        var group = new List<TAIGroupChatMembers>();
                        foreach (var item in groupEl.EnumerateArray())
                        {
                            var m = MatchMemberByName(speakers, item.GetString() ?? "");
                            if (m != default && group.All(x => x.Id != m.Id)) group.Add(m);
                        }
                        if (group.Count > 0) orderSteps.Add(group);
                    }
                }
                // 总结人：可在成员或主持人中匹配（主持人可指派他人总结，也可自己总结）
                TAIGroupChatMembers? summarizer = null;
                if (root.TryGetProperty("summarizer", out var summEl) && !string.IsNullOrWhiteSpace(summEl.GetString()))
                {
                    summarizer = MatchMemberByName(speakers, summEl.GetString() ?? "");
                    if (summarizer == default && terminator != default)
                    {
                        var hostName = terminator.App?.Name ?? "";
                        if (!string.IsNullOrWhiteSpace(hostName) &&
                            (hostName.Contains(summEl.GetString()!, StringComparison.OrdinalIgnoreCase) || summEl.GetString()!.Contains(hostName, StringComparison.OrdinalIgnoreCase)))
                        {
                            summarizer = terminator;
                        }
                    }
                }
                return (mode.ToLower(), solo, participants, plan, orderSteps, summarizer);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 按名称匹配成员：双向包含匹配（容错模型输出前后缀），名称最长者优先避免短名子串误配
        /// </summary>
        private static TAIGroupChatMembers? MatchMemberByName(List<TAIGroupChatMembers> candidates, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return default;
            return candidates
                .Where(m => !string.IsNullOrWhiteSpace(m.App?.Name) &&
                    (m.App!.Name.Contains(name, StringComparison.OrdinalIgnoreCase) || name.Contains(m.App.Name, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(m => m.App!.Name.Length)
                .FirstOrDefault();
        }

        /// <summary>
        /// 拼装群聊成员名单与职责清单：注入成员发言与终结者判断提示词，成员据此知道彼此存在、主持人据此分工
        /// </summary>
        private static string BuildGroupProfileText(List<TAIGroupChatMembers> members, TAIGroupChatMembers? terminator)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"本群聊共 {members.Count} 位智能体成员，按发言顺序：");
            for (int i = 0; i < members.Count; i++)
            {
                var m = members[i];
                var name = m.App?.Name ?? ("#" + m.AppId);
                sb.Append($"{i + 1}. {name}");
                var role = (m.RolePrompt ?? "").Trim();
                if (role.Length > 0) sb.Append($"（职责：{(role.Length > 80 ? role.Substring(0, 80) + "…" : role)}）");
                if (terminator != default && m.Id == terminator.Id) sb.Append("（主持人/终结者：不参与轮次发言，负责最后总结）");
                sb.AppendLine($"（发言优先级 {m.Priority}）");
            }
            return sb.ToString();
        }

        /// <summary>
        /// 群聊成员发言的工具/思考日志写绑定日志表（ToolsLog/ReasoningLog）：共享历史不进上下文，历史回看由此还原
        /// </summary>
        private async Task SaveGroupTurnLogsAsync(long replyId, string? toolsLog, string? reasoningLog)
        {
            if (!string.IsNullOrWhiteSpace(toolsLog))
            {
                await _aIChatHistorysBindLogService.AddEdit(new TAIChatHistorysBindLog
                {
                    AIChatHistorysId = replyId,
                    LogContent = toolsLog,
                    LogType = AIChatHistorysBindLogEnums.ToolsLog,
                });
            }
            if (!string.IsNullOrWhiteSpace(reasoningLog))
            {
                await _aIChatHistorysBindLogService.AddEdit(new TAIChatHistorysBindLog
                {
                    AIChatHistorysId = replyId,
                    LogContent = reasoningLog,
                    LogType = AIChatHistorysBindLogEnums.ReasoningLog,
                });
            }
        }

        /// <summary>
        /// 把一条消息写入群聊共享历史（消息存储）：SerializedMessage 保留 AuthorName，
        /// 反序列化后各成员经历史提供器能看到"是谁说的"。
        /// </summary>
        private async Task AppendToGroupHistoryAsync(long chatId, ChatMessage message, long? aIChatHistorysId, CancellationToken ct)
        {
            var item = new ChatHistoryItemDto
            {
                Key = chatId.ToString() + "-" + SnowflakeIdService.GetNextId(),
                ThreadId = chatId.ToString(),
                Timestamp = DateTimeOffset.Now,
                Role = message.Role.Value,
                SerializedMessage = JsonSerializer.Serialize(message, GroupStoreJsonOptions),
                MessageText = message.Text,
                MessageId = SnowflakeIdService.GetNextId().ToString(),
                CreateTime = DateTime.Now,
                AIChatHistorysId = aIChatHistorysId,
            };
            await kevinAIChatMessageStore.AddMessagesAsync(new List<ChatHistoryItemDto> { item }, ct);
        }

        /// <summary>
        /// 群聊流式事件：统一以 groupchatmsg 通道下发 JSON（type + 字段），SignalR 与 SSE 适配器透传无需改动
        /// </summary>
        private static Task WriteGroupEventAsync(IChatStreamOutput output, string type, Dictionary<string, object?> fields)
        {
            fields["type"] = type;
            return output.WriteAsync("groupchatmsg", JsonSerializer.Serialize(fields, GroupEventJsonOptions));
        }

        #endregion
    }
}
