using kevin.Domain.Interfaces.IServices;
using kevin.Domain.Share.Dtos;
using kevin.Domain.Share.Dtos.Feedback;
using kevin.Permission.Permission.Attributes;
using kevin.Permission.Permisson.Attributes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web.Filters;

namespace Kevin.Web.Basics.Controllers
{
    /// <summary>
    /// 优化建议反馈
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [MyArea("系统管理", "System")]
    [MyModule("优化建议反馈", "Feedback")]
    public class FeedbackController : ControllerBase
    {
        private readonly IFeedbackService _service;

        public FeedbackController(IFeedbackService service)
        {
            _service = service;
        }

        /// <summary>
        /// 提交优化建议（所有登录用户）
        /// </summary>
        [HttpPost("Add")]
        [ActionDescription("提交优化建议")]
        [SkipAuthority]
        public async Task<long> Add([FromBody] FeedbackAddDto dto)
        {
            return await _service.AddAsync(dto);
        }

        /// <summary>
        /// 删除优化建议（仅本人提交的记录）
        /// </summary>
        [HttpDelete("Delete")]
        [ActionDescription("删除优化建议")]
        [SkipAuthority]
        public async Task<bool> Delete([FromQuery] long Id)
        {
            return await _service.DeleteAsync(Id);
        }

        /// <summary>
        /// 获取优化建议分页列表（所有登录用户）
        /// </summary>
        [HttpPost("GetMyPage")]
        [ActionDescription("获取优化建议")]
        [SkipAuthority]
        public async Task<dtoPageData<FeedbackDto>> GetMyPage([FromBody] FeedbackPagePar par)
        {
            return await _service.GetMyPageAsync(par);
        }

        /// <summary>
        /// 获取当前租户全部用户优化建议分页列表（管理员）
        /// </summary>
        [HttpPost("GetPage")]
        [ActionDescription("获取全部优化建议")]
        public async Task<dtoPageData<FeedbackDto>> GetPage([FromBody] FeedbackPagePar par)
        {
            return await _service.GetPageAsync(par);
        }

        /// <summary>
        /// 处理优化建议（管理员）
        /// </summary>
        [HttpPost("Handle")]
        [ActionDescription("处理优化建议")]
        public async Task<bool> Handle([FromBody] FeedbackHandleDto dto)
        {
            return await _service.HandleAsync(dto);
        }
    }
}
