using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Attributes;
using kevin.Domain.Share.Dtos;
using kevin.Domain.Share.Dtos.AI;
using kevin.Permission.Permission.Attributes;
using kevin.Permission.Permisson.Attributes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using Web.Filters;

namespace Kevin.Web.Basics.AI
{
    /// <summary>
    /// 技能调用日志（按技能聚合统计 + 调用明细）
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [MyArea("AI管理", "AI")]
    [MyModule("技能调用日志", "AISkillCallLog")]
    public class AISkillCallLogController : ControllerBase
    {
        private readonly IAISkillCallLogService _service;

        public AISkillCallLogController(IAISkillCallLogService service)
        {
            _service = service;
        }

        /// <summary>
        /// 技能调用统计汇总（总览 + 按技能聚合：调用次数/累计与平均响应耗时）
        /// </summary>
        [HttpPost("GetSummary")]
        [ActionDescription("获取技能调用统计")]
        [CacheDataFilter<AISkillCallLogSummaryDto>(TTL = 30, UseToken = false, UseBody = true)]
        public async Task<AISkillCallLogSummaryDto> GetSummary([FromBody] AISkillCallLogPagePar par)
        {
            return await _service.GetSummaryAsync(par);
        }

        /// <summary>
        /// 技能调用日志明细分页
        /// </summary>
        [HttpPost("GetPage")]
        [ActionDescription("获取技能调用日志列表")]
        [HttpLog("技能调用日志", "获取技能调用日志列表")]
        public async Task<dtoPageData<AISkillCallLogDto>> GetPage([FromBody] AISkillCallLogPagePar par)
        {
            return await _service.GetPageAsync(par);
        }

        /// <summary>
        /// 技能调用日志详情（含调用参数与结果摘要）
        /// </summary>
        /// <param name="Id">技能调用日志Id</param>
        [HttpGet("GetDetail")]
        [ActionDescription("获取技能调用日志详情")]
        public async Task<AISkillCallLogDetailDto> GetDetail([FromQuery][Required] long Id)
        {
            return await _service.GetDetailAsync(Id);
        }
    }
}
