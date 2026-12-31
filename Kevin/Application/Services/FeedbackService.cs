using kevin.AI.AgentFramework.Interfaces;
using kevin.Domain.Entities;
using kevin.Domain.Interfaces.IRepositories;
using kevin.Domain.Share.Dtos.Feedback;
using kevin.Domain.Share.Enums;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace kevin.Application.Services
{
    /// <summary>
    /// 优化建议反馈服务
    /// </summary>
    public class FeedbackService : BaseService, IFeedbackService
    {
        /// <summary>
        /// 附件在文件表中的业务标识（与前端 FileUpload 的 business 一致）
        /// </summary>
        public const string FeedbackFileTable = "Feedback";

        /// <summary>
        /// 附件的业务标记（与前端 FileUpload 的 sign 一致）
        /// </summary>
        public const string FeedbackFileSign = "FeedbackFiles";

        /// <summary>
        /// 单条优化建议最多可上传的图片/视频附件数量
        /// </summary>
        public const int MaxFeedbackFileCount = 3;

        /// <summary>
        /// 允许的附件扩展名（图片、视频）
        /// </summary>
        private static readonly string[] AllowedFileExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".mp4", ".webm", ".ogg", ".mov", ".m4v" };

        public IFeedbackRp FeedbackRp { get; set; }

        public IFileRp FileRp { get; set; }

        public IFileService FileService { get; set; }

        public IAIShareInfoService AIShareInfoService { get; set; }

        public FeedbackService(IHttpContextAccessor httpContextAccessor, IFeedbackRp feedbackRp, IFileRp fileRp, IFileService fileService, IAIShareInfoService aIShareInfoService) : base(httpContextAccessor)
        {
            FeedbackRp = feedbackRp;
            FileRp = fileRp;
            FileService = fileService;
            AIShareInfoService = aIShareInfoService;
        }

        /// <summary>
        /// 提交优化建议（状态初始为提交成功）
        /// </summary>
        public async Task<long> AddAsync(FeedbackAddDto dto)
        {
            ValidateFeedbackInput(dto.Category, dto.Title, dto.Content);
            if (dto.Id != default && await FeedbackRp.Query(isTenant: false, isDataPer: false).AnyAsync(t => t.Id == dto.Id))
            {
                throw new UserFriendlyException("数据已存在，请重试");
            }
            if (dto.Id != default)
            {
                var fileCount = await FileRp.Query()
                    .Where(t => t.IsDelete == false && t.Table == FeedbackFileTable && t.TableId == dto.Id.ToString())
                    .CountAsync();
                if (fileCount > MaxFeedbackFileCount)
                {
                    throw new UserFriendlyException($"最多上传 {MaxFeedbackFileCount} 个图片或视频附件");
                }
            }
            var entity = BuildFeedbackEntity(dto.Id == default ? SnowflakeIdService.GetNextId() : dto.Id, dto.Category, dto.Title, dto.Content, CurrentUser.UserId, CurrentUser.TenantId);
            FeedbackRp.Add(entity);
            await FeedbackRp.SaveChangesAsync();
            return entity.Id;
        }

        /// <summary>
        /// 删除优化建议（仅本人提交的记录）
        /// </summary>
        public async Task<bool> DeleteAsync(long id)
        {
            return await DeleteCoreAsync(id, CurrentUser.UserId, CurrentUser.TenantId);
        }

        /// <summary>
        /// 删除优化建议（按指定用户与租户校验归属）
        /// </summary>
        private async Task<bool> DeleteCoreAsync(long id, long userId, int tenantId)
        {
            var entity = await FeedbackRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.IsDelete == false && t.Id == id && t.TenantId == tenantId)
                .FirstOrDefaultAsync();
            if (entity == null)
            {
                throw new UserFriendlyException("优化建议不存在或已删除");
            }
            if (entity.CreateUserId != userId)
            {
                throw new UserFriendlyException("只能删除自己提交的优化建议");
            }
            if (entity.Status == FeedbackStatus.Processing)
            {
                throw new UserFriendlyException("优化建议已在处理中，不能删除");
            }
            if (entity.Status == FeedbackStatus.Handled)
            {
                throw new UserFriendlyException("优化建议已处理完成，不能删除");
            }
            var now = DateTime.Now;
            entity.IsDelete = true;
            entity.DeleteTime = now;
            entity.DeleteUserId = userId;
            entity.UpdateTime = now;
            entity.UpdateUserId = userId;
            await FeedbackRp.SaveChangesAsync();
            await DeleteFeedbackFilesAsync(entity.Id);
            return true;
        }

        /// <summary>
        /// AI 工具：提交优化建议（可附带图片或视频 URL）
        /// </summary>
        public async Task<string> AgentCreateAsync(
            [Description("反馈类别：功能建议/优化建议/问题反馈/投诉/其他（也可传数字 1-5）")][Required] string category,
            [Description("标题，简要概括问题或建议，100 字以内")][Required] string title,
            [Description("详细内容")][Required] string content,
            [Description("可选：截图或视频的 URL 列表，最多 3 个，仅支持图片或视频格式")] string[]? fileUrls = null)
        {
            try
            {
                var (userId, tenantId) = ResolveAgentUser();
                if (userId <= 0)
                {
                    return "❌ 提交优化建议失败：无法获取当前用户，请在登录后使用。";
                }
                var parsedCategory = ParseAgentCategory(category);
                if (parsedCategory == null)
                {
                    return "❌ 提交优化建议失败：类别不合法，请传 功能建议/优化建议/问题反馈/投诉/其他。";
                }
                ValidateFeedbackInput(parsedCategory.Value, title, content);
                var urls = (fileUrls ?? Array.Empty<string>())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Select(t => t.Trim())
                    .Distinct()
                    .ToList();
                if (urls.Count > MaxFeedbackFileCount)
                {
                    return $"❌ 提交优化建议失败：最多附带 {MaxFeedbackFileCount} 个图片或视频 URL。";
                }
                foreach (var url in urls)
                {
                    var error = ValidateAgentFileUrl(url);
                    if (error != null)
                    {
                        return "❌ " + error;
                    }
                }
                var feedback = BuildFeedbackEntity(SnowflakeIdService.GetNextId(), parsedCategory.Value, title, content, userId, tenantId);
                FeedbackRp.Add(feedback);
                foreach (var url in urls)
                {
                    FileRp.Add(BuildAgentFile(url, feedback.Id, userId, tenantId));
                }
                await FeedbackRp.SaveChangesAsync();
                await FileRp.SaveChangesAsync();
                return $"✅ 优化建议提交成功，编号：{feedback.Id}，当前状态：提交成功（待处理）。用户可在「我的 / 优化建议」查看处理进度。";
            }
            catch (UserFriendlyException ex)
            {
                return "❌ " + ex.Message;
            }
            catch (Exception ex)
            {
                Kevin.log4Net.LogHelper.logger.Error("AI 提交优化建议失败：" + ex.Message, ex);
                return "❌ 提交优化建议失败：系统异常，请稍后重试。";
            }
        }

        /// <summary>
        /// AI 工具：删除当前用户自己提交的优化建议
        /// </summary>
        public async Task<string> AgentDeleteAsync(
            [Description("要删除的优化建议 Id（雪花Id字符串）")][Required] string feedbackId)
        {
            try
            {
                var (userId, tenantId) = ResolveAgentUser();
                if (userId <= 0)
                {
                    return "❌ 删除优化建议失败：无法获取当前用户，请在登录后使用。";
                }
                if (!long.TryParse(feedbackId?.Trim(), out var id) || id <= 0)
                {
                    return "❌ 删除优化建议失败：优化建议 Id 不合法。";
                }
                await DeleteCoreAsync(id, userId, tenantId);
                return $"✅ 已删除优化建议：{id}";
            }
            catch (UserFriendlyException ex)
            {
                return "❌ " + ex.Message;
            }
            catch (Exception ex)
            {
                Kevin.log4Net.LogHelper.logger.Error("AI 删除优化建议失败：" + ex.Message, ex);
                return "❌ 删除优化建议失败：系统异常，请稍后重试。";
            }
        }

        /// <summary>
        /// AI 工具：查询当前用户自己提交的优化建议
        /// </summary>
        public async Task<string> AgentGetMyAsync(
            [Description("可选：按标题或内容模糊搜索的关键词")] string keyword = "",
            [Description("可选：处理状态，传 提交成功/处理中/已处理（也可传数字 1-3）")] string status = "",
            [Description("可选：反馈类别，传 功能建议/优化建议/问题反馈/投诉/其他（也可传数字 1-5）")] string category = "",
            [Description("可选：页码，默认 1")] int pageNum = 1,
            [Description("可选：每页条数，默认 10，最多 50")] int pageSize = 10)
        {
            try
            {
                var (userId, tenantId) = ResolveAgentUser();
                if (userId <= 0)
                {
                    return "❌ 查询优化建议失败：无法获取当前用户，请在登录后使用。";
                }
                if (pageNum < 1)
                {
                    pageNum = 1;
                }
                if (pageSize < 1)
                {
                    pageSize = 10;
                }
                if (pageSize > 50)
                {
                    pageSize = 50;
                }
                var query = FeedbackRp.Query(isTenant: false, isDataPer: false)
                    .Where(t => t.IsDelete == false && t.TenantId == tenantId && t.CreateUserId == userId);
                var key = keyword?.Trim();
                if (!string.IsNullOrWhiteSpace(key))
                {
                    query = query.Where(t => (t.Title ?? "").Contains(key) || (t.Content ?? "").Contains(key));
                }
                if (!string.IsNullOrWhiteSpace(status))
                {
                    var parsedStatus = ParseAgentStatus(status);
                    if (parsedStatus == null)
                    {
                        return "❌ 查询优化建议失败：状态不合法，请传 提交成功/处理中/已处理（或 1-3）。";
                    }
                    query = query.Where(t => t.Status == parsedStatus.Value);
                }
                if (!string.IsNullOrWhiteSpace(category))
                {
                    var parsedCategory = ParseAgentCategory(category);
                    if (parsedCategory == null)
                    {
                        return "❌ 查询优化建议失败：类别不合法，请传 功能建议/优化建议/问题反馈/投诉/其他（或 1-5）。";
                    }
                    query = query.Where(t => t.Category == parsedCategory.Value);
                }
                var total = await query.CountAsync();
                if (total == 0)
                {
                    return string.IsNullOrWhiteSpace(key) && string.IsNullOrWhiteSpace(status) && string.IsNullOrWhiteSpace(category)
                        ? "当前用户暂无优化建议记录。"
                        : "未找到符合条件的优化建议记录。";
                }
                var list = await query
                    .OrderByDescending(t => t.CreateTime)
                    .Skip((pageNum - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();
                var sb = new StringBuilder();
                sb.AppendLine($"当前用户共 {total} 条优化建议，第 {pageNum} 页显示 {list.Count} 条：");
                for (var i = 0; i < list.Count; i++)
                {
                    var item = list[i];
                    sb.AppendLine($"{i + 1}. [Id:{item.Id}] [类别:{GetCategoryText(item.Category)}] [状态:{GetStatusText(item.Status)}] {item.Title}｜提交时间：{item.CreateTime:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"   内容：{TruncateText(item.Content, 200)}");
                    if (!string.IsNullOrWhiteSpace(item.HandleRemark))
                    {
                        sb.AppendLine($"   处理说明：{TruncateText(item.HandleRemark, 200)}");
                    }
                }
                sb.AppendLine("如需删除自己的优化建议，请使用对应 Id 调用 DeleteFeedback。");
                return sb.ToString();
            }
            catch (UserFriendlyException ex)
            {
                return "❌ " + ex.Message;
            }
            catch (Exception ex)
            {
                Kevin.log4Net.LogHelper.logger.Error("AI 查询优化建议失败：" + ex.Message, ex);
                return "❌ 查询优化建议失败：系统异常，请稍后重试。";
            }
        }

        /// <summary>
        /// 获取优化建议分页列表
        /// </summary>
        public async Task<dtoPageData<FeedbackDto>> GetMyPageAsync(FeedbackPagePar par)
        {
            return await QueryPageAsync(par, CurrentUser.UserId);
        }

        /// <summary>
        /// 获取当前租户全部用户优化建议分页列表（管理员）
        /// </summary>
        public async Task<dtoPageData<FeedbackDto>> GetPageAsync(FeedbackPagePar par)
        {
            return await QueryPageAsync(par, null);
        }

        /// <summary>
        /// 处理优化建议（更新状态与处理说明）
        /// </summary>
        public async Task<bool> HandleAsync(FeedbackHandleDto dto)
        {
            if (!Enum.IsDefined(typeof(FeedbackStatus), dto.Status))
            {
                throw new UserFriendlyException("处理状态不合法");
            }
            var entity = await FeedbackRp.Query()
                .Where(t => t.IsDelete == false && t.Id == dto.Id && t.TenantId == CurrentUser.TenantId)
                .FirstOrDefaultAsync();
            if (entity == null)
            {
                throw new UserFriendlyException("优化建议不存在或已删除");
            }
            entity.Status = dto.Status;
            entity.HandleRemark = dto.HandleRemark?.Trim();
            entity.HandleUserId = CurrentUser.UserId;
            entity.HandleTime = DateTime.Now;
            entity.UpdateTime = DateTime.Now;
            entity.UpdateUserId = CurrentUser.UserId;
            await FeedbackRp.SaveChangesAsync();
            return true;
        }

        /// <summary>
        /// 按条件分页查询优化建议（userId 为空表示查询租户内全部用户，有值表示仅查询指定用户）
        /// </summary>
        private async Task<dtoPageData<FeedbackDto>> QueryPageAsync(FeedbackPagePar par, long? userId)
        {
            var result = new dtoPageData<FeedbackDto>
            {
                pageNum = par.pageNum,
                pageSize = par.pageSize,
                searchKey = par.searchKey
            };
            var query = FeedbackRp.Query()
                .Include(t => t.CreateUser)
                .Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (userId.HasValue)
            {
                query = query.Where(t => t.CreateUserId == userId.Value);
            }
            if (!string.IsNullOrWhiteSpace(par.searchKey))
            {
                var key = par.searchKey.Trim();
                query = query.Where(t => (t.Title ?? "").Contains(key) || (t.Content ?? "").Contains(key)
                    || (t.CreateUser != null && (t.CreateUser.Name ?? "").Contains(key)));
            }
            if (par.Category.HasValue)
            {
                query = query.Where(t => t.Category == par.Category.Value);
            }
            if (par.Status.HasValue)
            {
                query = query.Where(t => t.Status == par.Status.Value);
            }
            result.total = await query.CountAsync();
            var entities = await query.OrderByDescending(t => t.CreateTime).Skip(par.GetSkip()).Take(par.pageSize).ToListAsync();
            result.data = entities.Select(MapToDto).ToList();
            if (entities.Count > 0)
            {
                var ids = entities.Select(t => t.Id.ToString()).ToList();
                var files = await FileService.GetFileDtos(ids, FeedbackFileTable);
                result.data.ForEach(t =>
                {
                    t.Files = files.Where(f => f.TableId == t.Id.ToString()).ToList();
                });
            }
            return result;
        }

        /// <summary>
        /// 实体转行数据
        /// </summary>
        private static FeedbackDto MapToDto(TFeedback entity)
        {
            return new FeedbackDto
            {
                Id = entity.Id,
                Category = entity.Category,
                Title = entity.Title,
                Content = entity.Content,
                Status = entity.Status,
                HandleRemark = entity.HandleRemark,
                HandleUserId = entity.HandleUserId,
                HandleTime = entity.HandleTime,
                CreateTime = entity.CreateTime,
                CreateUserId = entity.CreateUserId,
                CreateUserName = entity.CreateUser?.Name
            };
        }

        /// <summary>
        /// 校验收到的类别、标题、内容
        /// </summary>
        private static void ValidateFeedbackInput(FeedbackCategory category, string? title, string? content)
        {
            if (category == default || !Enum.IsDefined(typeof(FeedbackCategory), category))
            {
                throw new UserFriendlyException("请选择反馈类别");
            }
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new UserFriendlyException("请填写标题");
            }
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new UserFriendlyException("请填写内容");
            }
        }

        /// <summary>
        /// 构造优化建议实体（状态固定为提交成功）
        /// </summary>
        private static TFeedback BuildFeedbackEntity(long id, FeedbackCategory category, string title, string content, long userId, int tenantId)
        {
            return new TFeedback
            {
                Id = id,
                Category = category,
                Title = title.Trim(),
                Content = content.Trim(),
                Status = FeedbackStatus.Submitted,
                IsDelete = false,
                CreateTime = DateTime.Now,
                CreateUserId = userId,
                TenantId = tenantId
            };
        }

        /// <summary>
        /// 解析智能体传入的类别（支持中文类别名或数字 1-5）
        /// </summary>
        private static FeedbackCategory? ParseAgentCategory(string? category)
        {
            if (string.IsNullOrWhiteSpace(category))
            {
                return null;
            }
            var text = category.Trim();
            if (int.TryParse(text, out var num) && Enum.IsDefined(typeof(FeedbackCategory), num))
            {
                return (FeedbackCategory)num;
            }
            return text switch
            {
                "功能建议" => FeedbackCategory.FeatureSuggestion,
                "优化建议" => FeedbackCategory.Optimization,
                "问题反馈" => FeedbackCategory.Issue,
                "投诉" => FeedbackCategory.Complaint,
                "其他" => FeedbackCategory.Other,
                _ => null
            };
        }

        /// <summary>
        /// 解析智能体传入的处理状态（支持中文状态名或数字 1-3）
        /// </summary>
        private static FeedbackStatus? ParseAgentStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return null;
            }
            var text = status.Trim();
            if (int.TryParse(text, out var num) && Enum.IsDefined(typeof(FeedbackStatus), num))
            {
                return (FeedbackStatus)num;
            }
            return text switch
            {
                "提交成功" => FeedbackStatus.Submitted,
                "待处理" => FeedbackStatus.Submitted,
                "处理中" => FeedbackStatus.Processing,
                "已处理" => FeedbackStatus.Handled,
                _ => null
            };
        }

        /// <summary>
        /// 获取类别中文名
        /// </summary>
        private static string GetCategoryText(FeedbackCategory category)
        {
            return category switch
            {
                FeedbackCategory.FeatureSuggestion => "功能建议",
                FeedbackCategory.Optimization => "优化建议",
                FeedbackCategory.Issue => "问题反馈",
                FeedbackCategory.Complaint => "投诉",
                FeedbackCategory.Other => "其他",
                _ => "其他"
            };
        }

        /// <summary>
        /// 获取状态中文名
        /// </summary>
        private static string GetStatusText(FeedbackStatus status)
        {
            return status switch
            {
                FeedbackStatus.Submitted => "提交成功",
                FeedbackStatus.Processing => "处理中",
                FeedbackStatus.Handled => "已处理",
                _ => "未知状态"
            };
        }

        /// <summary>
        /// 截断过长文本（用于工具返回内容）
        /// </summary>
        private static string TruncateText(string? text, int maxLength)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            var value = text.Trim();
            return value.Length <= maxLength ? value : value.Substring(0, maxLength) + "...";
        }

        /// <summary>
        /// 解析智能体调用场景的当前用户与租户：优先取 AI 共享信息，取不到时回落到登录上下文
        /// </summary>
        private (long UserId, int TenantId) ResolveAgentUser()
        {
            var share = AIShareInfoService?.GetData();
            if (share != null && share.UserId > 0)
            {
                return (share.UserId, share.TenantId > 0 ? share.TenantId : CurrentUser.TenantId);
            }
            if (CurrentUser != null && CurrentUser.UserId > 0)
            {
                return (CurrentUser.UserId, CurrentUser.TenantId);
            }
            return (0, 0);
        }

        /// <summary>
        /// 校验智能体传入的附件 URL（http/https 且为图片或视频格式）
        /// </summary>
        private static string? ValidateAgentFileUrl(string url)
        {
            if (url.Length > 500)
            {
                return "附件 URL 过长（最多 500 字符）";
            }
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return "附件地址不是有效的 http/https 链接：" + url;
            }
            var ext = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
            if (!AllowedFileExtensions.Contains(ext))
            {
                return "附件仅支持图片（jpg/jpeg/png/gif/bmp/webp）或视频（mp4/webm/ogg/mov/m4v）：" + url;
            }
            return null;
        }

        /// <summary>
        /// 按 URL 构造优化建议附件记录（不下载文件，只保存链接）
        /// </summary>
        private TFile BuildAgentFile(string url, long feedbackId, long userId, int tenantId)
        {
            var uri = new Uri(url);
            var fileName = Path.GetFileName(uri.AbsolutePath);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = "附件" + Path.GetExtension(uri.AbsolutePath);
            }
            if (fileName.Length > 100)
            {
                fileName = fileName.Substring(0, 100);
            }
            return new TFile
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                Name = fileName,
                Path = "",
                Url = url,
                Table = FeedbackFileTable,
                TableId = feedbackId.ToString(),
                Sign = FeedbackFileSign,
                CreateUserId = userId,
                CreateTime = DateTime.Now,
                TenantId = tenantId
            };
        }

        /// <summary>
        /// 软删除优化建议关联的附件记录
        /// </summary>
        private async Task DeleteFeedbackFilesAsync(long feedbackId)
        {
            var tableId = feedbackId.ToString();
            await FileRp.Query()
                .Where(t => t.IsDelete == false && t.Table == FeedbackFileTable && t.TableId == tableId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsDelete, true).SetProperty(t => t.DeleteTime, DateTime.Now));
        }
    }
}
