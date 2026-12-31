using kevin.AI.AgentFramework.Dto;
using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using Kevin.log4Net;
using Repository.Database;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 用户月度 Token 额度服务
    /// <para>
    /// 额度按“租户 + 用户 + 月份”唯一：每月初由定时任务给所有用户颁发当月额度（按用户角色配置的额度取最高，未配置角色额度的用户沿用默认额度），
    /// 聊天完成后由聊天历史领域事件累加已用额度并写入使用明细。
    /// </para>
    /// </summary>
    public class AITokenQuotaService : BaseService, IAITokenQuotaService
    {
        /// <summary>
        /// 默认颁发额度：角色未配置额度时使用，默认 2 亿 Token，可在 appsettings 的 AITokenQuotaSetting:MonthlyQuota 调整
        /// </summary>
        public static long DefaultMonthlyQuota => AITokenQuotaSetting.Current.MonthlyQuota;

        /// <summary>
        /// 颁发任务每批处理的用户数，避免一次性加载全部用户
        /// </summary>
        private const int GrantBatchSize = 500;

        public IAIUserTokenQuotaRp AIUserTokenQuotaRp { get; set; }

        public IUserRp UserRp { get; set; }

        public IRoleRp RoleRp { get; set; }

        public IUserBindRoleRp UserBindRoleRp { get; set; }

        public AITokenQuotaService(IHttpContextAccessor httpContextAccessor, IAIUserTokenQuotaRp aiUserTokenQuotaRp, IUserRp userRp,
            IRoleRp roleRp, IUserBindRoleRp userBindRoleRp) : base(httpContextAccessor)
        {
            AIUserTokenQuotaRp = aiUserTokenQuotaRp;
            UserRp = userRp;
            RoleRp = roleRp;
            UserBindRoleRp = userBindRoleRp;
        }

        /// <summary>
        /// 按用户绑定角色解析月度额度：取已配置额度（>0）的角色中的最大值，都未配置时回退默认额度
        /// </summary>
        private async Task<long> ResolveUserMonthlyQuotaAsync(long userId)
        {
            var roleIds = await UserBindRoleRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.UserId == userId)
                .Select(t => t.RoleId)
                .ToListAsync();
            if (roleIds.Count == 0)
            {
                return DefaultMonthlyQuota;
            }
            var maxRoleQuota = await RoleRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && roleIds.Contains(t.Id) && t.MonthlyTokenQuota > 0)
                .MaxAsync(t => (long?)t.MonthlyTokenQuota);
            return maxRoleQuota ?? DefaultMonthlyQuota;
        }

        /// <summary>
        /// 按用户绑定角色解析月度额度（供无仓储上下文的领域事件兜底建账使用）：取已配置额度（>0）的角色中的最大值，都未配置时回退默认额度
        /// </summary>
        public static async Task<long> ResolveUserMonthlyQuotaAsync(KevinDbContext db, long userId)
        {
            var roleIds = await db.Set<TUserBindRole>()
                .Where(t => t.IsDelete == false && t.UserId == userId)
                .Select(t => t.RoleId)
                .ToListAsync(CancellationToken.None);
            if (roleIds.Count == 0)
            {
                return DefaultMonthlyQuota;
            }
            var maxRoleQuota = await db.Set<TRole>()
                .Where(t => t.IsDelete == false && roleIds.Contains(t.Id) && t.MonthlyTokenQuota > 0)
                .MaxAsync(t => (long?)t.MonthlyTokenQuota, CancellationToken.None);
            return maxRoleQuota ?? DefaultMonthlyQuota;
        }

        /// <summary>
        /// 按时间取额度月份（yyyyMM）
        /// </summary>
        public static int GetQuotaMonth(DateTime time)
        {
            return time.Year * 100 + time.Month;
        }

        public async Task<AIUserTokenQuotaDto> GetMyQuotaAsync()
        {
            var userId = CurrentUser.UserId;
            if (userId <= 0)
            {
                throw new UserFriendlyException("无法获取当前用户，请先登录");
            }
            var tenantId = CurrentUser.TenantId;
            var quotaMonth = GetQuotaMonth(DateTime.Now);
            var data = await AIUserTokenQuotaRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.UserId == userId && t.TenantId == tenantId && t.QuotaMonth == quotaMonth)
                .FirstOrDefaultAsync();

            // 当月记录还没颁发（月初任务未执行/新用户当月首登）时按其角色额度展示，不产生写库副作用
            var totalQuota = data?.TotalQuota ?? await ResolveUserMonthlyQuotaAsync(userId);
            var usedQuota = data?.UsedQuota ?? 0;
            return new AIUserTokenQuotaDto
            {
                UserId = userId,
                QuotaMonth = quotaMonth,
                TotalQuota = totalQuota,
                UsedQuota = usedQuota,
                RemainingQuota = Math.Max(0, totalQuota - usedQuota)
            };
        }

        public async Task EnsureQuotaAvailableAsync()
        {
            var userId = CurrentUser.UserId;
            // 无法识别当前用户（系统内部调用）时不拦截，避免影响非用户态流程
            if (userId <= 0)
            {
                return;
            }
            // 超级管理员不受月度 Token 额度管控
            if (CurrentUser.IsSuperAdmin)
            {
                return;
            }
            var tenantId = CurrentUser.TenantId;
            var quotaMonth = GetQuotaMonth(DateTime.Now);
            var data = await AIUserTokenQuotaRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.UserId == userId && t.TenantId == tenantId && t.QuotaMonth == quotaMonth)
                .FirstOrDefaultAsync();
            // 当月额度还没颁发（月初任务未执行/新用户首登）时按默认额度放行，由事件处理器兜底建账
            if (data == default)
            {
                return;
            }
            if (data.UsedQuota >= data.TotalQuota)
            {
                throw new UserFriendlyException($"本月 AI Token 额度已用完（已用 {FormatToken(data.UsedQuota)} / 总额度 {FormatToken(data.TotalQuota)}），额度将于每月 1 日自动重置，请下月再试。");
            }
        }

        /// <summary>
        /// 提示文案中的额度展示：亿/万，避免直接丢出一长串数字
        /// </summary>
        private static string FormatToken(long value)
        {
            if (value >= 100_000_000)
            {
                return $"{value / 100_000_000d:0.##} 亿";
            }
            if (value >= 10_000)
            {
                return $"{value / 10_000d:0.##} 万";
            }
            return value.ToString();
        }

        public async Task GrantMonthlyQuotaAsync()
        {
            var quotaMonth = GetQuotaMonth(DateTime.Now);
            var pageIndex = 0;
            var grantedCount = 0;
            while (true)
            {
                // 定时任务无登录用户，必须关闭租户与数据权限过滤，否则只能查到 0 个用户
                var users = await UserRp.Query(isTenant: false, isDataPer: false)
                    .Where(t => t.IsDelete == false)
                    .OrderBy(t => t.Id)
                    .Skip(pageIndex * GrantBatchSize)
                    .Take(GrantBatchSize)
                    .Select(t => new { t.Id, t.TenantId })
                    .ToListAsync();
                if (users.Count == 0)
                {
                    break;
                }

                var userIds = users.Select(t => t.Id).ToList();
                var existsUserIds = await AIUserTokenQuotaRp.Query(isTenant: false, isDataPer: false)
                    .Where(t => t.QuotaMonth == quotaMonth && userIds.Contains(t.UserId))
                    .Select(t => t.UserId)
                    .ToListAsync();

                // 批量加载本批用户的角色绑定与角色配置额度，避免逐个用户查库
                var (roleIdsByUserId, quotaByRoleId) = await LoadRoleQuotasAsync(userIds);

                var addList = users.Where(t => !existsUserIds.Contains(t.Id)).Select(t => new TAIUserTokenQuota
                {
                    Id = SnowflakeIdService.GetNextId(),
                    UserId = t.Id,
                    QuotaMonth = quotaMonth,
                    TotalQuota = ResolveBatchQuota(t.Id, roleIdsByUserId, quotaByRoleId),
                    UsedQuota = 0,
                    IsDelete = false,
                    CreateTime = DateTime.Now,
                    TenantId = t.TenantId
                }).ToList();
                if (addList.Count > 0)
                {
                    AIUserTokenQuotaRp.AddRange(addList);
                    await AIUserTokenQuotaRp.SaveChangesAsync();
                    grantedCount += addList.Count;
                }

                if (users.Count < GrantBatchSize)
                {
                    break;
                }
                pageIndex++;
            }
            LogHelper.logger.Info($"用户月度Token额度颁发完成：月份 {quotaMonth}，新增 {grantedCount} 条，未配置角色额度的用户按默认额度 {DefaultMonthlyQuota}");
        }

        /// <summary>
        /// 从已加载的角色额度解析单个用户的当月额度：取已配置角色中的最大值，都未配置时回退默认额度
        /// </summary>
        private static long ResolveBatchQuota(long userId, Dictionary<long, List<long>> roleIdsByUserId, Dictionary<long, long> quotaByRoleId)
        {
            if (roleIdsByUserId.TryGetValue(userId, out var roleIds))
            {
                var maxRoleQuota = roleIds.Where(quotaByRoleId.ContainsKey).Select(roleId => quotaByRoleId[roleId]).DefaultIfEmpty(0).Max();
                if (maxRoleQuota > 0)
                {
                    return maxRoleQuota;
                }
            }
            return DefaultMonthlyQuota;
        }

        /// <summary>
        /// 批量加载用户角色绑定与角色配置额度（仅取已配置额度 >0 的角色）
        /// </summary>
        private async Task<(Dictionary<long, List<long>> RoleIdsByUserId, Dictionary<long, long> QuotaByRoleId)> LoadRoleQuotasAsync(List<long> userIds)
        {
            var roleBindings = await UserBindRoleRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && userIds.Contains(t.UserId))
                .Select(t => new { t.UserId, t.RoleId })
                .ToListAsync();
            var roleIds = roleBindings.Select(t => t.RoleId).Distinct().ToList();
            var roleQuotas = roleIds.Count == 0
                ? new List<TRole>()
                : await RoleRp.Query(isTenant: false, isDataPer: false)
                    .Where(t => t.IsDelete == false && roleIds.Contains(t.Id) && t.MonthlyTokenQuota > 0)
                    .Select(t => new TRole { Id = t.Id, MonthlyTokenQuota = t.MonthlyTokenQuota })
                    .ToListAsync();
            var quotaByRoleId = roleQuotas.ToDictionary(t => t.Id, t => t.MonthlyTokenQuota);
            var roleIdsByUserId = roleBindings.GroupBy(t => t.UserId)
                .ToDictionary(g => g.Key, g => g.Select(t => t.RoleId).ToList());
            return (roleIdsByUserId, quotaByRoleId);
        }

        /// <summary>
        /// 当月已用额度对应的剩余额度（不小于 0）
        /// </summary>
        private static long CalcRemaining(long totalQuota, long usedQuota)
        {
            return Math.Max(0, totalQuota - usedQuota);
        }

        public async Task<dtoPageData<AIUserTokenQuotaPageDto>> GetCurrentMonthQuotaPageAsync(AIUserTokenQuotaPagePar par)
        {
            var tenantId = CurrentUser.TenantId;
            var quotaMonth = GetQuotaMonth(DateTime.Now);
            var pageSize = par.pageSize <= 0 ? 10 : Math.Min(par.pageSize, 100);
            var pageNum = par.pageNum <= 0 ? 1 : par.pageNum;
            var skip = (pageNum - 1) * pageSize;
            var keyword = par.searchKey?.Trim() ?? "";

            // 管理页展示当前租户全部未删除用户，搜索按用户名/昵称/手机号过滤
            var userQuery = UserRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.TenantId == tenantId);
            if (!string.IsNullOrEmpty(keyword))
            {
                userQuery = userQuery.Where(t =>
                    (t.Name != null && t.Name.Contains(keyword))
                    || (t.NickName != null && t.NickName.Contains(keyword))
                    || (t.Phone != null && t.Phone.Contains(keyword)));
            }

            var result = new dtoPageData<AIUserTokenQuotaPageDto>
            {
                pageNum = pageNum,
                pageSize = pageSize,
                searchKey = keyword,
                total = await userQuery.CountAsync()
            };
            if (result.total == 0)
            {
                return result;
            }

            // 按额度排序时先取筛选范围内全部用户算出当月额度，再内存排序分页
            var sortField = par.SortField;
            var sortDesc = string.Equals(par.SortOrder, "descend", StringComparison.OrdinalIgnoreCase);
            if (sortField == "totalQuota" || sortField == "usedQuota")
            {
                var allUsers = await LoadQuotaUsersAsync(userQuery, quotaMonth);
                var allDtos = await BuildCurrentMonthQuotaDtosAsync(allUsers, tenantId, quotaMonth);
                var sortedDtos = sortField == "totalQuota"
                    ? (sortDesc ? allDtos.OrderByDescending(t => t.TotalQuota) : allDtos.OrderBy(t => t.TotalQuota))
                    : (sortDesc ? allDtos.OrderByDescending(t => t.UsedQuota) : allDtos.OrderBy(t => t.UsedQuota));
                result.data = sortedDtos.ThenBy(t => t.UserId).Skip(skip).Take(pageSize).ToList();
                return result;
            }

            var users = await LoadQuotaUsersAsync(userQuery.OrderBy(t => t.Id).Skip(skip).Take(pageSize), quotaMonth);
            if (users.Count == 0)
            {
                return result;
            }
            result.data = await BuildCurrentMonthQuotaDtosAsync(users, tenantId, quotaMonth);
            return result;
        }

        /// <summary>
        /// 加载用户基础信息（额度字段待装配）
        /// </summary>
        private static Task<List<AIUserTokenQuotaPageDto>> LoadQuotaUsersAsync(IQueryable<TUser> query, int quotaMonth)
        {
            return query.Select(t => new AIUserTokenQuotaPageDto
            {
                UserId = t.Id,
                UserName = t.Name,
                NickName = t.NickName,
                Phone = t.Phone,
                QuotaMonth = quotaMonth
            }).ToListAsync();
        }

        /// <summary>
        /// 按用户顺序填充当月额度字段，未颁发记录的用户按角色额度/默认额度预估，不产生写库副作用
        /// </summary>
        private async Task<List<AIUserTokenQuotaPageDto>> BuildCurrentMonthQuotaDtosAsync(List<AIUserTokenQuotaPageDto> users, int tenantId, int quotaMonth)
        {
            var userIds = users.Select(t => t.UserId).ToList();
            var quotas = await AIUserTokenQuotaRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.TenantId == tenantId && t.QuotaMonth == quotaMonth && userIds.Contains(t.UserId))
                .Select(t => new { t.UserId, t.TotalQuota, t.UsedQuota, t.CreateTime })
                .ToListAsync();
            var quotaMap = quotas.ToDictionary(t => t.UserId);

            var (roleIdsByUserId, quotaByRoleId) = await LoadRoleQuotasAsync(userIds);
            foreach (var user in users)
            {
                if (quotaMap.TryGetValue(user.UserId, out var quota))
                {
                    user.TotalQuota = quota.TotalQuota;
                    user.UsedQuota = quota.UsedQuota;
                    user.RemainingQuota = CalcRemaining(quota.TotalQuota, quota.UsedQuota);
                    user.IsGranted = true;
                    user.GrantedTime = quota.CreateTime;
                    continue;
                }
                var totalQuota = ResolveBatchQuota(user.UserId, roleIdsByUserId, quotaByRoleId);
                user.TotalQuota = totalQuota;
                user.UsedQuota = 0;
                user.RemainingQuota = totalQuota;
                user.IsGranted = false;
            }
            return users;
        }

        public async Task<AIUserTokenQuotaPageDto> AdjustUserMonthlyQuotaAsync(AIUserTokenQuotaAdjustDto dto)
        {
            if (dto.UserId <= 0)
            {
                throw new UserFriendlyException("请选择要调整额度的用户");
            }
            if (dto.TotalQuota < 0)
            {
                throw new UserFriendlyException("额度不能小于 0");
            }
            var tenantId = CurrentUser.TenantId;
            var quotaMonth = GetQuotaMonth(DateTime.Now);
            var user = await UserRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.Id == dto.UserId && t.TenantId == tenantId)
                .Select(t => new { t.Id, t.Name, t.NickName, t.Phone })
                .FirstOrDefaultAsync();
            if (user == default)
            {
                throw new UserFriendlyException("用户不存在或不属于当前租户");
            }

            var data = await AIUserTokenQuotaRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.UserId == dto.UserId && t.TenantId == tenantId && t.QuotaMonth == quotaMonth)
                .Select(t => new { t.Id, t.TotalQuota, t.UsedQuota, t.CreateTime })
                .FirstOrDefaultAsync();

            if (data == default)
            {
                // 当月还没有记录（月初任务未执行/新用户）时直接补建当月额度
                var now = DateTime.Now;
                var entity = new TAIUserTokenQuota
                {
                    Id = SnowflakeIdService.GetNextId(),
                    UserId = dto.UserId,
                    QuotaMonth = quotaMonth,
                    TotalQuota = dto.TotalQuota,
                    UsedQuota = 0,
                    IsDelete = false,
                    CreateTime = now,
                    TenantId = tenantId
                };
                AIUserTokenQuotaRp.Add(entity);
                await AIUserTokenQuotaRp.SaveChangesAsync();
                return new AIUserTokenQuotaPageDto
                {
                    UserId = user.Id,
                    UserName = user.Name,
                    NickName = user.NickName,
                    Phone = user.Phone,
                    QuotaMonth = quotaMonth,
                    TotalQuota = dto.TotalQuota,
                    UsedQuota = 0,
                    RemainingQuota = dto.TotalQuota,
                    IsGranted = true,
                    GrantedTime = now
                };
            }

            if (dto.TotalQuota < data.UsedQuota)
            {
                throw new UserFriendlyException($"调整后的额度不能小于当月已用额度（{FormatToken(data.UsedQuota)}）");
            }

            // 仅更新总额度：用 ExecuteUpdate 直写库，避免实体 RowVersion 并发冲突影响本请求后续保存
            await AIUserTokenQuotaRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.Id == data.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.TotalQuota, dto.TotalQuota));

            LogHelper.logger.Info($"用户月度Token额度调整：月份 {quotaMonth}，用户 {dto.UserId}，总额度 {data.TotalQuota} -> {dto.TotalQuota}");

            return new AIUserTokenQuotaPageDto
            {
                UserId = user.Id,
                UserName = user.Name,
                NickName = user.NickName,
                Phone = user.Phone,
                QuotaMonth = quotaMonth,
                TotalQuota = dto.TotalQuota,
                UsedQuota = data.UsedQuota,
                RemainingQuota = CalcRemaining(dto.TotalQuota, data.UsedQuota),
                IsGranted = true,
                GrantedTime = data.CreateTime
            };
        }
    }
}
