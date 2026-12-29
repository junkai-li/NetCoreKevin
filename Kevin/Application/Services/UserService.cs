using kevin.AI.AgentFramework.Interfaces;
using kevin.Domain.Configuration;
using kevin.Domain.Interfaces.IServices.Organizational;
using kevin.Domain.Share.Dtos.Organizational;
using kevin.Domain.Share.Dtos.User;
using kevin.Permission.Interfaces;
using kevin.Permission.Permission.Enums;
using kevin.Share.Dtos.System;
using Kevin.Authentication.Jwt.Dto;
using Kevin.Authentication.Jwt.IService;
using Kevin.Common.Helper;

namespace kevin.Application
{
    public class UserService : BaseService, IUserService
    {
        public IUserRp userRp { get; set; }
        public IWeiXinKeyRp weiXinKeyRp { get; set; }
        public IFileRp fileRp { get; set; }

        public IRoleRp roleRp { get; set; }

        public IUserBindRoleRp userBindRoleRp { get; set; }

        public IPositionService positionService { get; set; }

        public IDepartmentService departmentService { get; set; }

        public IUserInfoRp userInfoRp { get; set; }

        public IUserBindPositionRp userBindPositionRp { get; set; }

        public IKevinPermissionService permissionService { get; set; }

        public ITokenService tokenService { get; set; }

        public IDictionaryService dictionaryService { get; set; }

        private readonly IAIShareInfoService aIShareInfoService;
        public UserService(IHttpContextAccessor _httpContextAccessor, IUserRp _userRp, IWeiXinKeyRp _weiXinKeyRp, IFileRp _IFileRp, IRoleRp _IRoleRp,
            IUserBindRoleRp userBindRoleRp, IPositionService _positionService,
            IUserBindPositionRp _userBindPositionRp, IDepartmentService _departmentService, IUserInfoRp _userInfoRp, 
            IKevinPermissionService _permissionService, ITokenService tokenService, IDictionaryService _dictionaryService, IAIShareInfoService _aIShareInfoService) : base(_httpContextAccessor)
        {
            userRp = _userRp;
            weiXinKeyRp = _weiXinKeyRp;
            fileRp = _IFileRp;
            roleRp = _IRoleRp;
            this.userBindRoleRp = userBindRoleRp;
            this.positionService = _positionService;
            this.userBindPositionRp = _userBindPositionRp;
            this.departmentService = _departmentService;
            this.userInfoRp = _userInfoRp;
            this.permissionService = _permissionService;
            this.tokenService = tokenService;
            this.dictionaryService = _dictionaryService;
            this.aIShareInfoService = _aIShareInfoService;
        }


        /// <summary>
        /// 通过短信验证码修改账户手机号
        /// </summary>
        /// <param name="keyValue">key 为新手机号，value 为短信验证码</param>
        /// <returns></returns>
        public bool EditUserPhoneBySms(dtoKeyValue keyValue)
        {
            if (Web.Auth.AuthorizeAction.SmsVerifyPhone(keyValue))
            {
                var userId = CurrentUser.UserId;
                string phone = keyValue.Key?.ToString() ?? "";
                var checkPhone = userRp.Query().Where(t => t.Id != userId && t.Phone == phone).Count();
                var user = userRp.Query().Where(t => t.Id == userId).FirstOrDefault();
                var isMergeUser = false;
                if (user != default)
                {
                    if (isMergeUser)
                    {
                        //获取目标手机号绑定的账户ID
                        var phoneUserId = userRp.Query().Where(t => t.Phone == phone).Select(t => t.Id).FirstOrDefault();
                        user.Phone = phone;
                        userRp.SaveChanges();

                        //如果目标手机号绑定用户，则进行数据合并动作
                        if (phoneUserId != default)
                        {
                            //将手机号对应的用户移除，合并数据到新的账号
                            //Common.DBHelper.MergeUser(phoneUserId, user.Id);
                        }
                        return true;
                    }
                    else
                    {
                        if (checkPhone == 0)
                        {
                            user.Phone = phone;
                            userRp.SaveChanges();
                            return true;
                        }
                        else
                        {
                            throw new UserFriendlyException("User.EditUserPhoneBySms.'The target mobile number has been bound by another account");
                        }
                    }
                }
                throw new UserFriendlyException("登录用户不存在");

            }
            else
            {
                throw new UserFriendlyException("User.EditUserPhoneBySms.'Error in SMS verification code'");
            }
        }

        /// <summary>
        /// 通过 UserId 获取用户信息 
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <returns></returns>
        public async Task<dtoUser> GetUser(long userId)
        {
            if (userId == default)
            {
                userId = CurrentUser?.UserId ?? 0;
            }
            return await GetSysUserWhereId(userId);
        }

        /// <summary>
        /// 超级管理员切换登录到指定用户账号（代登录），返回该账号的访问Token
        /// </summary>
        /// <param name="userId">被切换的用户Id</param>
        /// <returns></returns>
        public async Task<string> SwitchLoginUser(long userId)
        {
            if (!CurrentUser.IsSuperAdmin)
            {
                throw new UserFriendlyException("仅超级管理员可以切换登录账号");
            }
            var operatorIsSuperAdmin = await userRp.Query().Where(t => t.Id == CurrentUser.UserId && t.IsDelete == false).Select(t => t.IsSuperAdmin).FirstOrDefaultAsync();
            if (!operatorIsSuperAdmin)
            {
                throw new UserFriendlyException("仅超级管理员可以切换登录账号");
            }
            var user = await userRp.Query().Where(t => t.Id == userId && t.IsDelete == false).FirstOrDefaultAsync();
            if (user == default)
            {
                throw new UserFriendlyException("待切换的用户不存在");
            }
            if (!user.Status)
            {
                throw new UserFriendlyException("待切换的用户已被禁用");
            }
            if (user.Id == CurrentUser.UserId)
            {
                throw new UserFriendlyException("已是当前登录账号，无需切换");
            }
            var accessToken = tokenService.GenerateAccessToken(new UserDto
            {
                Id = user.Id.ToString(),
                Name = user.Name ?? "",
                IsSuperAdmin = user.IsSuperAdmin,
                Password = "",
                Phone = user.Phone ?? "",
                CreatedTime = user.CreateTime,
                TenantId = user.TenantId,
            });
            return accessToken ?? "获取AccessToken失败";
        }

        /// <summary>
        /// AI 相关接口：获取当前登录用户信息（含 AIShareInfo），供AI 功能使用
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <returns></returns>
        public async Task<dtoUser> GetAICurrentUserInfo()
        {
            // 自动任务（Hangfire 后台）无 HttpContext：CurrentUser 对象非 null 但 UserId 恒为 0（读不到 Claims），
            // ?? 只对 null 生效不会回退，必须显式判断 > 0 后回退到 ShareInfo（RunTask 已用任务创建时落库的 taskdata InitData，含 UserId）
            var userId = CurrentUser?.UserId ?? 0;
            if (userId <= 0)
            {
                userId = aIShareInfoService.GetData()?.UserId ?? 0;
            }
            return await GetSysUserWhereId(userId);
        }


        /// <summary>
        /// 通过 UserId 获取用户信息 
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <returns></returns>
        public async Task<dtoUser> GetCurrentUserInfo()
        {
            return await GetSysUserWhereId(CurrentUser?.UserId ?? 0);
        }

        /// <summary>
        /// 登录用户信息
        /// </summary>
        /// <param name="name"></param>
        /// <param name="pwd"></param>
        /// <param name="tenantId">租户id</param>
        /// <returns></returns>
        public dtoUser LoginUser(string name, string pwd, Int32 tenantId, string passwordHash)
        {
            // 1. 先按 Name/Phone + TenantId 查实体（区分账号不存在与密码错误）
            var entity = userRp.Query().Where(t => (t.Name == name || t.Phone == name) && t.IsDelete == false && t.TenantId == tenantId).FirstOrDefault();
            if (entity == null)
            {
                throw new UserFriendlyException("账户或密码错误");
            }

            // 2. 检查账号锁定（超管不豁免）
            if (entity.LockoutEnd != null && entity.LockoutEnd > DateTime.Now)
            {
                throw new UserFriendlyException("账号已被锁定，请稍后再试");
            }

            // 3. 校验密码
            bool passwordValid;
            if (!string.IsNullOrEmpty(passwordHash))
            {
                passwordValid = entity.PasswordHash == passwordHash;
            }
            else
            {
                passwordValid = entity.ValidatePassword(pwd);
            }

            if (!passwordValid)
            {
                // 密码错误：累计失败次数，达到阈值锁定账号
                entity.FailedCount++;
                int accountFailedCount = GetAccountFailedCount();
                int accountLockMinutes = GetAccountLockMinutes();
                if (entity.FailedCount > accountFailedCount)
                {
                    entity.LockoutEnd = DateTime.Now.AddMinutes(accountLockMinutes);
                    // 保留 FailedCount 累计值用于展示，仅在登录成功时归零
                }
                userRp.SaveChanges();
                throw new UserFriendlyException("账户或密码错误");
            }

            // 4. 密码正确：先构造 dtoUser 并校验账号状态（R-01 修复：必须映射 Status，
            //    否则 dtoUser.Status 默认 true 导致禁用账号也能通过 LoginUserCheck）。
            //    状态校验前移到落库之前：禁用账号不刷新 RecentLoginTime、不清失败计数、不触发 SaveChanges。
            var user = new dtoUser
            {
                Name = entity.Name,
                NickName = entity.NickName,
                Phone = entity.Phone,
                Email = entity.Email,
                CreateTime = entity.CreateTime,
                Id = entity.Id,
                IsSuperAdmin = entity.IsSuperAdmin,
                TenantId = entity.TenantId,
                Status = entity.Status,
            };
            user.LoginUserCheck();

            var now = DateTime.Now;
            entity.FailedCount = 0;
            entity.LockoutEnd = null;
            entity.RecentLoginTime = now;
            entity.UpdateTime = now;
            // 四项变更同一次提交，避免"计数已清但时间未写"的中间态
            userRp.SaveChanges();

            var roleData = userBindRoleRp.Query().Where(t => t.UserId == user.Id && t.IsDelete == false).Include(u => u.Role).ToList();
            user.Roles = roleData.Where(r => r.Role != default).Select(r => new dtoRole { Id = r.RoleId, Name = r.Role?.Name ?? "", Remarks = r.Role?.Remarks ?? "", CreateTime = r.Role?.CreateTime ?? DateTime.Now }).ToList();
            return user;
        }

        /// <summary>
        /// 读取账号最大失败次数，配置缺失时回退默认 5
        /// </summary>
        private int GetAccountFailedCount()
        {
            var value = dictionaryService.GetValueByKey("LoginSecurity", "AccountFailedCount");
            return int.TryParse(value, out var n) ? n : 5;
        }

        /// <summary>
        /// 读取账号锁定时长（分钟），配置缺失时回退默认 15
        /// </summary>
        private int GetAccountLockMinutes()
        {
            var value = dictionaryService.GetValueByKey("LoginSecurity", "AccountLockMinutes");
            return int.TryParse(value, out var n) ? n : 15;
        }

        /// <summary>
        /// 读取密码复杂度正则，配置缺失时返回 null（走 ChangePassword 内置默认）
        /// </summary>
        private string? GetPasswordRegex()
        {
            return dictionaryService.GetValueByKey("LoginSecurity", "PasswordRegex");
        }

        /// <summary>
        /// 获取微信小程序OpenId
        /// </summary>
        /// <param name="weixinkeyid">微信配置密钥ID</param>
        /// <param name="code">微信临时code</param>
        /// <returns>openid,userid</returns>
        /// <remarks>传入租户ID和微信临时 code 获取 openid，如果 openid 在系统有中对应用户，则一并返回用户的ID值，否则用户ID值为空</remarks>
        public string GetWeiXinMiniAppOpenId(long weixinkeyid, string code)
        {
            var weixinkey = weiXinKeyRp.Query().Where(t => t.Id == weixinkeyid).FirstOrDefault();
            if (weixinkey != default)
            {
                var weiXinHelper = new Web.Libraries.WeiXin.MiniApp.WeiXinHelper(weixinkey.WxAppId, weixinkey.WxAppSecret);

                var wxinfo = weiXinHelper.GetOpenIdAndSessionKey(code);
                string openid = wxinfo.openid;
                return openid;
            }


            return "";
        }

        /// <summary>
        /// 通过短信验证码修改账户密码</summary>
        /// <param name="keyValue">key为新密码，value为短信验证码</param>
        /// <returns></returns> 
        public bool EditUserPassWordBySms(dtoKeyValue keyValue)
        {
            var userId = CurrentUser.UserId;
            var user = userRp.Query().Where(t => t.Id == userId).FirstOrDefault();
            if (user != default && keyValue.Value != default && keyValue.Key != default)
            {
                string phone = user.Phone ?? "";

                string smsCode = keyValue.Value.ToString() ?? "";

                var checkSms = Web.Auth.AuthorizeAction.SmsVerifyPhone(new dtoKeyValue { Key = phone, Value = smsCode });

                if (checkSms)
                {
                    string password = keyValue.Key.ToString() ?? "";

                    if (!string.IsNullOrEmpty(password))
                    {
                        if (user != default)
                        {
                            user.ChangePassword(password, GetPasswordRegex());
                            userRp.SaveChanges();
                            // 改密后吊销该用户全部登录凭证，旧 token 立即失效
                            tokenService.RevokeUserTokens(user.Id.ToString());
                        }
                        return true;
                    }
                    else
                    {
                        throw new UserFriendlyException("User.EditUserPassWordBySms.'New password is not allowed to be empty'");
                    }
                }
                else
                {
                    throw new UserFriendlyException("User.EditUserPassWordBySms.'Error in SMS verification code''");
                }
            }
            throw new UserFriendlyException("用户不存在");

        }
        /// <summary>
        /// 获取小程序用户列表信息
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public dtoPageData<dtoUser> GetUserList(dtoPageData<dtoUser> dtoPage)
        {
            int skip = (dtoPage.pageNum - 1) * dtoPage.pageSize;
            var data = userRp.Query().Where(t => t.IsDelete == false && t.IsSystem == false);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => (t.Name ?? "").Contains(dtoPage.searchKey) || (t.Phone ?? "").Contains(dtoPage.searchKey));
            }
            dtoPage.total = data.Count();
            dtoPage.data = data.OrderByDescending(t => t.CreateTime).Skip(skip).Take(dtoPage.pageSize).Select(t => new dtoUser
            {
                Id = t.Id,
                Name = t.Name,
                Phone = t.Phone,
                HeadImgs = fileRp.Query(true, false).Where(f => f.Table == "TUser" && f.IsDelete == false && f.Sign == "head" && f.TableId == t.Id.ToString()).OrderByDescending(x => x.CreateTime).Select(f => new dtoKeyValue
                {
                    Key = f.Id,
                    Value = f.Url ?? ""
                }).Take(1).ToList(),
                FailedCount = t.FailedCount,
                LockoutEnd = t.LockoutEnd,
                CreateTime = t.CreateTime
            }).ToList();

            return dtoPage;
        }

        /// <summary>
        /// 获取系统用户列表信息
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public async Task<dtoPageData<dtoUser>> GetSysUserList(dtoPagePar<dtoUserPar> par)
        {
            var dtoPage = new dtoPageData<dtoUser>();
            int skip = (par.pageNum - 1) * par.pageSize;
            var data = userRp.Query().Where(t => t.IsDelete == false && t.IsSystem == true);
            if (!string.IsNullOrEmpty(par.searchKey))
            {
                data = data.Where(t => ((t.Name ?? "") ?? "").Contains(par.searchKey) || (t.Phone ?? "").Contains(par.searchKey) || (t.NickName ?? "").Contains(par.searchKey) || (t.Email ?? "").Contains(par.searchKey));
            }
            if (par.Parameter?.PositionId > 0)
            {
                //获取当前岗位下所有USERID
                var ids = positionService.GetChildUserIds(par.Parameter.PositionId);
                data = data.Where(t => ids.Contains(t.Id));
            }
            if (par.Parameter?.DepartmentId > 0)
            {
                //获取当前岗位下所有USERID
                var ids = departmentService.GetDepartmentChildUserIds(par.Parameter.DepartmentId);
                data = data.Where(t => ids.Contains(t.Id));
            }
            if (par.Parameter?.Status != null)
            {
                var status = par.Parameter.Status.Value;
                data = data.Where(t => t.Status == status);
            }
            if (par.Parameter?.RoleId > 0)
            {
                var roleId = par.Parameter.RoleId.Value;
                var roleUserQuery = userBindRoleRp.Query(isTenant: true, isDataPer: false);
                data = data.Where(t => roleUserQuery.Any(r => r.IsDelete == false && r.RoleId == roleId && r.UserId == t.Id));
            }
            if (par.Parameter?.IsSuperAdmin != null)
            {
                var isSuperAdmin = par.Parameter.IsSuperAdmin.Value;
                data = data.Where(t => t.IsSuperAdmin == isSuperAdmin);
            }
            if (par.Parameter?.IsLocked != null)
            {
                var now = DateTime.Now;
                data = par.Parameter.IsLocked.Value
                    ? data.Where(t => t.LockoutEnd != null && t.LockoutEnd > now)
                    : data.Where(t => t.LockoutEnd == null || t.LockoutEnd <= now);
            }
            if (par.StartTime != null)
            {
                var start = par.StartTime.Value;
                data = data.Where(t => t.CreateTime >= start);
            }
            if (par.EndTime != null)
            {
                var end = par.EndTime.Value;
                var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                data = data.Where(t => t.CreateTime < endExclusive);
            }
            if (par.Parameter?.RecentLoginStart != null)
            {
                var start = par.Parameter.RecentLoginStart.Value;
                data = data.Where(t => t.RecentLoginTime != null && t.RecentLoginTime >= start);
            }
            if (par.Parameter?.RecentLoginEnd != null)
            {
                var end = par.Parameter.RecentLoginEnd.Value;
                var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                data = data.Where(t => t.RecentLoginTime != null && t.RecentLoginTime < endExclusive);
            }
            dtoPage.total = await data.CountAsync();
            var sortField = par.Parameter?.SortField;
            var sortDesc = par.Parameter?.SortOrder == "descend";
            IOrderedQueryable<TUser> orderedData;
            switch (sortField)
            {
                case "recentLoginTime":
                    orderedData = sortDesc ? data.OrderByDescending(t => t.RecentLoginTime) : data.OrderBy(t => t.RecentLoginTime);
                    break;
                case "lockoutEnd":
                    orderedData = sortDesc ? data.OrderByDescending(t => t.LockoutEnd) : data.OrderBy(t => t.LockoutEnd);
                    break;
                case "failedCount":
                    orderedData = sortDesc ? data.OrderByDescending(t => t.FailedCount) : data.OrderBy(t => t.FailedCount);
                    break;
                case "createTime":
                    orderedData = sortDesc ? data.OrderByDescending(t => t.CreateTime) : data.OrderBy(t => t.CreateTime);
                    break;
                default:
                    orderedData = data.OrderByDescending(t => t.CreateTime);
                    break;
            }
            dtoPage.data = orderedData.Skip(skip).Take(par.pageSize).Select(t => new dtoUser
            {
                Id = t.Id,
                Name = t.Name,
                Phone = t.Phone,
                Email = t.Email,
                NickName = t.NickName,
                Status = t.Status,
                IsSuperAdmin = t.IsSuperAdmin,
                RecentLoginTime = t.RecentLoginTime,
                FailedCount = t.FailedCount,
                LockoutEnd = t.LockoutEnd,
                CreateTime = t.CreateTime
            }).ToList();
            var listflie = fileRp.Query(true, false).Where(f => f.Table == "TUser" && f.IsDelete == false && f.Sign == "head" && dtoPage.data.Select(t => t.Id.ToString()).ToList().Contains(f.TableId)).OrderByDescending(x => x.CreateTime).Select(f => new FileDto
            {
                Id = f.Id,
                TableId = f.TableId,
                Url = f.Url ?? ""
            }).ToList();
            foreach (var item in dtoPage.data)
            {
                item.HeadImgs = listflie.Where(t => t.TableId == item.Id.ToString()).Select(t => new dtoKeyValue { Key = t.Id, Value = t.Url ?? "" }).Take(1).ToList();
            }
            var roleData = userBindRoleRp.Query().Where(t => dtoPage.data.Select(d => d.Id).ToList().Contains(t.UserId) && t.IsDelete == false).Include(u => u.Role).ToList();
            foreach (var item in dtoPage.data)
            {
                item.Roles = roleData.Where(t => t.UserId == item.Id).Select(t => new dtoRole { Id = t.RoleId, Name = t.Role?.Name ?? "" }).ToList();
            }
            var positionData = userBindPositionRp.Query().Where(t => dtoPage.data.Select(d => d.Id).ToList().Contains(t.UserId) && t.IsDelete == false).Include(u => u.Position).ToList();
            foreach (var item in dtoPage.data)
            {
                item.Positions = positionData.Where(t => t.UserId == item.Id).Select(t => new PositionDto { Id = t.PositionId, Name = t.Position?.Name ?? "" }).ToList();
            }
            var userInfoData = userInfoRp.Query().Where(t => dtoPage.data.Select(d => d.Id).ToList().Contains(t.UserId) && t.IsDelete == false).Include(t => t.User).ToList().MapToList<TUserInfo, dtoUserInfo>();
            var departmentData = new List<DepartmentDto>();
            if (userInfoData.Select(t => t.DepartmentId).ToList().Count > 0)
            {
                departmentData = await departmentService.GetALLList(userInfoData.Select(t => t.DepartmentId).ToList());
            }

            foreach (var item in dtoPage.data)
            {
                item.dtoUserInfo = userInfoData.FirstOrDefault(t => t.UserId == item.Id);
                if (item.dtoUserInfo != default)
                {
                    item.dtoUserInfo.DepartmentName = departmentData.FirstOrDefault(t => t.Id == item.dtoUserInfo.DepartmentId)?.Name;
                }
            }
            return dtoPage;
        }

        /// <summary>
        /// 后台管理通过 UserId 获取用户信息 
        /// </summary>
        /// <param name="Id">用户ID</param>
        /// <returns></returns> 
        public async Task<dtoUser> GetSysUserWhereId(long Id)
        {
            var user = userRp.Query().Where(t => t.Id == Id && t.IsDelete == false).FirstOrDefault().MapTo<dtoUser>();
            if (user == default)
            {
                return new dtoUser();
            }
            var roleData = userBindRoleRp.Query().Where(t => t.UserId == user.Id && t.IsDelete == false).Include(u => u.Role).ToList();
            user.Roles = roleData.Where(r => r.Role != default).Select(r => new dtoRole { Id = r.RoleId, Name = r.Role?.Name ?? "", Remarks = r.Role?.Remarks ?? "", CreateTime = r.Role?.CreateTime ?? DateTime.Now }).ToList();
            var positionData = userBindPositionRp.Query().Where(t => Id == t.UserId && t.IsDelete == false).Include(u => u.Position).ToList();
            user.Positions = positionData.Where(t => t.UserId == user.Id).Select(t => new PositionDto { Id = t.PositionId, Name = t.Position?.Name ?? "" }).ToList();
            var userInfoData = userInfoRp.Query().Where(t => Id == t.UserId && t.IsDelete == false).ToList().MapToList<TUserInfo, dtoUserInfo>().ToList();
            user.dtoUserInfo = userInfoData.FirstOrDefault(t => t.UserId == user.Id);
            if (userInfoData.Select(t => t.DepartmentId).ToList().Count > 0)
            {
                if (user.dtoUserInfo != default)
                {
                    var departments = await departmentService.GetALLList(userInfoData.Select(t => t.DepartmentId).ToList());
                    user.dtoUserInfo.DepartmentName = departments.FirstOrDefault()?.Name;
                }
            }
            return user ?? new dtoUser();
        }

        /// <summary>
        /// 后台管理通过 UserName 获取用户信息 
        /// </summary>
        /// <param name="userName">用户名</param>
        /// <returns></returns> 
        public async Task<dtoUser> GetSysUserWhereUserName(string userName)
        {
            var user = userRp.Query().Where(t => t.Name == userName && t.IsDelete == false).FirstOrDefault().MapTo<dtoUser>();
            if (user == default)
            {
                return default;
            }
            var roleData = userBindRoleRp.Query().Where(t => t.UserId == user.Id && t.IsDelete == false).Include(u => u.Role).ToList();
            user.Roles = roleData.Where(r => r.Role != default).Select(r => new dtoRole { Id = r.RoleId, Name = r.Role?.Name ?? "", Remarks = r.Role?.Remarks ?? "", CreateTime = r.Role?.CreateTime ?? DateTime.Now }).ToList();
            var positionData = userBindPositionRp.Query().Where(t => t.UserId == user.Id && t.IsDelete == false).Include(u => u.Position).ToList();
            user.Positions = positionData.Where(t => t.UserId == user.Id).Select(t => new PositionDto { Id = t.PositionId, Name = t.Position?.Name ?? "" }).ToList();
            var userInfoData = userInfoRp.Query().Where(t => t.UserId == user.Id && t.IsDelete == false).ToList().MapToList<TUserInfo, dtoUserInfo>().ToList();
            user.dtoUserInfo = userInfoData.FirstOrDefault(t => t.UserId == user.Id);
            if (userInfoData.Select(t => t.DepartmentId).ToList().Count > 0)
            {
                if (user.dtoUserInfo != default)
                {
                    var departments = await departmentService.GetALLList(userInfoData.Select(t => t.DepartmentId).ToList());
                    user.dtoUserInfo.DepartmentName = departments.FirstOrDefault()?.Name;
                }
            }
            return user ?? default;
        }

        /// <summary>
        /// 新增编辑用户信息 
        /// </summary>
        /// <param name="user">user</param>
        /// <returns></returns> 
        public async Task<bool> EditUser(dtoUser user)
        {
            var statusChanged = false;
            var passwordChanged = false;
            var data = userRp.Query().Where(x => x.Id == user.Id && x.IsDelete == false && x.IsSystem == true).FirstOrDefault();
            var UserPh = userRp.Query().Where(t => t.Phone == user.Phone && t.IsDelete == false && t.IsSystem == true).FirstOrDefault();
            if (data != null)
            {
                //验证手机号唯一不允许添加
                if (UserPh != null && data.Id != UserPh.Id)
                {
                    throw new UserFriendlyException("手机号码已存在");
                }
                var UserName = userRp.Query().Where(t => t.Name == user.Name && t.IsDelete == false).FirstOrDefault();
                //验证姓名唯一不允许添加
                if (UserName != null && data.Id != UserName.Id)
                {
                    throw new UserFriendlyException("人员姓名已存在");
                }
                //编辑
                data.Name = user.Name;
                data.Phone = user.Phone;
                data.Email = user.Email;
                data.UpdateTime = DateTime.Now;
                data.NickName = user.NickName;
                statusChanged = data.Status != user.Status;
                passwordChanged = !string.IsNullOrEmpty(user.PassWord);
                data.Status = user.Status;
                if (!string.IsNullOrEmpty(user.PassWord))
                {
                    data.ChangePassword(user.PassWord, GetPasswordRegex());
                }
            }
            else
            {
                //验证手机号唯一不允许添加
                if (UserPh != null)
                {
                    throw new UserFriendlyException("手机号码已存在");
                }
                var UserName = userRp.Query().Where(t => t.Name == user.Name && t.IsDelete == false && t.IsSystem == true).FirstOrDefault();
                //验证姓名唯一不允许添加
                if (UserName != null)
                {
                    throw new UserFriendlyException("人员姓名已存在");
                }

                data = new TUser();
                data.Id = user.Id == default ? SnowflakeIdService.GetNextId() : user.Id;
                data.Name = user.Name;
                data.NickName = user.NickName;
                data.Phone = user.Phone;
                data.IsDelete = false;
                data.IsSystem = true;
                data.Email = user.Email;
                data.UpdateTime = DateTime.Now;
                data.Status = true;
                data.CreateTime = DateTime.Now;
                if (!string.IsNullOrEmpty(user.PassWord))
                {
                    data.ChangePassword(user.PassWord, GetPasswordRegex());
                }
                else
                {
                    throw new UserFriendlyException("密码不能为空");
                }
                user.Id = data.Id;
                userRp.Add(data);
            }
            userRp.SaveChangesWithSaveLog();
            // 状态变更（封禁/解封）或重置密码时，吊销该用户全部登录凭证
            if (statusChanged || passwordChanged)
            {
                tokenService.RevokeUserTokens(data.Id.ToString());
            }
            //处理角色信息
            EditUserRoles(user);
            //处理其他信息
            EditUserInfo(user);
            //处理处理职位信息
            //必须 await：这里不 await 等于后台旁路，位置信息会在 [Transactional] 提交时与同一连接上的 COMMIT 抢用，
            //报 This MySqlConnection is already in use，且这笔写也不会进事务
            await positionService.AddEditUserBindPosition(user.Id, user.Positions?.Select(t => t.Id).ToList() ?? new List<long>());
            return true;
        }
        /// <summary>
        /// 处理角色信息
        /// </summary>
        /// <param name="user"></param>
        private void EditUserRoles(dtoUser user)
        {
            var deleteRoleData = userBindRoleRp.Query().Where(t => t.UserId == user.Id && t.IsDelete == false).ToList();
            foreach (var item in deleteRoleData)
            {
                item.IsDelete = true;
                item.DeleteTime = DateTime.Now;
                item.UserId = CurrentUser.UserId;
            }
            userBindRoleRp.SaveChanges();
            if (user.Roles?.Count > 0)
            {
                foreach (var role in user.Roles)
                {
                    var userBindRole = new TUserBindRole();
                    userBindRole.Id = SnowflakeIdService.GetNextId();
                    userBindRole.UserId = user.Id;
                    userBindRole.RoleId = role.Id;
                    userBindRole.IsDelete = false;
                    userBindRole.CreateUserId = CurrentUser.UserId;
                    userBindRole.CreateTime = DateTime.Now;
                    userBindRoleRp.Add(userBindRole);
                }
                userBindRoleRp.SaveChanges();
            }
        }
        /// <summary>
        /// 处理角色信息
        /// </summary>
        /// <param name="user"></param>
        private void EditUserInfo(dtoUser user)
        {
            if (user.dtoUserInfo != default)
            {
                if (user.dtoUserInfo.Id != default)
                {
                    var data = userInfoRp.Query().Where(t => t.Id == user.dtoUserInfo.Id && t.IsDelete == false).FirstOrDefault();
                    if (data != default)
                    {
                        data.Sex = user.dtoUserInfo.Sex;
                        data.EmployeeStatus = user.dtoUserInfo.EmployeeStatus;
                        data.Signature = user.dtoUserInfo.Signature;
                        data.HireDate = user.dtoUserInfo.HireDate;
                        data.DepartmentId = user.dtoUserInfo.DepartmentId;
                        data.SupervisorId = user.dtoUserInfo.SupervisorId;
                        data.EmployeeNo = user.dtoUserInfo.EmployeeNo;
                        data.WeChat = user.dtoUserInfo.WeChat;
                        data.QQ = user.dtoUserInfo.QQ;
                    }
                }
                else
                {
                    var addinfo = new TUserInfo();
                    addinfo.Id = SnowflakeIdService.GetNextId();
                    addinfo.CreateTime = DateTime.Now;
                    addinfo.CreateUserId = CurrentUser.UserId;
                    addinfo.UserId = user.Id;
                    addinfo.Sex = user.dtoUserInfo.Sex;
                    addinfo.EmployeeStatus = user.dtoUserInfo.EmployeeStatus;
                    addinfo.Signature = user.dtoUserInfo.Signature;
                    addinfo.HireDate = user.dtoUserInfo.HireDate;
                    addinfo.DepartmentId = user.dtoUserInfo.DepartmentId;
                    addinfo.SupervisorId = user.dtoUserInfo.SupervisorId;
                    addinfo.EmployeeNo = user.dtoUserInfo.EmployeeNo;
                    addinfo.WeChat = user.dtoUserInfo.WeChat;
                    addinfo.QQ = user.dtoUserInfo.QQ;
                    userInfoRp.Add(addinfo);

                }
                userInfoRp.SaveChanges();
            }
        }
        /// <summary>
        /// 删除用户信息 
        /// </summary>
        /// <param name="Id">Id</param>
        /// <returns></returns> 
        public bool DeleteUser(long Id)
        {
            if (CurrentUser.UserId == Id)
            {
                throw new UserFriendlyException("你不能删除你自己");
            }
            if (TUserBaseData.TUsers.Where(t => t.Id == Id).FirstOrDefault() != default)
            {
                throw new UserFriendlyException("种子数据不能删除");
            }
            var data = userRp.Query().Where(x => x.Id == Id && x.IsDelete == false && x.TenantId == CurrentUser.TenantId).FirstOrDefault();
            if (data != default)
            {
                data.DeleteCheck();
                //编辑
                data.IsDelete = true;
                data.DeleteTime = DateTime.Now;
                userRp.SaveChanges();
                // 删除用户后吊销其全部登录凭证
                tokenService.RevokeUserTokens(Id.ToString());
                var deleteRoleData = userBindRoleRp.Query().Where(t => t.UserId == data.Id && t.IsDelete == false).ToList();
                foreach (var item in deleteRoleData)
                {
                    item.IsDelete = true;
                    item.DeleteTime = DateTime.Now;
                    item.UserId = CurrentUser.UserId;
                }
                userBindRoleRp.SaveChanges();
            }
            else
            {
                throw new UserFriendlyException(Id + "人员不存在");
            }
            return true;
        }

        /// <summary>
        /// 获取用户角色列表信息
        /// </summary>
        /// <param name="dtoPage"></param> 
        /// <returns></returns> 
        public dtoPageData<dtoRole> GetUserRoleList(dtoPageData<dtoRole> dtoPage)
        {
            int skip = (dtoPage.pageNum - 1) * dtoPage.pageSize;
            var data = roleRp.Query().Where(t => t.IsDelete == false);
            if (!string.IsNullOrEmpty(dtoPage.searchKey))
            {
                data = data.Where(t => (t.Name ?? "").Contains(dtoPage.searchKey) || (t.Remarks ?? "").Contains(dtoPage.searchKey));
            }
            dtoPage.total = data.Count();
            dtoPage.data = data.Skip(skip).Take(dtoPage.pageSize).OrderByDescending(x => x.CreateTime).Select(t => new dtoRole
            {
                Id = t.Id,
                Name = t.Name ?? "",
                Remarks = t.Remarks ?? "",
                CreateTime = t.CreateTime
            }).ToList();

            return dtoPage;
        }


        /// <summary>
        /// 通过id获取角色信息 
        /// </summary>
        /// <param name="Id">ID</param>
        /// <returns></returns> 
        public dtoRole GetRoleWhereId(long Id)
        {
            var user = roleRp.Query().Where(t => t.Id == Id && t.IsDelete == false).Select(t => new dtoRole
            {
                Id = t.Id,
                Name = t.Name ?? "",
                Remarks = t.Remarks ?? "",
                CreateTime = t.CreateTime
            }).FirstOrDefault();
            return user ?? new dtoRole();
        }

        /// <summary>
        /// 通过id获取角色信息 
        /// </summary>
        /// <param name="Id">ID</param>
        /// <returns></returns> 
        public dtoUserInfo GetUserInfo(long UserId)
        {
            var user = userInfoRp.FirstOrDefault(t => t.UserId == UserId && t.IsDelete == false, false, false).MapTo<dtoUserInfo>();
            return user ?? new dtoUserInfo();
        }

        /// <summary>
        /// 更新当前登录用户的 AI 偏好与身份设定：只动 TUserInfo 的两个 AI 字段，
        /// 不影响员工状态、工号等其他用户资料（管理员 EditUser 走的是独立全量编辑链路）。
        /// 用户还没有 TUserInfo 行时新建（与 EditUserInfo 的新建口径一致）。
        /// </summary>
        public async Task<bool> UpdateMyAIProfile(dtoMyAIProfile data)
        {
            var userId = CurrentUser?.UserId ?? 0;
            if (userId <= 0)
            {
                throw new UserFriendlyException("未获取到当前登录用户");
            }
            // 空串按未填写处理落 null，避免注入提示词时出现空段
            var identity = string.IsNullOrWhiteSpace(data.AIIdentity) ? null : data.AIIdentity.Trim();
            var preference = string.IsNullOrWhiteSpace(data.AIPreference) ? null : data.AIPreference.Trim();
            var info = await userInfoRp.Query().Where(t => t.UserId == userId && t.IsDelete == false).FirstOrDefaultAsync();
            if (info != null)
            {
                info.AIIdentity = identity;
                info.AIPreference = preference;
                info.UpdateTime = DateTime.Now;
                info.UpdateUserId = userId;
                userInfoRp.Update(info);
            }
            else
            {
                var addinfo = new TUserInfo
                {
                    Id = SnowflakeIdService.GetNextId(),
                    CreateTime = DateTime.Now,
                    CreateUserId = userId,
                    UserId = userId,
                    AIIdentity = identity,
                    AIPreference = preference
                };
                userInfoRp.Add(addinfo);
            }
            userInfoRp.SaveChanges();
            return true;
        }

        /// <summary>
        /// 新增编辑用户角色信息 
        /// </summary>
        /// <param name="role">user</param>
        /// <returns></returns> 
        public bool EditUserRole(dtoRole role)
        {
            var data = roleRp.Query().Where(x => x.Id == role.Id && x.IsDelete == false).FirstOrDefault();
            var tokenuser = userRp.Query().Where(x => x.IsDelete == false && x.Id == CurrentUser.UserId).FirstOrDefault();
            if (data != null)
            {
                TRole olddata = new();
                //编辑
                data.Name = role.Name;
                data.Remarks = role.Remarks;
            }
            else
            {
                data = new TRole();
                data.Id = role.Id == default ? SnowflakeIdService.GetNextId() : role.Id;
                data.Name = role.Name;
                data.Remarks = role.Remarks;
                data.IsDelete = false;
                data.CreateTime = DateTime.Now;
                roleRp.Add(data);
            }
            roleRp.SaveChanges();
            return true;
        }



        /// <summary>
        /// 删除用户角色信息 
        /// </summary>
        /// <param name="Id">Id</param>
        /// <returns></returns> 
        public bool DeleteUserRole(long Id)
        {
            var users = userBindRoleRp.Query().Where(x => x.RoleId == Id && x.IsDelete == false).ToList();
            if (users.Count > 0)
            {
                throw new UserFriendlyException("当前角色含有 未失效用户删除失败");
            }
            var data = roleRp.Query().Where(x => x.Id == Id && x.IsDelete == false).FirstOrDefault();
            if (data != default)
            {
                //删除
                data.IsDelete = true;
                data.DeleteTime = DateTime.Now;
                roleRp.SaveChanges();
            }
            return true;
        }
        /// <summary>
        /// 获取可用户角色的键值对列表信息
        /// </summary> 
        /// <returns></returns> 
        public List<dtoKeyValue> GetUserRoleKey()
        {
            var data = roleRp.Query().Where(t => t.IsDelete == false).Select(x => new dtoKeyValue
            {
                Key = x.Id,
                Value = x.Name ?? "",
            }).ToList();
            return data;
        }

        /// <summary>
        /// 获取可用系统用户
        /// </summary> 
        /// <returns></returns> 
        public List<dtoKeyValue> GetUserSystemKey()
        {
            var data = userRp.Query().Where(t => t.IsDelete == false && t.Status == true && t.TenantId == CurrentUser.TenantId).Select(x => new dtoKeyValue
            {
                Key = x.Id,
                Value = x.Name ?? "",
            }).ToList();
            return data;
        }
        public Task<bool> ChangePasswordTokenUser(string oldPwd, string newPwd, CancellationToken cancellationToken)
        {
            var user = userRp.Query().Where(t => t.Id == CurrentUser.UserId && t.IsDelete == false).FirstOrDefault();
            if (user == default)
            {
                throw new UserFriendlyException("用户不存在");
            }
            if (!user.ValidatePassword(oldPwd))
            {
                throw new UserFriendlyException("旧密码错误");
            }
            user.ChangePassword(newPwd, GetPasswordRegex());
            userRp.SaveChanges();
            // 改密后吊销该用户全部登录凭证，旧 token 立即失效（前端收到 401 后自动重新登录）
            tokenService.RevokeUserTokens(user.Id.ToString());
            return Task.FromResult(true);
        }
        /// <summary>
        /// 获取用户数量
        /// </summary>
        /// <returns></returns>
        public async Task<int> GetAllUserCount()
        {
            return await userRp.Query().Where(t => t.IsDelete == false).CountAsync();
        }
        /// <summary>
        /// 获取我的部门用户ID
        /// </summary>
        /// <returns></returns>
        public async Task<List<long>> GetMyDepartmentUserIds()
        {
            if (CurrentUser.UserInfo == default)
            {
                return new List<long>();
            }
            return await departmentService.GetDepartmentUserIds(CurrentUser.UserInfo.DepartmentId);
        }

        /// <summary>
        /// 获取我的部门及子部门用户ID以及所有下级Id
        /// </summary>
        /// <returns></returns>
        public async Task<List<long>> GetMyAndChildrenDepartmentUserIds()
        {
            return await Task.Run(() =>
            {
                if (CurrentUser.UserInfo == default)
                {
                    return new List<long>();
                }
                return departmentService.GetDepartmentChildUserIds(CurrentUser.UserInfo.DepartmentId);
            });

        }

        public async Task<List<long>> GetModuleDataPermissionsUserIds(string PermissionsKey)
        {
            var pers = new Dictionary<string, bool>();
            pers = permissionService.GetUserPermissions(CurrentUser.UserId.ToString());
            var userIds = new List<long>();
            var isPer = false; //是否有配置权限
            foreach (var item in DataPermissionActionConst.DataPermissionActionConsts)
            {
                if (pers.ContainsKey(PermissionsKey + "/" + item.Key))
                {
                    if (pers[PermissionsKey + "/" + item.Key])
                    {
                        isPer = true;
                        switch (item.Key)
                        {
                            case DataPermissionActionConst.My:
                                userIds.Add(CurrentUser.UserId);
                                break;
                            case DataPermissionActionConst.ALL:
                                userIds = new List<long>();
                                return userIds;
                            case DataPermissionActionConst.MyDepartment:
                                userIds.AddRange(await GetMyDepartmentUserIds());
                                break;
                            case DataPermissionActionConst.MyAndChildrenDepartment:
                                userIds.AddRange(await GetMyAndChildrenDepartmentUserIds());
                                break;
                            default:
                                userIds.Add(CurrentUser.UserId);
                                break;
                        }
                    }

                }
            }
            if (!isPer)
            {
                userIds.Add(CurrentUser.UserId);
            }
            return userIds;
        }
    }
}
