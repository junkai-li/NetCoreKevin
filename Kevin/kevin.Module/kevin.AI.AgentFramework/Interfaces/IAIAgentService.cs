using kevin.AI.AgentFramework.Dto;
using Kevin.AI.Dto;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace kevin.AI.AgentFramework.Interfaces
{
    public interface IAIAgentService
    {
        /// <summary>
        /// 创建代理并发送消息
        /// </summary> 
        /// <param name="chatClientAgentOptions"></param> 
        /// <param name="messages"></param>
        /// <param name="sessionJson">官方 AgentSession 序列化 JSON：非空时反序列化恢复跨轮规划/待办状态</param>
        /// <param name="targetMode">目标工作模式（plan/execute）：非空时 Run 前通过 AgentModeProvider 写入 session（应用侧切换，官方会在本轮注入一次性变更通知）</param>
        /// <param name="withSession">true 时 session 必须存在（sessionJson 空则新建），Run 后待办随返回值带出供落库；false（默认）保持无状态临时会话</param>
        /// <returns>agent 实例 / 本轮会话（withSession 时非空）/ 结构化待办 / 回复正文 / Token 消耗</returns>
        Task<(AIAgent, AgentSession?, IReadOnlyList<TodoItem>?, string, TokenConsumptionInfo)> CreateOpenAIAgentAndSendMSG(AISetting aISetting, ChatClientAgentOptions chatClientAgentOptions, ChatMessage messages, string? sessionJson = null, string? targetMode = null, bool withSession = false, CancellationToken cancellationToken = default);

        /// <summary>
        /// 创建代理并发送消息（多消息重载）：支持 OpenAI function calling 续轮，把调用方回传的工具结果作为本轮输入
        /// </summary>
        /// <param name="aISetting"></param>
        /// <param name="chatClientAgentOptions"></param>
        /// <param name="messages">本轮发送给模型的消息集合：普通提问为单条 user 消息，工具续轮为工具结果（tool）消息</param>
        /// <param name="sessionJson">官方 AgentSession 序列化 JSON：非空时反序列化恢复跨轮规划/待办状态</param>
        /// <param name="targetMode">目标工作模式（plan/execute）：非空时 Run 前通过 AgentModeProvider 写入 session（应用侧切换，官方会在本轮注入一次性变更通知）</param>
        /// <param name="withSession">true 时 session 必须存在（sessionJson 空则新建），Run 后待办随返回值带出供落库；false（默认）保持无状态临时会话</param>
        /// <param name="cancellationToken"></param>
        /// <returns>agent 实例 / 本轮会话（withSession 时非空）/ 结构化待办 / 回复正文 / Token 消耗</returns>
        Task<(AIAgent, AgentSession?, IReadOnlyList<TodoItem>?, string, TokenConsumptionInfo)> CreateOpenAIAgentAndSendMSG(AISetting aISetting, ChatClientAgentOptions chatClientAgentOptions, IEnumerable<ChatMessage> messages, string? sessionJson = null, string? targetMode = null, bool withSession = false, CancellationToken cancellationToken = default);

        /// <summary>
        /// 创建AI代理 
        /// </summary>
        /// <param name="aISetting"></param>
        /// <param name="chatClientAgentOptions"></param> 
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
         Task<AIAgent> CreateOpenAIAgent(AISetting aISetting, ChatClientAgentOptions chatClientAgentOptions, CancellationToken cancellationToken = default);


    }
}
