using kevin.Cache.Service;
using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;

namespace kevin.Application.Services.AI
{
    public class AIModelsService : BaseService, IAIModelsService
    {
        public IAIModelsRp aIModelsRp { get; set; }
        public ICacheService cacheService { get; set; }
        public AIModelsService(IHttpContextAccessor _httpContextAccessor, IAIModelsRp _aIModelsRp, ICacheService _cacheService) : base(_httpContextAccessor)
        {
            this.aIModelsRp = _aIModelsRp;
            this.cacheService = _cacheService;
        }

        /// <summary>
        /// 获取ai模型列表
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<dtoPageData<AIModelsDto>> GetPageData(dtoPagePar<string> dtoPage)
        {
            var result = new dtoPageData<AIModelsDto>();
            int skip = dtoPage.GetSkip();
            var data = aIModelsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => (t.ModelName ?? "").Contains(dtoPage.searchKey) || (t.ModelDescription ?? "").Contains(dtoPage.searchKey));
            }
            if (dtoPage is dtoAIModelsQuery query)
            {
                if (query.AIModelType.HasValue)
                {
                    var modelType = query.AIModelType.Value;
                    // AIModelType 为 [Flags]，按位匹配以包含组合类型（如 Chat|AudioUnderstanding）
                    data = data.Where(t => ((int)t.AIModelType & modelType) == modelType);
                }
                if (query.AIType.HasValue)
                {
                    var aiType = (AIType)query.AIType.Value;
                    data = data.Where(t => t.AIType == aiType);
                }
                if (!string.IsNullOrEmpty(query.CreateUser))
                {
                    data = data.Where(t => t.CreateUser != null && (t.CreateUser.Name ?? "").Contains(query.CreateUser));
                }
            }
            result.total = await data.CountAsync();
            var dbdata = await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPage.pageSize).Include(t => t.CreateUser).Include(t => t.UpdateUser).ToListAsync();
            result.data = dbdata.MapToList<TAIModels, AIModelsDto>();
            result.data.ForEach(t =>
            {
                t.CreateUser = dbdata.FirstOrDefault(d => d.Id == t.Id)?.CreateUser?.Name;
                t.UpdateUser = dbdata.FirstOrDefault(d => d.Id == t.Id)?.UpdateUser?.Name;
            });
            return result;
        }
        /// <summary>
        /// 获取ai模型
        /// </summary>
        /// <param name="id"></param> 
        /// <returns></returns> 
        public async Task<AIModelsDto> GetDetails(long id)
        {
            var data = (await aIModelsRp.Query(isDataPer: true).FirstOrDefaultAsync(t => t.IsDelete == false && t.Id == id)).MapTo<AIModelsDto>();
            if (data == default)
            {
                throw new UserFriendlyException("ai模型数据不存在或已删除");
            }
            return data;
        }

        /// <summary>
        /// 获取ai模型
        /// </summary>
        /// <param name="id"></param> 
        /// <returns></returns> 
        public async Task<AIModelsDto> GetNoPerDetails(long id)
        {
            var data = (await aIModelsRp.Query(isDataPer: false, isTenant: false).FirstOrDefaultAsync(t => t.IsDelete == false && t.Id == id)).MapTo<AIModelsDto>();
            if (data == default)
            {
                throw new UserFriendlyException("ai模型数据不存在或已删除");
            }
            return data;
        }

        /// <summary>
        /// 获取ai模型列表 无权限控制
        /// </summary>
        /// <param name="Type"></param> 
        /// <returns></returns> 
        public async Task<List<AIModelsDto>> GetNoPerALLList(int Type = 1)
        {
            var result = new List<AIModelsDto>();
            var data = aIModelsRp.Query(isDataPer: false, isTenant: false).Where(t => t.IsDelete == false && t.AIModelType == (AIModelType)Type);
            result = (await data.OrderByDescending(x => x.CreateTime).ToListAsync()).MapToList<TAIModels, AIModelsDto>();
            return result;
        }
        /// <summary>
        /// 获取ai模型列表
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<List<AIModelsDto>> GetALLList(int Type = 1)
        {
            var result = new List<AIModelsDto>();
            var data = aIModelsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.AIModelType == (AIModelType)Type);
            result = (await data.OrderByDescending(x => x.CreateTime).ToListAsync()).MapToList<TAIModels, AIModelsDto>();
             foreach (var item in result)
            {
                item.ModelKey = "";//清空key密钥
            }
            return result;
        }
        /// <summary>
        /// 编辑或添加ai模型
        /// </summary>
        /// <param name="par"></param>
        /// <returns></returns>
        /// <exception cref="UserFriendlyException"></exception>
        public async Task<bool> AddEdit(AIModelsDto par)
        {
            var isAdd = par.Id == default;
            if (!isAdd)
            {
                var msg = aIModelsRp.Query().Where(t => t.IsDelete == false && t.Id == par.Id).FirstOrDefault();
                if (msg == default)
                {
                    isAdd = true;
                }
            }
            if (isAdd)
            {
                var add = par.MapTo<TAIModels>();
                add.Id = par.Id == default ? SnowflakeIdService.GetNextId() : par.Id;
                add.IsDelete = false;
                add.CreateTime = DateTime.Now;
                add.CreateUserId = CurrentUser.UserId;
                add.TenantId = CurrentUser.TenantId;
                aIModelsRp.Add(add);
            }
            else
            {
                var msg = aIModelsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == par.Id).FirstOrDefault();
                if (msg != default)
                {
                    msg.UpdateTime = DateTime.Now;
                    msg.UpdateUserId = CurrentUser.UserId;
                    msg.TenantId = CurrentUser.TenantId;
                    msg.AIType = par.AIType;
                    msg.AIModelType = par.AIModelType;
                    msg.EndPoint = par.EndPoint;
                    msg.ModelName = par.ModelName;
                    msg.ModelKey = par.ModelKey;
                    msg.ModelDescription = par.ModelDescription;
                    msg.EmbeddingValueSize = par.EmbeddingValueSize;
                    msg.MaxAskPromptSize = par.MaxAskPromptSize;
                    msg.AnswerTokens = par.AnswerTokens;
                    msg.InputPricePerMillion = par.InputPricePerMillion;
                    msg.OutputPricePerMillion = par.OutputPricePerMillion;
                    msg.CachedInputPricePerMillion = par.CachedInputPricePerMillion;

                }
                else
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }

            }
            await aIModelsRp.SaveChangesAsync();
            RefreshTokenUsageSummaryCache();

            return true;
        }

        /// <summary>
        /// 模型名称/单价变更后提升 Token 统计汇总缓存版本号，让旧缓存立即失效
        /// </summary>
        private void RefreshTokenUsageSummaryCache()
        {
            try
            {
                cacheService.SetString("AITokenUsageSummaryVersion", Guid.NewGuid().ToString());
            }
            catch
            {
                // 缓存失效失败不影响模型保存
            }
        }

        /// <summary>
        /// 删除ai模型
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        /// <exception cref="UserFriendlyException"></exception>
        public async Task<bool> Delete(long id)
        {
            var like = await aIModelsRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == id).FirstOrDefaultAsync();

            if (like != null)
            {
                like.IsDelete = true;
                like.DeleteTime = DateTime.Now;
                aIModelsRp.SaveChangesWithSaveLog();
            }
            else
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            return true;
        }
    }
}
