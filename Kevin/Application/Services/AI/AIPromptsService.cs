using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;

namespace kevin.Application.Services.AI
{
    public class AIPromptsService : BaseService, IAIPromptsService
    {
        public IAIPromptsRp aIPromptsRp { get; set; }
        public AIPromptsService(IHttpContextAccessor _httpContextAccessor, IAIPromptsRp _aIPromptsRp) : base(_httpContextAccessor)
        {
            this.aIPromptsRp = _aIPromptsRp;
        }

        /// <summary>
        /// 获取ai提示词列表
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<dtoPageData<AIPromptsDto>> GetPageData(dtoPagePar<string> dtoPage)
        {
            var result = new dtoPageData<AIPromptsDto>();
            int skip = dtoPage.GetSkip();
            var data = aIPromptsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => (t.Name ?? "").Contains(dtoPage.searchKey) || (t.Description ?? "").Contains(dtoPage.searchKey));
            }
            if (dtoPage.StartTime != null)
            {
                var start = dtoPage.StartTime.Value;
                data = data.Where(t => t.CreateTime >= start);
            }
            if (dtoPage.EndTime != null)
            {
                var end = dtoPage.EndTime.Value;
                var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                data = data.Where(t => t.CreateTime < endExclusive);
            }
            if (dtoPage is dtoAIPromptsQuery query && !string.IsNullOrWhiteSpace(query.CreateUser))
            {
                var createUser = query.CreateUser;
                data = data.Where(t => t.CreateUser != null && (t.CreateUser.Name ?? "").Contains(createUser));
            }
            result.total = await data.CountAsync();
            var dbdata = await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPage.pageSize).Include(t => t.CreateUser).Include(t => t.UpdateUser).ToListAsync();
            result.data = dbdata.MapToList<TAIPrompts, AIPromptsDto>();
            result.data.ForEach(t =>
            {
                t.CreateUser = dbdata.FirstOrDefault(d => d.Id == t.Id)?.CreateUser?.Name;
                t.UpdateUser = dbdata.FirstOrDefault(d => d.Id == t.Id)?.UpdateUser?.Name;
            });
            return result;
        }

        /// <summary>
        /// 获取ai提示词
        /// </summary>
        /// <param name="id"></param> 
        /// <returns></returns> 
        public async Task<AIPromptsDto> GetDetails(long id)
        {
            var data = (await aIPromptsRp.Query(isDataPer: true).FirstOrDefaultAsync(t => t.IsDelete == false  && t.Id == id)).MapTo<AIPromptsDto>();
            if (data == default)
            {
                throw new UserFriendlyException("ai提示词数据不存在或已删除");
            }
            return data;
        }
        /// <summary>
        /// 获取ai提示词
        /// </summary>
        /// <param name="id"></param> 
        /// <returns></returns> 
        public async Task<AIPromptsDto> GetNoPerDetails(long id)
        {
            var data = (await aIPromptsRp.Query(isDataPer: false,isTenant:false).FirstOrDefaultAsync(t => t.IsDelete == false  && t.Id == id)).MapTo<AIPromptsDto>();
            if (data == default)
            {
                throw new UserFriendlyException("ai提示词数据不存在或已删除");
            }
            return data;
        }
        /// <summary>
        /// 获取ai提示词列表
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<List<AIPromptsDto>> GetALLList()
        {
            var result = new List<AIPromptsDto>();
            var data = aIPromptsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            result = (await data.OrderByDescending(x => x.CreateTime).ToListAsync()).MapToList<TAIPrompts, AIPromptsDto>();
            return result;
        }

        /// <summary>
        /// 编辑或添加ai提示词
        /// </summary>
        /// <param name="message"></param>
        /// <returns></returns>
        /// <exception cref="UserFriendlyException"></exception>
        public async Task<bool> AddEdit(AIPromptsDto par)
        {
            var isAdd = par.Id == default;
            if (!isAdd)
            {
                var msg = aIPromptsRp.Query().Where(t => t.IsDelete == false && t.Id == par.Id).FirstOrDefault();
                if (msg == default)
                {
                    isAdd = true;
                }
            }
            if (isAdd)
            {
                var add = par.MapTo<TAIPrompts>();
                add.Id = par.Id == default ? SnowflakeIdService.GetNextId() : par.Id;
                add.IsDelete = false;
                add.CreateTime = DateTime.Now;
                add.CreateUserId = CurrentUser.UserId;
                add.TenantId = CurrentUser.TenantId;
                aIPromptsRp.Add(add);
            }
            else
            {
                var msg = aIPromptsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == par.Id).FirstOrDefault();
                if (msg != default)
                {
                    msg.UpdateTime = DateTime.Now;
                    msg.UpdateUserId = CurrentUser.UserId;
                    msg.TenantId = CurrentUser.TenantId;
                    msg.Name = par.Name;
                    msg.Prompt = par.Prompt;
                    msg.Description = par.Description;
                }
                else
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }

            }
            await aIPromptsRp.SaveChangesAsync();

            return true;
        }

        /// <summary>
        /// 删除ai提示词
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        /// <exception cref="UserFriendlyException"></exception>
        public async Task<bool> Delete(long id)
        {
            var like = await aIPromptsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == id).FirstOrDefaultAsync();

            if (like != null)
            {
                like.IsDelete = true;
                like.DeleteTime = DateTime.Now;
                aIPromptsRp.SaveChangesWithSaveLog();
            }
            else
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            return true;
        }
    }
}
