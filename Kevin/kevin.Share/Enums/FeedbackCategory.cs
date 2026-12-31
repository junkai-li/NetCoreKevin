using System.ComponentModel;

namespace kevin.Domain.Share.Enums
{
    /// <summary>
    /// 优化建议反馈类别
    /// </summary>
    public enum FeedbackCategory
    {
        [Description("功能建议")]
        FeatureSuggestion = 1,
        [Description("优化建议")]
        Optimization = 2,
        [Description("问题反馈")]
        Issue = 3,
        [Description("投诉")]
        Complaint = 4,
        [Description("其他")]
        Other = 5
    }
}
