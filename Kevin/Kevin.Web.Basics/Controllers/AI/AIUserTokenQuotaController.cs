using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Attributes;
using kevin.Domain.Share.Dtos.AI;
using kevin.Permission.Permission.Attributes;
using kevin.Permission.Permisson.Attributes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web.Filters;

namespace Kevin.Web.Basics.AI
{
    /// <summary>
    /// 用户 Token 额度
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [MyArea("AI管理", "AI")]
    [MyModule("用户Token额度", "AIUserTokenQuota")]
    public class AIUserTokenQuotaController : ControllerBase
    {
        private readonly IAITokenQuotaService _service;

        public AIUserTokenQuotaController(IAITokenQuotaService service)
        {
            _service = service;
        }

        /// <summary>
        /// 获取当前登录用户当月 Token 额度（个人信息页展示）
        /// </summary>
        /// <returns></returns>
        [HttpGet("GetMyQuota")]
        [ActionDescription("获取当前用户当月Token额度")]
        [SkipAuthority]
        public async Task<AIUserTokenQuotaDto> GetMyQuota()
        {
            return await _service.GetMyQuotaAsync();
        }

        /// <summary>
        /// 获取当前租户当月用户 Token 额度分页列表（管理页）
        /// </summary>
        [HttpPost("GetCurrentMonthPage")]
        [ActionDescription("获取当月用户Token额度列表")]
        [HttpLog("用户Token额度", "获取当月用户Token额度列表")]
        public async Task<dtoPageData<AIUserTokenQuotaPageDto>> GetCurrentMonthPage([FromBody] AIUserTokenQuotaPagePar par)
        {
            return await _service.GetCurrentMonthQuotaPageAsync(par);
        }

        /// <summary>
        /// 调整指定用户当月 Token 总额度（管理页）
        /// </summary>
        [HttpPost("AdjustQuota")]
        [ActionDescription("调整用户当月Token额度")]
        [HttpLog("用户Token额度", "调整用户当月Token额度")]
        public async Task<AIUserTokenQuotaPageDto> AdjustQuota([FromBody] AIUserTokenQuotaAdjustDto dto)
        {
            return await _service.AdjustUserMonthlyQuotaAsync(dto);
        }
    }
}
