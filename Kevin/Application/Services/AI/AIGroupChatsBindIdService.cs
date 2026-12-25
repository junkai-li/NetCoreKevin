using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// AIGroupChatsBindId服务接口
    /// </summary>
    public class AIGroupChatsBindIdService : BaseService, IAIGroupChatsBindIdService
    {
        public IAIGroupChatsBindIdRp AIGroupChatsBindIdRp { get; set; }

        public AIGroupChatsBindIdService(IHttpContextAccessor _httpContextAccessor, IAIGroupChatsBindIdRp _AIGroupChatsBindIdRp) : base(_httpContextAccessor)
        {
            this.AIGroupChatsBindIdRp = _AIGroupChatsBindIdRp;
        }

        public async Task<List<TAIGroupChatsBindId>> GetListByBindId(string aIGroupChatsId)
        {
            return await AIGroupChatsBindIdRp.Query(isDataPer: false, isTenant: false).Where(t => t.IsDelete == false && t.TAIGroupChatsId == aIGroupChatsId.ToTryInt64()).ToListAsync();
        }

        public async Task<List<TAIGroupChatsBindId>> GetListById(List<string> bindIds)
        {
            return await AIGroupChatsBindIdRp.Query().Where(t => t.IsDelete == false && bindIds.Contains(t.BindId)).ToListAsync();
        }

        public async Task<bool> BatchAddIds(string Id, List<string> ids)
        {
            var data = await AIGroupChatsBindIdRp.Query().Where(t => t.IsDelete == false && t.TAIGroupChatsId == Id.ToTryInt64()).ToListAsync();
            var addItems = new List<TAIGroupChatsBindId>();
            foreach (var item in data)
            {
                if (!ids.Contains(item.BindId))
                {
                    item.IsDelete = true;
                    item.DeleteTime = DateTime.Now;
                    item.DeleteUserId = CurrentUser.UserId;
                }
                else
                {
                    ids.Remove(item.BindId);
                }
            }
            foreach (var item in ids)
            {
                addItems.Add(new TAIGroupChatsBindId
                {
                    Id = SnowflakeIdService.GetNextId(),
                    TAIGroupChatsId = Id.ToTryInt64(),
                    BindId = item,
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    CreateUserId = CurrentUser.UserId,
                    TenantId = CurrentUser.TenantId
                });
            }
            if (addItems.Count > 0)
            {
                AIGroupChatsBindIdRp.AddRange(addItems);
            }
            await AIGroupChatsBindIdRp.SaveChangesAsync();
            return true;
        }
    }
}
