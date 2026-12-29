namespace kevin.Application.Services
{
    public class OSLogService : BaseService, IOSLogService
    {
        public IOSLogRp osLogRp { get; set; }
        public OSLogService(IHttpContextAccessor _httpContextAccessor, IOSLogRp _osLogRp) : base(_httpContextAccessor)
        {
            osLogRp = _osLogRp;
        }
        /// <summary>
        /// 获取变动日志分页数据
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<dtoPageData<OSLogDto>> GetPageData(dtoPageData<OSLogDto> dtoPage)
        {
            int skip = (dtoPage.pageNum - 1) * dtoPage.pageSize;
            var data = osLogRp.Query(isDataPer: true).Where(t => t.IsDelete == false);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => (t.Content ?? "").Contains(dtoPage.searchKey) || (t.Sign ?? "").Contains(dtoPage.searchKey) || (t.Table ?? "").Contains(dtoPage.searchKey) || (t.TableId.ToString() ?? "").Contains(dtoPage.searchKey));
            }
            if (!string.IsNullOrEmpty(dtoPage.sign))
            {
                data = data.Where(t => (t.Sign ?? "").Contains(dtoPage.sign));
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
            if (dtoPage is dtoOSLogQuery query)
            {
                if (!string.IsNullOrEmpty(query.Table))
                {
                    data = data.Where(t => (t.Table ?? "").Contains(query.Table));
                }
                if (!string.IsNullOrEmpty(query.ActionUserName))
                {
                    data = data.Where(t => t.ActionUser != null && (t.ActionUser.Name ?? "").Contains(query.ActionUserName));
                }
                if (!string.IsNullOrEmpty(query.Ip))
                {
                    data = data.Where(t => (t.IpAddress ?? "").Contains(query.Ip));
                }
                if (!string.IsNullOrEmpty(query.DeviceMark))
                {
                    data = data.Where(t => (t.DeviceMark ?? "").Contains(query.DeviceMark));
                }
            }
            dtoPage.total = await data.CountAsync();
            var list = (await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPage.pageSize).Include(t => t.ActionUser).ToListAsync());
            dtoPage.data = list.MapToList<TOSLog, OSLogDto>();
            foreach (var item in dtoPage.data)
            {
                var listitem = list.Where(t => t.Id == item.Id).FirstOrDefault();
                if (listitem != default)
                {
                    item.ActionUserName = listitem.ActionUser != null ? listitem.ActionUser.Name : "";
                }
            }
            return dtoPage;
        }
    }
}
