using kevin.Domain.Entities.AI;
namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// IAIGroupChatsBindIdService
    /// </summary>
    public interface IAIGroupChatsBindIdService : IBaseService
    {
        Task<List<TAIGroupChatsBindId>> GetListByBindId(string aIGroupChatsId);
        Task<List<TAIGroupChatsBindId>> GetListById(List<string> bindIds);
        Task<bool> BatchAddIds(string Id, List<string> ids);
    }
}
