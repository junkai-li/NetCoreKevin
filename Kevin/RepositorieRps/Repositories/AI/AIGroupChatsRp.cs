using kevin.Domain.Entities.AI;

namespace kevin.Domain.Interfaces.IRepositories
{
    public class AIGroupChatsRp : Repository<TAIGroupChats, long>, IAIGroupChatsRp
    {
        public AIGroupChatsRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
