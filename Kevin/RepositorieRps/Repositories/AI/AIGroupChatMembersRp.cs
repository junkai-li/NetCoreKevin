using kevin.Domain.Entities.AI;

namespace kevin.Domain.Interfaces.IRepositories
{
    public class AIGroupChatMembersRp : Repository<TAIGroupChatMembers, long>, IAIGroupChatMembersRp
    {
        public AIGroupChatMembersRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
