namespace kevin.RepositorieRps.Repositories
{
    /// <summary>
    /// 优化建议反馈仓储实现
    /// </summary>
    public class FeedbackRp : Repository<TFeedback, long>, IFeedbackRp
    {
        public FeedbackRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
