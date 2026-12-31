using System.ComponentModel;

namespace kevin.Domain.Share.Enums
{
    /// <summary>
    /// 优化建议处理状态
    /// </summary>
    public enum FeedbackStatus
    {
        [Description("提交成功")]
        Submitted = 1,
        [Description("处理中")]
        Processing = 2,
        [Description("已处理")]
        Handled = 3
    }
}
