using kevin.Domain.Entities.AI;

namespace kevin.Domain.Interfaces.IRepositories
{
    public class AIChatPlanTodoRp : Repository<TAIChatPlanTodo, long>, IAIChatPlanTodoRp
    {
        public AIChatPlanTodoRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
