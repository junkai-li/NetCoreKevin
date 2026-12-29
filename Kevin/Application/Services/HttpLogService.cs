namespace kevin.Application.Services
{
    public class HttpLogService : BaseService, IHttpLogService
    {
        public IHttpLogRp httpLogRp { get; set; }
        public HttpLogService(IHttpContextAccessor _httpContextAccessor, IHttpLogRp _httpLogRp) : base(_httpContextAccessor)
        {
            httpLogRp = _httpLogRp;
        }


        /// <summary>
        /// 获取操作日志
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<dtoPageData<HttpLogDto>> GetPageData(dtoPageData<HttpLogDto> dtoPage)
        {
            int skip = (dtoPage.pageNum - 1) * dtoPage.pageSize;
            var data = httpLogRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => (t.OperateRemark ?? "").Contains(dtoPage.searchKey)
                    || (t.OperateType ?? "").Contains(dtoPage.searchKey)
                    || (t.UserName ?? "").Contains(dtoPage.searchKey)
                    || (t.IP ?? "").Contains(dtoPage.searchKey)
                    || (t.HttpUrl ?? "").Contains(dtoPage.searchKey)
                    || (t.HttpAction ?? "").Contains(dtoPage.searchKey)
                    || (t.Device ?? "").Contains(dtoPage.searchKey));
            }
            if (dtoPage.StartTime.HasValue)
            {
                var start = dtoPage.StartTime.Value;
                data = data.Where(t => t.CreateTime >= start);
            }
            if (dtoPage.EndTime.HasValue)
            {
                var end = dtoPage.EndTime.Value;
                var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                data = data.Where(t => t.CreateTime < endExclusive);
            }
            if (dtoPage is dtoHttpLogQuery query)
            {
                if (!string.IsNullOrEmpty(query.UserName))
                {
                    data = data.Where(t => (t.UserName ?? "").Contains(query.UserName));
                }
                if (!string.IsNullOrEmpty(query.OperateType))
                {
                    data = data.Where(t => (t.OperateType ?? "").Contains(query.OperateType));
                }
                if (!string.IsNullOrEmpty(query.HttpMethod))
                {
                    data = data.Where(t => (t.HttpMethod ?? "") == query.HttpMethod);
                }
                if (!string.IsNullOrEmpty(query.Ip))
                {
                    data = data.Where(t => (t.IP ?? "").Contains(query.Ip));
                }
                if (!string.IsNullOrEmpty(query.HttpAction))
                {
                    data = data.Where(t => (t.HttpAction ?? "").Contains(query.HttpAction) || (t.HttpUrl ?? "").Contains(query.HttpAction));
                }
                if (!string.IsNullOrEmpty(query.HttpBody))
                {
                    data = data.Where(t => (t.HttpBody ?? "").Contains(query.HttpBody));
                }
                if (!string.IsNullOrEmpty(query.Device))
                {
                    data = data.Where(t => (t.Device ?? "").Contains(query.Device));
                }
            }
            dtoPage.total = await data.CountAsync();
            dtoPage.data = (await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPage.pageSize).ToListAsync()).MapToList<THttpLog, HttpLogDto>();
            return dtoPage;
        }


        public async Task<bool> Add(string operateType, string operateRemark)
        {
            return await httpLogRp.Add(operateType, operateRemark);
        }
    }
}
