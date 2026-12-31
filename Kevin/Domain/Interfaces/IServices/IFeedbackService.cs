using kevin.Domain.Share.Dtos.Feedback;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.Domain.Interfaces.IServices
{
    /// <summary>
    /// 优化建议反馈服务
    /// </summary>
    public interface IFeedbackService : IBaseService
    {
        /// <summary>
        /// 提交优化建议（状态初始为提交成功）
        /// </summary>
        Task<long> AddAsync(FeedbackAddDto dto);

        /// <summary>
        /// 删除优化建议（仅本人提交的记录）
        /// </summary>
        Task<bool> DeleteAsync(long id);

        /// <summary>
        /// 获取优化建议分页列表
        /// </summary>
        Task<dtoPageData<FeedbackDto>> GetMyPageAsync(FeedbackPagePar par);

        /// <summary>
        /// 获取当前租户全部用户优化建议分页列表（管理员）
        /// </summary>
        Task<dtoPageData<FeedbackDto>> GetPageAsync(FeedbackPagePar par);

        /// <summary>
        /// 处理优化建议（更新状态与处理说明）
        /// </summary>
        Task<bool> HandleAsync(FeedbackHandleDto dto);

        /// <summary>
        /// AI 工具：提交优化建议（失败返回 ❌ 开头提示，不抛异常）
        /// </summary>
        Task<string> AgentCreateAsync(
            [Description("反馈类别：功能建议/优化建议/问题反馈/投诉/其他（也可传数字 1-5）")][Required] string category,
            [Description("标题，简要概括问题或建议，100 字以内")][Required] string title,
            [Description("详细内容")][Required] string content,
            [Description("可选：截图或视频的 URL 列表，最多 3 个，仅支持图片或视频格式")] string[]? fileUrls = null);

        /// <summary>
        /// AI 工具：删除当前用户自己提交的优化建议（失败返回 ❌ 开头提示，不抛异常）
        /// </summary>
        Task<string> AgentDeleteAsync(
            [Description("要删除的优化建议 Id（雪花Id字符串）")][Required] string feedbackId);

        /// <summary>
        /// AI 工具：查询当前用户自己提交的优化建议（失败返回 ❌ 开头提示，不抛异常）
        /// </summary>
        Task<string> AgentGetMyAsync(
            [Description("可选：按标题或内容模糊搜索的关键词")] string keyword = "",
            [Description("可选：处理状态，传 提交成功/处理中/已处理（也可传数字 1-3）")] string status = "",
            [Description("可选：反馈类别，传 功能建议/优化建议/问题反馈/投诉/其他（也可传数字 1-5）")] string category = "",
            [Description("可选：页码，默认 1")] int pageNum = 1,
            [Description("可选：每页条数，默认 10，最多 50")] int pageSize = 10);
    }
}
