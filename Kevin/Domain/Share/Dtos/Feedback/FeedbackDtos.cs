using kevin.Domain.Share.Dtos.System;
using kevin.Domain.Share.Enums;

namespace kevin.Domain.Share.Dtos.Feedback
{
    /// <summary>
    /// 优化建议反馈行数据
    /// </summary>
    public class FeedbackDto
    {
        /// <summary>Id</summary>
        public long Id { get; set; }

        /// <summary>反馈类别</summary>
        public FeedbackCategory Category { get; set; }

        /// <summary>标题</summary>
        public string Title { get; set; } = "";

        /// <summary>内容</summary>
        public string Content { get; set; } = "";

        /// <summary>处理状态</summary>
        public FeedbackStatus Status { get; set; }

        /// <summary>管理员处理说明</summary>
        public string? HandleRemark { get; set; }

        /// <summary>处理人Id</summary>
        public long? HandleUserId { get; set; }

        /// <summary>处理时间</summary>
        public DateTime? HandleTime { get; set; }

        /// <summary>提交时间</summary>
        public DateTime CreateTime { get; set; }

        /// <summary>提交人Id</summary>
        public long CreateUserId { get; set; }

        /// <summary>提交人姓名</summary>
        public string? CreateUserName { get; set; }

        /// <summary>截图/视频附件</summary>
        public List<FileDto> Files { get; set; } = new List<FileDto>();
    }

    /// <summary>
    /// 提交优化建议入参
    /// </summary>
    public class FeedbackAddDto
    {
        /// <summary>Id（上传附件前预生成的雪花Id，为0时由后端生成）</summary>
        public long Id { get; set; }

        /// <summary>反馈类别</summary>
        public FeedbackCategory Category { get; set; }

        /// <summary>标题</summary>
        public string Title { get; set; } = "";

        /// <summary>内容</summary>
        public string Content { get; set; } = "";
    }

    /// <summary>
    /// 处理优化建议入参
    /// </summary>
    public class FeedbackHandleDto
    {
        /// <summary>优化建议Id</summary>
        public long Id { get; set; }

        /// <summary>处理状态</summary>
        public FeedbackStatus Status { get; set; }

        /// <summary>处理说明</summary>
        public string? HandleRemark { get; set; }
    }

    /// <summary>
    /// 优化建议分页参数
    /// </summary>
    public class FeedbackPagePar : dtoPagePar<string>
    {
        /// <summary>按类别筛选（为空不过滤）</summary>
        public FeedbackCategory? Category { get; set; }

        /// <summary>按状态筛选（为空不过滤）</summary>
        public FeedbackStatus? Status { get; set; }
    }
}
