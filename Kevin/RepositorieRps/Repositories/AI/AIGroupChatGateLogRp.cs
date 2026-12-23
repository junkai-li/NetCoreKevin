using kevin.Domain.Entities.AI;

namespace kevin.Domain.Interfaces.IRepositories
{
    public class AIGroupChatGateLogRp : Repository<TAIGroupChatGateLog, long>, IAIGroupChatGateLogRp
    {
        public AIGroupChatGateLogRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
