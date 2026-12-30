using Microsoft.Agents.AI;

namespace kevin.AI.AgentFramework.Interfaces
{
    /// <summary>
    /// AIContextProvider 包装器（如技能调用日志记录代理）：保留对真实提供器实例的访问。
    /// <para>
    /// 包装后运行时类型变为代理类型，框架/服务按具体类型查找 TodoProvider、AgentModeProvider 等时
    /// 需要先通过 <see cref="InnerProvider"/> 解包，否则会查找失败。
    /// </para>
    /// </summary>
    public interface IAIContextProviderWrapper
    {
        /// <summary>
        /// 被包装的真实提供器实例
        /// </summary>
        AIContextProvider InnerProvider { get; }
    }
}
