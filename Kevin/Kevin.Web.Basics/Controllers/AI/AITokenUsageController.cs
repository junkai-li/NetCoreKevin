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
    /// Token 消耗统计（我的 Token 消耗 + AI 管理全平台统计）
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [MyArea("AI管理", "AI")]
    [MyModule("Token消耗统计", "AITokenUsage")]
    public class AITokenUsageController : ControllerBase
    {
        private readonly IAITokenUsageService _service;

        public AITokenUsageController(IAITokenUsageService service)
        {
            _service = service;
        }

        /// <summary>
        /// 我的 Token 消耗统计汇总（概览 + 趋势 + 智能体维度）
        /// </summary>
        /// <param name="range">统计范围：week / month / year</param>
        [HttpGet("GetMySummary")]
        [ActionDescription("获取我的Token消耗统计")]
        [SkipAuthority]
        [CacheDataFilter<AITokenUsageSummaryDto>(TTL = 3600, UseToken = true, UseBody = false, VersionKey = "AITokenUsageSummaryVersion")]
        public async Task<AITokenUsageSummaryDto> GetMySummary([FromQuery] string? range = "week")
        {
            return await _service.GetMySummaryAsync(range);
        }

        /// <summary>
        /// 我的 Token 消耗明细（分页）
        /// </summary>
        [HttpPost("GetMyUsagePage")]
        [ActionDescription("获取我的Token消耗明细")]
        [SkipAuthority]
        public async Task<dtoPageData<AITokenUsageDto>> GetMyUsagePage([FromBody] AITokenUsagePagePar par)
        {
            return await _service.GetMyUsagePageAsync(par);
        }

        /// <summary>
        /// 我的消耗明细详情（查看对话内容）
        /// </summary>
        /// <param name="Id">消耗明细Id</param>
        [HttpGet("GetMyUsageDetail")]
        [ActionDescription("获取我的Token消耗明细详情")]
        [SkipAuthority]
        public async Task<AITokenUsageDetailDto> GetMyUsageDetail([FromQuery][Required] long Id)
        {
            return await _service.GetMyUsageDetailAsync(Id);
        }

        /// <summary>
        /// 全平台 Token 消耗统计汇总（概览 + 趋势 + 智能体维度）
        /// </summary>
        /// <param name="range">统计范围：week / month / year</param>
        [HttpGet("GetPlatformSummary")]
        [ActionDescription("获取全平台Token消耗统计")]
        [CacheDataFilter<AITokenUsageSummaryDto>(TTL = 3600, UseToken = false, UseBody = false, VersionKey = "AITokenUsageSummaryVersion")]
        public async Task<AITokenUsageSummaryDto> GetPlatformSummary([FromQuery] string? range = "week")
        {
            return await _service.GetPlatformSummaryAsync(range);
        }

        /// <summary>
        /// 全平台 Token 消耗明细（分页）
        /// </summary>
        [HttpPost("GetPlatformUsagePage")]
        [ActionDescription("获取全平台Token消耗明细")]
        [HttpLog("Token消耗统计", "获取全平台Token消耗明细")]
        public async Task<dtoPageData<AITokenUsageDto>> GetPlatformUsagePage([FromBody] AITokenUsagePagePar par)
        {
            return await _service.GetPlatformUsagePageAsync(par);
        }

        /// <summary>
        /// 全平台消耗明细详情（查看对话内容）
        /// </summary>
        /// <param name="Id">消耗明细Id</param>
        [HttpGet("GetPlatformUsageDetail")]
        [ActionDescription("获取全平台Token消耗明细详情")]
        public async Task<AITokenUsageDetailDto> GetPlatformUsageDetail([FromQuery][Required] long Id)
        {
            return await _service.GetPlatformUsageDetailAsync(Id);
        }
    }
}
