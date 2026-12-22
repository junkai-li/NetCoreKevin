using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories.AI;

namespace Kevin.RepositorieRps.Repositories.AI
{
    /// <summary>
    /// AI 自动任务执行记录仓储实现
    /// </summary>
    public class TAITaskRunLogRp : Repository<TAITaskRunLog, long>, IAITaskRunLogRp
    {
        public TAITaskRunLogRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
