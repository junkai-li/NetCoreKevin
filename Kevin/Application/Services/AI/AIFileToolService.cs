using Common;
using kevin.AI.AgentFramework.Interfaces;
using kevin.Domain.Entities;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.FileStorage;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace kevin.Application.Services.AI
{
    public class AIFileToolService : BaseService, IAIFileToolService
    {
        /// <summary>
        /// 文件记录在文件表中的业务标识（聊天记录表 TAIChatHistorys，TableId 存该条聊天记录的 Id）
        /// </summary>
        public const string AIChatFileTable = "AIChatHistorys";

        /// <summary>
        /// 文件记录的业务标记（与前端 FileUpload 的 sign 一致）
        /// </summary>
        public const string AIChatFileSign = "chat";

        /// <summary>
        /// 固定 JSON 输出选项：不转义中文，便于工具日志直接阅读
        /// </summary>
        private static readonly JsonSerializerOptions PreviewJsonOptions = new JsonSerializerOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public readonly IFileStorage _fileStorage;
        private readonly IAIShareInfoService _aiShareInfoService;
        private readonly IServiceScopeFactory _scopeFactory;

        public AIFileToolService(IHttpContextAccessor _httpContextAccessor, IFileStorage fileStorage, IAIShareInfoService aiShareInfoService, IServiceScopeFactory scopeFactory) : base(_httpContextAccessor)
        {
            this._fileStorage = fileStorage;
            _aiShareInfoService = aiShareInfoService;
            _scopeFactory = scopeFactory;
        }

        public async Task<string> SaveFileContent([Description("文件名称如（xx.html,xx.txt）支持各种文件类型")] string fileName, [Description("本地文件地址")] string? basePath = null, [Description("文件数据内容")] string? content = null)
        {
            try
            {
                var validateError = ValidateArgs(fileName, basePath, content);
                if (validateError != null)
                    return validateError;

                var (userId, tenantId, chatHistorysId) = ResolveContext();
                if (userId <= 0)
                    return "❌ 保存失败: 无法获取当前用户，请在登录后使用。";

                var upload = UploadFile(fileName, basePath, content);
                if (!upload.Success)
                    return upload.Error;

                var file = await AddFileRecordAsync(fileName, upload.RelativePath, upload.Url, userId, tenantId, chatHistorysId);
                // 公开文件固定返回格式：前端据此在消息下方展示新标签打开入口
                return JsonSerializer.Serialize(new
                {
                    type = "file_link",
                    fileName = file.Name,
                    url = upload.Url
                }, PreviewJsonOptions);
            }
            catch (Exception ex)
            {

                return "❌ 保存失败: 发生异常。" + ex.Message;
            }
        }

        public async Task<string> SaveFileContentPreview([Description("文件名称如（xx.html,xx.txt）支持各种文件类型")] string fileName, [Description("本地文件地址")] string? basePath = null, [Description("文件数据内容")] string? content = null)
        {
            try
            {
                var validateError = ValidateArgs(fileName, basePath, content);
                if (validateError != null)
                    return validateError;

                var (userId, tenantId, chatHistorysId) = ResolveContext();
                if (userId <= 0)
                    return "❌ 保存失败: 无法获取当前用户，请在登录后使用。";

                var upload = UploadFile(fileName, basePath, content);
                if (!upload.Success)
                    return upload.Error;

                var file = await AddFileRecordAsync(fileName, upload.RelativePath, upload.Url, userId, tenantId, chatHistorysId);
                // 站内预览固定返回格式：只给文件ID和文件名，不返回远程 URL
                return JsonSerializer.Serialize(new
                {
                    type = "file_preview",
                    fileId = file.Id.ToString(),
                    fileName = file.Name
                }, PreviewJsonOptions);
            }
            catch (Exception ex)
            {

                return "❌ 保存失败: 发生异常。" + ex.Message;
            }
        }

        /// <summary>
        /// 校验工具入参（fileName 必填，basePath 与 content 二选一）
        /// </summary>
        private static string? ValidateArgs(string fileName, string? basePath, string? content)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return "❌ 保存失败: fileName 不能为空。";

            if (string.IsNullOrWhiteSpace(basePath) && string.IsNullOrWhiteSpace(content))
                return "❌ 保存失败:basePath和content不能同时为空。";

            return null;
        }

        /// <summary>
        /// 上传到远程文件存储，返回远程 Url 及相对保存路径（用于 TFile.Path）
        /// </summary>
        private (bool Success, string Url, string RelativePath, string Error) UploadFile(string fileName, string? basePath, string? content)
        {
            string basepath = "/Files/" + DateTime.Now.ToString("yyyy/MM/dd");
            string storedName = fileName;
            string localPath;
            if (!string.IsNullOrEmpty(basePath))
            {
                if (!File.Exists(basePath))
                {
                    return (false, "", "", $"❌ 保存失败: 文件不存在 {basePath}");
                }
                localPath = basePath;
            }
            else
            {
                var encoding = new UTF8Encoding(true); // UTF-8 带 BOM，确保浏览器/编辑器正确识别中文编码，避免乱码
                string safeName = StringHelper.MakeSafeFileName(fileName);
                string filepath = Kevin.Common.App.IO.Path.ContentRootPath() + basepath;
                Directory.CreateDirectory(filepath);
                storedName = Guid.NewGuid().ToString("N") + "-" + fileName;
                localPath = Path.Combine(filepath, storedName);
                File.WriteAllText(localPath, content ?? string.Empty, encoding);
            }
            var upload = _fileStorage.FileUpload(localPath, basepath, storedName);
            if (upload.Item1)
            {
                Common.IO.IOHelper.DeleteFile(localPath);
                return (true, upload.Item2, basepath + "/" + storedName, "");
            }
            return (false, "", "", "❌ 文件上传保存失败");
        }

        /// <summary>
        /// 登记文件记录并关联当前聊天记录（TableId 为本次回复的聊天记录 Id，独立作用域写入）
        /// </summary>
        private async Task<TFile> AddFileRecordAsync(string fileName, string relativePath, string url, long userId, int tenantId, long chatHistorysId)
        {
            var file = new TFile
            {
                Id = SnowflakeIdService.GetNextId(),
                IsDelete = false,
                Name = fileName.Length > 100 ? fileName.Substring(0, 100) : fileName,
                Path = relativePath,
                Url = url,
                Table = AIChatFileTable,
                TableId = chatHistorysId > 0 ? chatHistorysId.ToString() : "",
                Sign = AIChatFileSign,
                CreateUserId = userId,
                CreateTime = DateTime.Now,
                TenantId = tenantId
            };
            using var scope = _scopeFactory.CreateScope();
            var fileRp = scope.ServiceProvider.GetRequiredService<IFileRp>();
            fileRp.Add(file);
            await fileRp.SaveChangesAsync();
            return file;
        }

        /// <summary>
        /// 解析当前上下文：优先取 AI 共享信息里的用户/租户/聊天记录Id，取不到时回落到登录上下文
        /// </summary>
        private (long UserId, int TenantId, long ChatHistorysId) ResolveContext()
        {
            var share = _aiShareInfoService?.GetData();
            long chatHistorysId = share?.AIChatHistorysId ?? 0;
            if (share != null && share.UserId > 0)
            {
                return (share.UserId, share.TenantId > 0 ? share.TenantId : CurrentUser.TenantId, chatHistorysId);
            }
            if (CurrentUser != null && CurrentUser.UserId > 0)
            {
                return (CurrentUser.UserId, CurrentUser.TenantId, chatHistorysId);
            }
            return (0, 0, chatHistorysId);
        }
    }
}
