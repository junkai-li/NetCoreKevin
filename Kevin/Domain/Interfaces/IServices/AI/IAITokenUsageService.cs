using kevin.Domain.Share.Dtos.AI;

namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// Token 消耗统计服务（个人维度 + 全平台维度）
    /// </summary>
    public interface IAITokenUsageService : IBaseService
    {
        /// <summary>
        /// 我的 Token 消耗统计汇总（概览 + 趋势 + 智能体维度）
        /// </summary>
        /// <param name="range">统计范围：week（近7天按天）/ month（近30天按天）/ year（近12个月按月）</param>
        Task<AITokenUsageSummaryDto> GetMySummaryAsync(string? range);

        /// <summary>
        /// 全平台 Token 消耗统计汇总（当前租户全部用户）
        /// </summary>
        /// <param name="range">统计范围：week / month / year</param>
        Task<AITokenUsageSummaryDto> GetPlatformSummaryAsync(string? range);

        /// <summary>
        /// 我的 Token 消耗明细（分页）
        /// </summary>
        Task<dtoPageData<AITokenUsageDto>> GetMyUsagePageAsync(AITokenUsagePagePar par);

        /// <summary>
        /// 全平台 Token 消耗明细（分页）
        /// </summary>
        Task<dtoPageData<AITokenUsageDto>> GetPlatformUsagePageAsync(AITokenUsagePagePar par);

        /// <summary>
        /// 我的消耗明细详情（查看对话内容，非本人记录拒绝访问）
        /// </summary>
        Task<AITokenUsageDetailDto> GetMyUsageDetailAsync(long id);

        /// <summary>
        /// 全平台消耗明细详情（查看对话内容）
        /// </summary>
        Task<AITokenUsageDetailDto> GetPlatformUsageDetailAsync(long id);
    }
}
