using kevin.AI.AgentFramework.Interfaces;
using kevin.Domain.Entities.AI;
using kevin.Domain.Share.Dtos.AI;
namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// 智能体记忆服务接口（用户级长期与短期记忆）
    /// </summary>
    public interface IAIAgentMemoryService : IBaseService
    {
        /// <summary>
        /// 获取分页数据
        /// </summary>
        /// <param name="dtoPagePar"></param>
        /// <returns></returns>
        Task<dtoPageData<TAIAgentMemory>> GetPageData(dtoPagePar<string> dtoPagePar);

        /// <summary>
        /// 保存记忆
        /// </summary>
        /// <param name="content">记忆内容</param>
        /// <param name="keywords">关键词，逗号分隔</param>
        /// <param name="memoryType">记忆类型（必填，7 种合法值；task 为短期记忆）</param>
        /// <param name="importance">重要程度 0~10（必填）</param>
        /// <param name="expireTime">task 必填；任意类型内容含明确时间范围（本周/今天/未来 X 天等）时必填；空表示长期记忆</param>
        /// <returns></returns>
        [Description("保存长期或短期记忆（先 SearchMemory，重复则 UpdateMemory）。失败返回 ❌ 开头错误信息")]
        Task<string> SaveMemoryAsync(
            [Description("记忆内容，一句话完整描述要记住的信息（是什么/为什么）")][Required] string content,
            [Description("2-5 个核心实体/概念/技术术语，英文逗号分隔，如：UserFriendlyException,HTTP 400,登录失败")][Required] string keywords,
            [Description("记忆类型（禁止全用 other）：preference偏好/fact事实/task短期记忆/decision决策/pitfall踩坑/skill技能/other其他")][Required] string memoryType,
            [Description("重要程度 0-10：9-10 核心约束/7-8 重要决策偏好/5-6 一般事实经验/3-4 边缘/0-2 低价值不该保存")][Required] int importance,
            [Description("过期时间（yyyy-MM-dd HH:mm[:ss] 或 ISO 8601，须大于当前时间）：task 必传；内容含明确时间范围（本周/今天/未来X天等）时必填；不传为长期记忆")] string expireTime = "");

        /// <summary>
        /// 搜索记忆
        /// </summary>
        /// <param name="keyword">检索关键词</param>
        /// <param name="memoryType">记忆类型过滤（可选，逗号分隔多类型）</param>
        /// <returns></returns>
        [Description("搜索当前用户有效记忆（长期与未过期短期），支持按 memoryType 过滤")]
        Task<string> SearchMemoryAsync(
            [Description("检索关键词，多个词用逗号分隔")][Required] string keyword,
            [Description("类型过滤（可选）：preference/fact/task/decision/pitfall/skill/other，多个逗号分隔；空表示不过滤")] string memoryType = "");

        /// <summary>
        /// 更新记忆
        /// </summary>
        /// <param name="id">记忆Id（先通过搜索获取）</param>
        /// <param name="content">新的记忆内容</param>
        /// <param name="keywords">新的关键词</param>
        /// <param name="importance">新的重要程度 0-10；传 -1 表示不修改</param>
        /// <returns></returns>
        [Description("更新已有记忆（先搜索获取 Id）。可改 content、keywords、importance（-1 不修改），类型与过期时间不可改")]
        Task<string> UpdateMemoryAsync(
            [Description("要更新的记忆Id（先搜索获取）")][Required] long id,
            [Description("新的记忆内容（覆盖写入）")][Required] string content,
            [Description("新的关键词，逗号分隔")] string keywords = "",
            [Description("新的重要程度 0-10；-1 表示不修改；同一教训再次发生应提高（最高 10）")] int importance = -1,
            [Description("是否已实际核实（仅改内容不传；本轮验证过结论或确认已修复时传 true，刷新最近确认时间并恢复有效）")] bool verified = false);

        /// <summary>
        /// 自动召回：按当前用户提问检索高相关记忆，返回可直接注入系统提示词的文本块（命中后会给对应记忆累加 HitCount）。
        /// 无相关记忆、未开启向量检索或检索异常时返回空字符串，不影响主流程。
        /// </summary>
        /// <param name="query">当前用户提问</param>
        /// <returns>可直接追加到系统提示词的记忆块；空字符串表示无召回</returns>
        Task<string> BuildAutoRecallContextAsync(string query);

        /// <summary>
        /// 删除记忆
        /// </summary>
        /// <param name="id">记忆Id（先通过搜索获取）</param>
        /// <returns></returns>
        [Description("删除不再需要的记忆（长期或短期）；用户要求忘记或记忆失效时调用，先搜索获取 Id。")]
        Task<string> DeleteMemoryAsync([Description("要删除的记忆Id")][Required] long id);

        /// <summary>
        /// 添加或编辑
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        Task<bool> AddEdit(TAIAgentMemory data);

        /// <summary>
        /// 管理端新增/编辑（AIAgentMemoryDto 白名单口径，对齐 AIAppsService.AddEdit 惯例）：
        /// DTO→实体映射在服务端完成，归属三维（UserId/TenantId/AIAppsId 编辑时）与 HitCount/LastHitTime 由服务端强制维护，编辑时不可变更
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        Task<bool> AddEdit(AIAgentMemoryDto data);

        /// <summary>
        /// 删除
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        Task<bool> Delete(long id);

        /// <summary>
        /// 管理端手工标记记忆为「已确认失效/已解决」或恢复有效（观察型记忆用）。
        /// 已解决的记忆不再参与自动召回，但 SearchMemory 仍可查到并标注为历史记录。
        /// </summary>
        /// <param name="id">记忆 Id</param>
        /// <param name="isResolved">true 标记已解决/失效；false 恢复有效</param>
        /// <returns></returns>
        Task<bool> SetMemoryResolved(long id, bool isResolved);

        /// <summary>
        /// 按智能体分组统计当前用户的有效记忆数（管理端左栏徽标，统计口径与 GetPageData 记忆查询一致）
        /// </summary>
        /// <returns></returns>
        Task<List<dtoAIAgentMemoryCount>> GetCountGroupByAIApps();

        /// <summary>
        /// 清理已过期的短期记忆（Hangfire 定时任务调用）
        /// </summary>
        /// <returns></returns>
        Task CleanupExpiredMemoriesAsync();
    }
}
