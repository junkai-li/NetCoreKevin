using kevin.Domain.Share.Dtos;
using kevin.Domain.Share.Dtos.AI;

namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// 智能体群聊服务：群聊配置 CRUD、群聊会话创建与多智能体协调执行引擎。
    /// <para>
    /// 协调策略（优先级 + 终结者）：成员按 <c>Priority</c> 升序发言，每轮所有非终结者依次发言并可看到
    /// 前面所有成员的完整发言（共享上下文、互相借鉴迭代）；循环 <c>MaxRounds</c> 轮后由标记终结者的成员
    /// 最后汇总发言并终止群聊。
    /// </para>
    /// </summary>
    public interface IAIGroupChatsService
    {
        /// <summary>分页获取群聊配置（管理页）</summary>
        Task<dtoPageData<AIGroupChatsDto>> GetPageData(dtoPagePar<string> dtoPage);

        /// <summary>获取当前租户全部可用群聊（聊天页选择器用）</summary>
        Task<List<AIGroupChatsDto>> GetMyGroupChats();

        /// <summary>获取群聊详情（含成员）</summary>
        Task<AIGroupChatsDto> GetDetails(long id);

        /// <summary>新增或编辑群聊（成员整体提交，服务端按群聊全量重建）</summary>
        Task<bool> AddEdit(AIGroupChatsDto par);

        /// <summary>删除群聊（系统预置群聊不可删除）</summary>
        Task<bool> Delete(long id);

        /// <summary>创建群聊会话（TAIChats 挂 GroupChatId），返回会话</summary>
        Task<AIChatsDto> AddChat(long groupChatId);

        /// <summary>
        /// 群聊执行引擎：一条用户提问进入多智能体协调循环，流式分片经 <paramref name="outputFactory"/>
        /// 提供的输出通道下发（通道名 <c>groupchatmsg</c>），返回最终回复记录（终结者/最后发言者）。
        /// </summary>
        Task<AIChatHistorysDto> SendToGroupAsync(AIChatHistorysDto par, Func<string, IChatStreamOutput> outputFactory, CancellationToken cancellationToken);

        /// <summary>
        /// 群聊协调流转轨迹（主持人规划/门控决策/依赖交接/@点名直答）：按发生时间升序返回，
        /// 供前端历史回看插入提示条（刷新后与流式展示一致）
        /// </summary>
        Task<List<dtoAIGroupChatGateLog>> GetGateLogsAsync(long aiChatsId);
    }
}
