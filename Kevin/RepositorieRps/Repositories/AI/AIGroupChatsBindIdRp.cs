using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories.AI;
namespace Kevin.RepositorieRps.Repositories.AI
{
    /// <summary>
    /// AIGroupChatsBindId仓储实现接口
    /// </summary>

    public class AIGroupChatsBindIdRp : Repository<TAIGroupChatsBindId, long>, IAIGroupChatsBindIdRp
    {
        public AIGroupChatsBindIdRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
