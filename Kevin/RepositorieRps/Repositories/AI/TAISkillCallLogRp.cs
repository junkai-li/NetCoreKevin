using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories.AI;

namespace Kevin.RepositorieRps.Repositories.AI
{
    /// <summary>
    /// AI 技能调用日志仓储实现
    /// </summary>
    public class TAISkillCallLogRp : Repository<TAISkillCallLog, long>, IAISkillCallLogRp
    {
        public TAISkillCallLogRp(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }
    }
}
