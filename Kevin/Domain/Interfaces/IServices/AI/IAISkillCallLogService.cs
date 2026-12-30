using kevin.Domain.Share.Dtos.AI;

namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// AI 技能调用日志服务（按技能聚合统计 + 调用明细）
    /// </summary>
    public interface IAISkillCallLogService : IBaseService
    {
        /// <summary>
        /// 技能调用统计汇总（总览 + 按技能聚合：调用次数/累计耗时/平均响应耗时）
        /// </summary>
        Task<AISkillCallLogSummaryDto> GetSummaryAsync(AISkillCallLogPagePar par);

        /// <summary>
        /// 技能调用日志明细分页
        /// </summary>
        Task<dtoPageData<AISkillCallLogDto>> GetPageAsync(AISkillCallLogPagePar par);

        /// <summary>
        /// 技能调用日志详情
        /// </summary>
        Task<AISkillCallLogDetailDto> GetDetailAsync(long id);
    }
}
