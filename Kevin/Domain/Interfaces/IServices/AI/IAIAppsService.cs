using kevin.AI.AgentFramework.Dto;
using kevin.Domain.Share.Dtos.AI;
using Microsoft.Agents.AI;
namespace kevin.Domain.Interfaces.IServices.AI
{
    public interface IAIAppsService : IBaseService
    {
        /// <summary>
        /// /分页查询智能体
        /// </summary>
        /// <param name="dtoPage"></param>
        /// <returns></returns>
        Task<dtoPageData<AIAppsDto>> GetPageData(dtoPagePar<string> dtoPage);
        /// <summary>
        /// 获取智能体详情
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        Task<AIAppsDto> GetDetails(long id);
        Task<AIAppsDto> GetNoPerDetails(long id);

        /// <summary>
        /// 获取智能体AI配置
        /// </summary>
        /// <param name="aiapp"></param>
        /// <param name="aIPrompts"></param>
        /// <param name="systemPrompt"></param>
        /// <param name="par"></param>
        /// <param name="parAi"></param>
        /// <param name="withCapabilities">是否挂载工具/技能/记忆/文生图</param>
        /// <param name="readOnlyHistory">会话历史是否只读（只读不写回）</param>
        /// <param name="userQuery">当前用户提问：开启记忆时用于自动召回高相关记忆，为空则跳过召回</param>
        /// <param name="perRound">本轮覆盖上下文：聊天发送时由 DTO 字段构造的临时知识库/Skill 追加配置（不落库、仅本轮生效），为 null 表示沿用智能体默认绑定</param>
        /// <returns></returns>
        Task<ChatClientAgentOptions> GetAppAIAgentOptions(AIAppsDto aiapp, AIPromptsDto aIPrompts, string systemPrompt, AIChatHistorysDto par, CancellationToken cancellationToken = default, bool withCapabilities = true, bool readOnlyHistory = false, string? userQuery = null, AIPerRoundOverride? perRound = null, long? aIChatHistorysId = null);

        /// <summary>
        /// 一次性调用当前智能体用的配置：同模型、同提示词、同会话历史，但不挂工具且历史只读（供推荐问题这类元任务用）
        /// </summary>
        /// <param name="aiapp"></param>
        /// <param name="aIPrompts"></param>
        /// <param name="systemPrompt"></param>
        /// <param name="par"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        Task<ChatClientAgentOptions> GetOneShotAIAgentOptions(AIAppsDto aiapp, AIPromptsDto aIPrompts, string systemPrompt, AIChatHistorysDto par, CancellationToken cancellationToken = default);

        /// <summary>
        /// 仅问答模式能力清单：按智能体已开启的配置，把工具/MCP/技能/子智能体/记忆/文生图/知识库的名称与描述拼成文本，
        /// 注入系统提示词让模型了解自己的工具箱，避免误答“没有可用工具”。
        /// </summary>
        Task<string> BuildAskCapabilityListAsync(AIAppsDto aiapp, CancellationToken cancellationToken = default);

        /// <summary>
        /// 新增初始化
        /// </summary>
        /// <returns></returns>
        Task<AIAppsDto> NewInitialization();
        Task<List<AIAppsDto>> GetALLList();
        /// <summary>
        /// 新增或编辑智能体
        /// </summary>
        /// <param name="par"></param>
        /// <returns></returns>
        Task<bool> AddEdit(AIAppsDto par);
        /// <summary>
        /// 删除智能体
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        Task<bool> Delete(long id);

        /// <summary>
        ///  获取我有权限的所有智能体
        /// </summary>
        /// <returns></returns>
        Task<List<AIAppsDto>> GetMyALLList();
    }
}
