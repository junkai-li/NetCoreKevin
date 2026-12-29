using kevin.Domain.BaseDatas;
using kevin.Share.Dtos.System;

namespace kevin.Application.Services
{
    public class RoleService : BaseService, IRoleService
    {
        public IRoleRp RoleRp { get; set; }
        public RoleService(IHttpContextAccessor _httpContextAccessor, IRoleRp roleRp) : base(_httpContextAccessor)
        {
            RoleRp = roleRp;
        }

        /// <summary>
        /// 获取用户角色列表信息
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<dtoPageData<dtoRole>> GetRolePage(dtoPageData<dtoRole> dtoPage)
        {
            int skip = (dtoPage.pageNum - 1) * dtoPage.pageSize;
            var data = RoleRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => (t.Name ?? "").Contains(dtoPage.searchKey) || (t.Remarks ?? "").Contains(dtoPage.searchKey));
            }
            dtoPage.total = await data.CountAsync();
            dtoPage.data = await data.Skip(skip).Take(dtoPage.pageSize).OrderByDescending(x => x.CreateTime).Select(t => new dtoRole
            {
                Id = t.Id,
                Name = t.Name ?? "",
                Remarks = t.Remarks ?? "",
                MonthlyTokenQuota = t.MonthlyTokenQuota,
                CreateTime = t.CreateTime
            }).ToListAsync();

            return dtoPage;
        }
        public async Task<bool> AddEidt(dtoRole dtoRole)
        {
            if (dtoRole != default)
            {
                if (dtoRole.Id == default || dtoRole.Id == default)
                {
                    var add = new TRole
                    {
                        Id = SnowflakeIdService.GetNextId(),
                        Name = dtoRole.Name,
                        Remarks = dtoRole.Remarks,
                        MonthlyTokenQuota = dtoRole.MonthlyTokenQuota < 0 ? 0 : dtoRole.MonthlyTokenQuota,
                        CreateTime = DateTime.Now,
                        TenantId = CurrentUser.TenantId,
                        IsDelete = false
                    };
                    RoleRp.Add(add);
                    await RoleRp.SaveChangesAsync();
                    return true;
                }
                else
                {
                    var edit = RoleRp.FirstOrDefault(t => t.Id == dtoRole.Id && t.IsDelete == false);
                    if (edit != default)
                    {
                        edit.Name = dtoRole.Name;
                        edit.Remarks = dtoRole.Remarks;
                        edit.MonthlyTokenQuota = dtoRole.MonthlyTokenQuota < 0 ? 0 : dtoRole.MonthlyTokenQuota;
                        RoleRp.Update(edit);
                        return RoleRp.SaveChangesWithSaveLog() > 0;
                    }
                    else
                    {
                        throw new UserFriendlyException("角色不存在");
                    }
                }
            }
            return false;
        }

        public async Task<bool> DeleteRole(long roleId)
        {
            if (TRoleBaseData.TRoles.Where(t => t.Id == roleId).FirstOrDefault() != default)
            {
                throw new UserFriendlyException("种子数据不能删除");
            }
            var delete = await RoleRp.Query().FirstOrDefaultAsync(t => t.Id == roleId && t.IsDelete == false);
            if (delete != default)
            {
                delete.IsDelete = true;
                delete.DeleteTime = DateTime.Now;
                RoleRp.Update(delete);
                return (RoleRp.SaveChangesWithSaveLog()) > 0;
            }
            return false;
        }

        public async Task<List<dtoRole>> GetAllRoles()
        {
            return await RoleRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId).Select(t => new dtoRole
            {
                Id = t.Id,
                Name = t.Name ?? "",
                Remarks = t.Remarks ?? "",
                MonthlyTokenQuota = t.MonthlyTokenQuota,
                CreateTime = t.CreateTime
            }).ToListAsync();
        }

        public async Task<dtoRole> GetRoleById(long roleId)
        {
            return await RoleRp.Query().Where(t => t.Id == roleId && t.IsDelete == false).Select(t => new dtoRole
            {
                Id = t.Id,
                Name = t.Name ?? "",
                Remarks = t.Remarks ?? "",
                MonthlyTokenQuota = t.MonthlyTokenQuota,
                CreateTime = t.CreateTime
            }).FirstAsync();
        }
    }
}
