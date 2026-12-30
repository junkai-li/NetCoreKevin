using kevin.Domain.Share.Dtos.AI;

namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// 用户月度 Token 额度服务
    /// </summary>
    public interface IAITokenQuotaService : IBaseService
    {
        /// <summary>
        /// 获取当前登录用户当月 Token 额度（无记录时按用户角色额度返回，未配置角色额度时按默认额度）
        /// </summary>
        Task<AIUserTokenQuotaDto> GetMyQuotaAsync();

        /// <summary>
        /// 聊天前置校验：当月额度已用完时抛用户友好业务异常，由统一异常处理返回给前端
        /// </summary>
        Task EnsureQuotaAvailableAsync();

        /// <summary>
        /// 每月初给所有用户颁发当月 Token 额度（按用户角色配置的额度取最高，未配置角色额度时按默认额度；已存在当月记录的用户跳过，Hangfire 定时任务调用）
        /// </summary>
        Task GrantMonthlyQuotaAsync();

        /// <summary>
        /// 获取当前租户当月用户额度分页列表（未颁发当月记录的用户按角色额度/默认额度展示并标记未颁发）
        /// </summary>
        Task<dtoPageData<AIUserTokenQuotaPageDto>> GetCurrentMonthQuotaPageAsync(AIUserTokenQuotaPagePar par);

        /// <summary>
        /// 调整指定用户当月总额度（当月无记录时新建当月额度记录）
        /// </summary>
        Task<AIUserTokenQuotaPageDto> AdjustUserMonthlyQuotaAsync(AIUserTokenQuotaAdjustDto dto);
    }
}
