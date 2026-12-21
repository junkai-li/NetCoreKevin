using kevin.Domain.Entities.AI;

namespace kevin.Domain.Interfaces.IRepositories
{
    public class AIChatPlanRp : Repository<TAIChatPlan, long>, IAIChatPlanRp
    {
        public AIChatPlanRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
