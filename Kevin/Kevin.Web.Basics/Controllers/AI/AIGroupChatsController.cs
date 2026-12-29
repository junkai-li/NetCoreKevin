using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Attributes;
using kevin.Domain.Share.Dtos;
using kevin.Domain.Share.Dtos.AI;
using kevin.Permission.Permission.Attributes;
using kevin.Permission.Permisson.Attributes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace Kevin.Web.Basics.AI
{
    /// <summary>
    /// 智能体群聊管理
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [MyArea("AI管理", "AI")]
    [MyModule("智能体群聊管理", "AIGroupChats")]
    public class AIGroupChatsController : ControllerBase
    {
        private IAIGroupChatsService _service { get; set; }

        public AIGroupChatsController(IAIGroupChatsService service)
        {
            this._service = service;
        }

        /// <summary>
        /// 分页获取群聊配置（管理页）
        /// </summary>
        /// <param name="par"></param>
        /// <returns></returns>
        [HttpPost("GetPageData")]
        [ActionDescription("获取智能体群聊")]
        [HttpLog("智能体群聊管理", "获取智能体群聊")]
        public async Task<dtoPageData<AIGroupChatsDto>> GetPageData([FromBody] dtoAIGroupChatsQuery par)
        {
            var result = await _service.GetPageData(par);
            return result;
        }

        /// <summary>
        /// 获取当前租户全部可用群聊（聊天页选择器用）
        /// </summary>
        /// <returns></returns>
        [HttpGet("GetMyGroupChats")]
        [ActionDescription("获取可用智能体群聊")]
        [SkipAuthority]
        public async Task<List<AIGroupChatsDto>> GetMyGroupChats()
        {
            var result = await _service.GetMyGroupChats();
            return result;
        }

        /// <summary>
        /// 获取群聊详情（含成员）
        /// </summary>
        /// <param name="Id"></param>
        /// <returns></returns>
        [HttpGet("GetDetails")]
        [ActionDescription("获取智能体群聊详情")]
        [SkipAuthority]
        public async Task<AIGroupChatsDto> GetDetails([FromQuery][Required] long Id)
        {
            var result = await _service.GetDetails(Id);
            return result;
        }

        /// <summary>
        /// 新增或编辑群聊（成员整体提交，服务端全量重建）
        /// </summary>
        /// <param name="par"></param>
        /// <returns></returns>
        [HttpPost("AddEdit")]
        [ActionDescription("新增或编辑智能体群聊")]
        [HttpLog("智能体群聊管理", "新增或编辑智能体群聊")]
        public async Task<bool> AddEdit([FromBody] AIGroupChatsDto par)
        {
            var result = await _service.AddEdit(par);
            return result;
        }

        /// <summary>
        /// 删除群聊（系统预置群聊不可删除）
        /// </summary>
        /// <param name="Id"></param>
        /// <returns></returns>
        [ActionDescription("删除智能体群聊")]
        [HttpLog("智能体群聊管理", "删除智能体群聊")]
        [HttpDelete("Delete")]
        public async Task<bool> Delete([FromQuery][Required] long Id)
        {
            var result = await _service.Delete(Id);
            return result;
        }

        /// <summary>
        /// 创建群聊会话（供聊天页发起群聊）
        /// </summary>
        /// <param name="GroupChatId">群聊Id</param>
        /// <returns></returns>
        [HttpPost("AddChat")]
        [ActionDescription("创建智能体群聊会话")]
        [HttpLog("智能体群聊管理", "创建智能体群聊会话")]
        [SkipAuthority]
        public async Task<AIChatsDto> AddChat([FromQuery][Required] long GroupChatId)
        {
            var result = await _service.AddChat(GroupChatId);
            return result;
        }

        /// <summary>
        /// 群聊协调流转轨迹（主持人规划/门控决策/依赖交接/@点名直答）：历史回看接口，
        /// 前端刷新后按时间插入提示条，与流式展示一致
        /// </summary>
        /// <param name="AIChatsId">群聊会话Id</param>
        /// <returns></returns>
        [HttpGet("GetGateLogs")]
        [ActionDescription("获取群聊协调流转轨迹")]
        [SkipAuthority]
        public async Task<List<dtoAIGroupChatGateLog>> GetGateLogs([FromQuery][Required] long AIChatsId)
        {
            var result = await _service.GetGateLogsAsync(AIChatsId);
            return result;
        }
    }
}
