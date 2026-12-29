using Aop.Api.Domain;
using kevin.AI.AgentFramework.Interfaces.Safety;
using kevin.AI.AgentFramework.Safety;
using kevin.Domain.Entities.AI;
using kevin.Domain.Interfaces.IRepositories.AI;
using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using kevin.Domain.Share.Enums;
using kevin.FileStorage;
using kevin.Permission.Interfaces;
using kevin.Permission.Permission.Enums;
using kevin.RepositorieRps.Repositories;
using Kevin.Common;
using Kevin.Common.App;
using Kevin.Common.Extension;
using Kevin.Common.Helper;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ToolGood.Words.Pinyin;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// AISkillToolManagement服务接口
    /// </summary>
    public class AISkillToolManagementService : BaseService, IAISkillToolManagementService
    {
        public readonly IAISkillToolManagementRp AISkillToolManagementRp;
        public readonly IFileRp _FileRp;

        public readonly IFileStorage _FileStorage;
        public readonly ISkillSafetyService _SkillSafetyService;
        // 保留历史 AI 记录标记，仅用于工具选择兼容，不再限制传输方式或地址。
        internal const string AgentMcpClassMethod = "AISkillToolManagement.PublicMcp";

        public AISkillToolManagementService(IHttpContextAccessor _httpContextAccessor, IAISkillToolManagementRp _AISkillToolManagementRp,
            IFileRp _IFileRp, IFileStorage _IFileStorage, ISkillSafetyService _skillSafetyService,
            IKevinPermissionService permission, IUserService users) : base(_httpContextAccessor)
        {
            this.AISkillToolManagementRp = _AISkillToolManagementRp;
            this._FileRp = _IFileRp;
            this._FileStorage = _IFileStorage;
            this._SkillSafetyService = _skillSafetyService;
        }

        public async Task<dtoPageData<AISkillToolManagementDto>> GetPageData(dtoPagePar<int> dtoPagePar)
        {
            int skip = dtoPagePar.GetSkip();
            var result = new dtoPageData<AISkillToolManagementDto>();
            var data = AISkillToolManagementRp.Query(isDataPer: true).Where(t => t.IsDelete == false);
            if ((AISkillToolTypeEnums)dtoPagePar.Parameter == AISkillToolTypeEnums.Tool)
            {
                // Tool 不受数据权限管控，全租户可见
                data = AISkillToolManagementRp.Query(isDataPer: false).Where(t => t.IsDelete == false);
            }
            else if (dtoPagePar.Parameter <= 0)
            {
                // 全部：Tool 全租户可见，Skill/Mcp 仍按数据权限过滤（userIds 为空表示不受限）
                var userIds = CurrentUser.GetModuleDataPermissionsUserIdsSync();
                data = userIds.Count > 0
                    ? AISkillToolManagementRp.Query(isDataPer: false).Where(t => t.IsDelete == false && (t.SkillToolType == AISkillToolTypeEnums.Tool || userIds.Contains(t.CreateUserId)))
                    : AISkillToolManagementRp.Query(isDataPer: false).Where(t => t.IsDelete == false);
            }
            if (!string.IsNullOrEmpty(dtoPagePar.searchKey))
            {
                //创建人按姓名模糊匹配：CreateUser 是必填导航（CreateUserId 非空且有外键约束），EF 生成的 INNER JOIN 不会丢记录
                data = data.Where(t => (t.Name ?? "").Contains(dtoPagePar.searchKey) || (t.Description ?? "").Contains(dtoPagePar.searchKey) || (t.CreateUser.Name ?? "").Contains(dtoPagePar.searchKey));
            }
            if (dtoPagePar.Parameter > 0)
            {
                data = data.Where(t => t.SkillToolType == (AISkillToolTypeEnums)dtoPagePar.Parameter);
            }
            if (dtoPagePar is dtoAISkillToolManagementQuery query)
            {
                if (query.ActiveStatus != null)
                {
                    var activeStatus = (InActiveStatusEnums)query.ActiveStatus.Value;
                    data = data.Where(t => t.ActiveStatus == activeStatus);
                }
                if (query.IsSystem != null)
                {
                    var isSystem = query.IsSystem.Value;
                    data = data.Where(t => t.IsSystem == isSystem);
                }
            }
            result.total = await data.CountAsync();
            var dbdata = await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(dtoPagePar.pageSize).Include(t => t.CreateUser).Include(t => t.UpdateUser).OrderByDescending(t => t.CreateTime).ToListAsync();
            result.data = dbdata.MapToList<TAISkillToolManagement, AISkillToolManagementDto>();
            var flieData = _FileRp.Query().Where(t => t.IsDelete == false && t.Table == "AISkillToolManagement" && t.Sign == "SkillZip" && result.data.Select(a => a.Id.ToString()).ToList().Contains(t.TableId)).ToList().MapToList<TFile, FileDto>().ToList();
            foreach (var item in result.data)
            {
                item.SkillFile = flieData.Where(t => t.TableId == item.Id.ToString()).OrderByDescending(t => t.CreateTime).FirstOrDefault();
                item.CreateUser = dbdata.FirstOrDefault(d => d.Id == item.Id)?.CreateUser?.Name;
                item.UpdateUser = dbdata.FirstOrDefault(d => d.Id == item.Id)?.UpdateUser?.Name;
            }
            result.pageSize = dtoPagePar.pageSize;
            result.pageNum = dtoPagePar.pageNum;
            return result;
        }
        /// <summary>
        /// 根据id获取数据
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public async Task<AISkillToolManagementDto> GetById(long id)
        {
            var data = await AISkillToolManagementRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == id).Include(t => t.CreateUser).Include(t => t.UpdateUser).FirstOrDefaultAsync();
            var result = data.MapTo<AISkillToolManagementDto>();
            var flieData = _FileRp.Query().Where(t => t.IsDelete == false && t.Table == "AISkillToolManagement" && t.Sign == "SkillZip" && id.ToString() == t.TableId).ToList().MapToList<TFile, FileDto>().ToList();
            result.SkillFile = flieData.OrderByDescending(t => t.CreateTime).FirstOrDefault();
            result.CreateUser = data?.CreateUser?.Name;
            result.UpdateUser = data?.UpdateUser?.Name;
            return result;
        }

        public async Task<bool> AddEdit(AISkillToolManagementDto data)
        {
            var isAdd = data.Id == default;
            data.Check();
            if (!isAdd)
            {
                var msg = AISkillToolManagementRp.Query().Where(t => t.IsDelete == false && t.Id == data.Id).FirstOrDefault();
                if (msg == default)
                {
                    isAdd = true;
                }
            }
            var NameData = AISkillToolManagementRp.Query(isTenant: false).Where(t => t.Name == data.Name && t.IsDelete == false && t.SkillToolType == data.SkillToolType).FirstOrDefault();
            if (isAdd)
            {
                //验证工具名称唯一不允许添加
                if (NameData != default)
                {
                    throw new UserFriendlyException($"{data.Name}:工具技能名称已存在");
                }
                var add = data.MapTo<TAISkillToolManagement>();
                add.Id = data.Id == default ? SnowflakeIdService.GetNextId() : data.Id;
                add.IsDelete = false;
                add.IsSystem = false;
                add.CreateTime = DateTime.Now;
                add.CreateUserId = CurrentUser.UserId;
                add.TenantId = CurrentUser.TenantId;
                AISkillToolManagementRp.Add(add);
            }
            else
            {
                //验证工具名称唯一不允许添加
                if (NameData != default && data.Id != NameData.Id)
                {
                    throw new UserFriendlyException($"{data.Name}:工具技能名称已存在");
                }
                var upData = AISkillToolManagementRp.Query().Where(t => t.IsDelete == false && t.Id == data.Id).FirstOrDefault();
                if (upData != default)
                {
                    if (upData.IsSystem)
                    {
                        throw new UserFriendlyException("系统内置工具不允许修改");
                    }
                    upData.Name = data.Name;
                    upData.SkillToolType = data.SkillToolType;
                    upData.ActiveStatus = data.ActiveStatus;
                    upData.ClassMethod = data.ClassMethod;
                    upData.Description = data.Description;
                    upData.McpUrl = data.McpUrl;
                    upData.McpType = data.McpType;
                    upData.McpHeaders = data.McpHeaders;
                    upData.McpCommand = data.McpCommand;
                    upData.McpArguments = data.McpArguments;
                    upData.McpEnvironment = data.McpEnvironment;
                    upData.McpTools = data.McpTools;
                    upData.McpSelectedTools = data.McpSelectedTools;
                    upData.UpdateTime = DateTime.Now;
                    upData.UpdateUserId = CurrentUser.UserId;
                    upData.TenantId = CurrentUser.TenantId;
                    upData.IsDelete = false;
                    upData.IsSystem = false;

                }
                else
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }
            }
            if (data.SkillToolType == AISkillToolTypeEnums.Skill)
            {

                //处理skill技能附件包：优先使用前端回传的文件，避免历史记录有多条时取到旧包或已删除的包
                var flieData = GetSkillZipFile(data);
                if (flieData != default && !string.IsNullOrEmpty(flieData.Url))
                {
                    //拼接路径
                    //临时校验目录最内层再带一次请求的随机后缀：AI安全扫描耗时较久，同名技能被重复提交时，
                    //各次请求的下载/解压目录彼此隔离，不会把别的请求正在使用的目录连带删掉
                    var pathCheckRoot = Path.Combine(AppContext.BaseDirectory, "SkillsCheck", data.Name, data.Name);
                    var pathCheck = Path.Combine(pathCheckRoot, Guid.NewGuid().ToString("N"));
                    var pathCheckFlieZip = Path.Combine(pathCheck, flieData.Name);
                    #region SkillsCheck 
                    Directory.CreateDirectory(pathCheck);
                    _FileStorage.FileDownload(flieData.Url, pathCheckFlieZip);
                    //将zip文件流解压到写入磁盘
                    using (var fileStream = File.OpenRead(pathCheckFlieZip))
                    {
                        FileZipHelper.ExtractZipStreamToDirectory(fileStream, pathCheck);
                    }
                    //存在非授权域名地址时，先清理已解压文件再抛出异常，避免非授权脚本残留磁盘
                    try
                    {
                        var result = await _SkillSafetyService.CheckSafety(flieData.Url);
                        if (!result.Item1)
                        {
                            throw new UserFriendlyException(result.Item2?.SafetyMessage);
                        }
                        ValidateSkillScriptUrls(pathCheck);
                        #endregion

                        #region Skill替换  
                        //将zip文件流解压到写入磁盘
                        var skillPath = Path.Combine(AppContext.BaseDirectory, "Skills", data.Name, data.Name);
                        //如果目录存在则删除目录下的所有文件  
                        if (Directory.Exists(skillPath))
                        {
                            Directory.Delete(skillPath, true);
                        }
                        Directory.CreateDirectory(skillPath);
                        using (var fileStream = File.OpenRead(pathCheckFlieZip))
                        {
                            FileZipHelper.ExtractZipStreamToDirectory(fileStream, skillPath);
                        }
                        #endregion
                    }
                    catch (Exception ex)
                    {
                        throw new UserFriendlyException(ex.Message);
                    }
                    finally
                    {
                        //清理只针对本次请求的临时目录，且清理失败必须吞掉：
                        //finally里抛异常会覆盖掉AI安全扫描的真实失败原因（如之前的DirectoryNotFoundException 500）
                        try
                        {
                            if (File.Exists(pathCheckFlieZip))
                            {
                                File.Delete(pathCheckFlieZip);
                            }
                            if (Directory.Exists(pathCheck))
                            {
                                Directory.Delete(pathCheck, true);
                            }
                            //本次临时目录已清空时，顺带回收上层的空目录，避免残留空壳
                            if (Directory.Exists(pathCheckRoot) && !Directory.EnumerateFileSystemEntries(pathCheckRoot).Any())
                            {
                                Directory.Delete(pathCheckRoot);
                            }
                        }
                        catch
                        {
                            //忽略清理异常，不影响扫描结果的返回
                        }
                    }
                }
                else
                {
                    throw new UserFriendlyException("请上传skill技能附件包");
                }
            }

            await AISkillToolManagementRp.SaveChangesAsync();
            return true;


        }

        /// <summary>
        /// 定位本次保存要使用的skill压缩包。
        /// 优先按前端回传的文件Id精确定位，避免同一技能存在多条历史文件记录时取到旧包；
        /// 未回传时退回取最新一条记录，若最新一条已被删除则直接报错，不再静默使用更早的旧压缩包。
        /// </summary>
        private TFile GetSkillZipFile(AISkillToolManagementDto data)
        {
            var tableId = data.Id.ToString();
            if (data.SkillFile != null && data.SkillFile.Id > 0)
            {
                //带Id查询：已删除的文件同样要查出来，才能明确告知“已被删除”，而不是退回旧包
                var fileId = data.SkillFile.Id;
                var file = _FileRp.Query().Where(t => t.Id == fileId).FirstOrDefault();
                if (file == default || file.Table != "AISkillToolManagement" || file.Sign != "SkillZip" || file.TableId != tableId)
                {
                    throw new UserFriendlyException("技能压缩包不存在，请重新上传");
                }
                if (file.IsDelete)
                {
                    throw new UserFriendlyException("技能压缩包已被删除，请重新上传");
                }
                return file;
            }
            //兜底：取该技能最新的文件记录（含已删除记录），据此判断当前是否还有可用压缩包
            var latestFile = _FileRp.Query().Where(t => t.Table == "AISkillToolManagement" && t.Sign == "SkillZip" && tableId == t.TableId).OrderByDescending(t => t.CreateTime).FirstOrDefault();
            if (latestFile == default)
            {
                throw new UserFriendlyException("请上传skill技能附件包");
            }
            if (latestFile.IsDelete)
            {
                throw new UserFriendlyException("技能压缩包已被删除，请重新上传");
            }
            return latestFile;
        }

        public async Task<bool> Delete(long id)
        {
            var data = await AISkillToolManagementRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.Id == id).FirstOrDefaultAsync();
            if (data != default)
            {
                if (data.IsSystem)
                {
                    throw new UserFriendlyException("系统内置工具不允许删除");
                }
                data.IsDelete = true;
                data.DeleteTime = DateTime.Now;
                AISkillToolManagementRp.SaveChangesWithSaveLog();
                //删除skill技能附件包
                var flieData = _FileRp.Query().Where(t => t.IsDelete == false && t.Table == "AISkillToolManagement" && t.Sign == "SkillZip" && data.Id.ToString() == t.TableId).OrderByDescending(t => t.CreateTime).FirstOrDefault();
                if (flieData != default && !string.IsNullOrEmpty(flieData.Url))
                {
                    var path = Path.Combine(AppContext.BaseDirectory, "Skills", data.Name, data.Name);
                    if (Directory.Exists(path))
                    {
                        Directory.Delete(path, true);
                    }
                }
            }
            else
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            return true;
        }

        public async Task<List<AISkillToolManagementDto>> GetAllSkills()
        {
            return (await AISkillToolManagementRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Skill && t.ActiveStatus == InActiveStatusEnums.Active).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();

        }

        public async Task<List<AISkillToolManagementDto>> GetAllTools()
        {
            return (await AISkillToolManagementRp.Query(isDataPer: false).Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Tool && t.ActiveStatus == InActiveStatusEnums.Active).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();

        }
        /// <summary>
        /// 不受数据权限控制的技能工具列表（主要用于系统管理员等特殊角色使用）
        /// </summary>
        /// <returns></returns>
        public async Task<List<AISkillToolManagementDto>> GetNotDataPerAllSkills()
        {
            return (await AISkillToolManagementRp.Query().Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Skill && t.ActiveStatus == InActiveStatusEnums.Active).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();

        }
        /// <summary>
        /// 受数据权限控制的按 Id 批量取 Skill：Query(isDataPer: true) 隐式校验归属，
        /// 请求 Id 中已删除/无权限/非 Skill 类型/未启用的不会出现在返回结果中（调用方按差集记 Warn 日志跳过）。
        /// 写法仿 <see cref="GetNotDataPerAllSkills"/>，仅多一个 ids 过滤与数据权限。
        /// </summary>
        public async Task<List<AISkillToolManagementDto>> GetDataPerSkillsByIds(List<long> ids)
        {
            if (ids is not { Count: > 0 }) return new List<AISkillToolManagementDto>();
            return (await AISkillToolManagementRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Skill && t.ActiveStatus == InActiveStatusEnums.Active && ids.Contains(t.Id)).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();

        }

        /// <summary>
        /// 按 Id 加载本轮追加挂载的 MCP（isDataPer 数据权限 + Mcp 类型 + Active），仿 <see cref="GetDataPerSkillsByIds"/>。
        /// </summary>
        public async Task<List<AISkillToolManagementDto>> GetDataPerMcpsByIds(List<long> ids)
        {
            if (ids is not { Count: > 0 }) return new List<AISkillToolManagementDto>();
            return (await AISkillToolManagementRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Mcp && t.ActiveStatus == InActiveStatusEnums.Active && ids.Contains(t.Id)).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();
        }
        /// <summary>
        /// 不受数据权限控制的技能工具列表（主要用于系统管理员等特殊角色使用）
        /// </summary>
        /// <returns></returns>
        public async Task<List<AISkillToolManagementDto>> GetNotDataPerAllTools()
        {
            return (await AISkillToolManagementRp.Query().Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Tool && t.ActiveStatus == InActiveStatusEnums.Active).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();

        }

        public async Task<List<AISkillToolManagementDto>> GetAllMcps()
        {
            return (await AISkillToolManagementRp.Query(isDataPer: true).Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Mcp && t.ActiveStatus == InActiveStatusEnums.Active).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();
        }

        /// <summary>
        /// 不受数据权限控制的技能工具列表（主要用于系统管理员等特殊角色使用）
        /// </summary>
        /// <returns></returns>
        public async Task<List<AISkillToolManagementDto>> GetNotDataPerAllMcps()
        {
            return (await AISkillToolManagementRp.Query().Where(t => t.IsDelete == false && t.SkillToolType == AISkillToolTypeEnums.Mcp && t.ActiveStatus == InActiveStatusEnums.Active).OrderByDescending(t => t.CreateTime).ToListAsync()).MapToList<TAISkillToolManagement, AISkillToolManagementDto>();

        }

        /// <summary>
        /// 测试Mcp连接并返回该Mcp服务下的全部工具。
        /// 连接失败或返回异常时抛出 UserFriendlyException，前端据此提示测试未通过。
        /// </summary>
        /// <summary>
        /// 测试Mcp连接并返回该Mcp服务下的全部工具。
        /// 连接失败或返回异常时抛出 UserFriendlyException，前端据此提示测试未通过。
        /// </summary>
        public async Task<List<McpToolDto>> TestMcpConnection(McpConnectionTestDto data)
        {
            if (data == default || string.IsNullOrEmpty(data.McpType))
            {
                throw new UserFriendlyException("请先选择Mcp类型");
            }

            #region 获取Authorization（沿用运行时逻辑：表单未显式配置时注入当前登录态）
            var authorization = "";
            if (HttpContextAccessor != default && HttpContextAccessor.Current() != default)
            {
                if (HttpContextAccessor.Current().Request.Headers.ContainsKey("Authorization"))
                {
                    authorization = HttpContextAccessor.Current().Request.Headers["Authorization"].ToString();
                }
                if (string.IsNullOrEmpty(authorization) || !JwtToken.IsBearerValidJwt(authorization))
                {
                    if (HttpContextAccessor.Current().Request.Query.ContainsKey("Authorization"))
                    {
                        authorization = HttpContextAccessor.Current().Request.Query["Authorization"].ToString();
                    }
                }
            }
            #endregion

            IClientTransport transport = null;
            try
            {
                var dic = !string.IsNullOrEmpty(data.McpHeaders) ? data.McpHeaders.ToObject<Dictionary<string, string>>() : new Dictionary<string, string>();
                if (dic == default)
                {
                    dic = new Dictionary<string, string>();
                }
                if (!string.IsNullOrEmpty(authorization) && !dic.ContainsKey("Authorization"))
                {
                    dic.Add("Authorization", authorization);
                }

                switch (data.McpType.ToLowerInvariant())
                {
                    case "http":
                    case "https":
                        if (string.IsNullOrEmpty(data.McpUrl))
                            throw new UserFriendlyException("HTTP 模式需要提供 McpUrl");
                        transport = new HttpClientTransport(new HttpClientTransportOptions
                        {
                            Endpoint = new Uri(data.McpUrl),
                            TransportMode = HttpTransportMode.StreamableHttp,
                            AdditionalHeaders = dic
                        });
                        break;

                    case "sse":
                        if (string.IsNullOrEmpty(data.McpUrl))
                            throw new UserFriendlyException("SSE 模式需要提供 McpUrl");
                        transport = new HttpClientTransport(new HttpClientTransportOptions
                        {
                            Endpoint = new Uri(data.McpUrl),
                            TransportMode = HttpTransportMode.Sse,
                            AdditionalHeaders = dic
                        });
                        break;

                    case "stdio":
                        if (string.IsNullOrEmpty(data.McpCommand))
                            throw new UserFriendlyException("Stdio 模式需要提供 McpCommand");
                        var stdioOptions = new StdioClientTransportOptions
                        {
                            Command = data.McpCommand,
                            Arguments = data.McpArguments?.Split(",").ToList(),
                            EnvironmentVariables = data.McpEnvironment?.ToObject<Dictionary<string, string?>>() ?? default
                        };
                        transport = new StdioClientTransport(stdioOptions);
                        break;

                    default:
                        throw new UserFriendlyException($"不支持的传输类型: {data.McpType}");
                }

                //测试连接：连接并拉取工具后立即释放客户端，不保留长连接
                await using var mcpClient = await McpClient.CreateAsync(transport);
                var mcpTools = await mcpClient.ListToolsAsync();
                var result = mcpTools.Select(t =>
                {
                    var inputSchema = t.JsonSchema;
                    var returnSchema = t.ReturnJsonSchema;
                    var hasReturnSchema = returnSchema.HasValue
                        && returnSchema.Value.ValueKind != JsonValueKind.Null
                        && returnSchema.Value.ValueKind != JsonValueKind.Undefined;
                    return new McpToolDto
                    {
                        Name = t.Name,
                        Description = t.Description,
                        InputSchema = inputSchema.ValueKind == JsonValueKind.Undefined ? null : inputSchema.GetRawText(),
                        ReturnSchema = hasReturnSchema ? returnSchema!.Value.GetRawText() : null,
                        CallExample = BuildMcpCallExample(t.Name, inputSchema)
                    };
                }).ToList();

                if (result.Count == 0)
                {
                    throw new UserFriendlyException("连接成功，但该Mcp服务未返回任何工具");
                }
                return result;
            }
            catch (UserFriendlyException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Kevin.log4Net.LogHelper.logger.Error(ex + string.Format("测试 MCP 连接失败, 类型: {0}, URL: {1}", data.McpType, data.McpUrl));
                throw new UserFriendlyException($"Mcp连接测试失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 根据工具的入参 JSON Schema 生成标准 MCP tools/call 调用示例，arguments 按 properties 自动生成示例值
        /// </summary>
        private static string BuildMcpCallExample(string toolName, JsonElement inputSchema)
        {
            var arguments = new Dictionary<string, object?>();
            if (inputSchema.ValueKind == JsonValueKind.Object && inputSchema.TryGetProperty("properties", out var properties))
            {
                foreach (var property in properties.EnumerateObject())
                {
                    arguments[property.Name] = BuildMcpExampleValue(property.Value);
                }
            }
            var example = new Dictionary<string, object?>
            {
                ["jsonrpc"] = "2.0",
                ["id"] = 1,
                ["method"] = "tools/call",
                ["params"] = new Dictionary<string, object?>
                {
                    ["name"] = toolName,
                    ["arguments"] = arguments
                }
            };
            return JsonSerializer.Serialize(example, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
        }

        /// <summary>
        /// 按单个属性的 Schema 生成示例值：枚举取第一项，其余按 type 生成占位示例
        /// </summary>
        private static object? BuildMcpExampleValue(JsonElement schema)
        {
            if (schema.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            if (schema.TryGetProperty("enum", out var enumValues) && enumValues.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in enumValues.EnumerateArray())
                {
                    return item.ValueKind switch
                    {
                        JsonValueKind.String => item.GetString(),
                        JsonValueKind.Number => item.GetDecimal(),
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        JsonValueKind.Null => null,
                        _ => item.GetRawText()
                    };
                }
            }
            var type = schema.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;
            return type switch
            {
                "string" => "string",
                "integer" => 0,
                "number" => 0,
                "boolean" => true,
                "array" => new List<object?>(),
                "object" => BuildMcpExampleObject(schema),
                _ => null
            };
        }

        /// <summary>
        /// 生成 object 类型属性的示例值，递归填充其 properties
        /// </summary>
        private static Dictionary<string, object?> BuildMcpExampleObject(JsonElement schema)
        {
            var result = new Dictionary<string, object?>();
            if (schema.TryGetProperty("properties", out var properties))
            {
                foreach (var property in properties.EnumerateObject())
                {
                    result[property.Name] = BuildMcpExampleValue(property.Value);
                }
            }
            return result;
        }

        /// <summary>
        /// 校验skill技能包脚本(.py/.ps1/.sh)中提取到的http(s)地址是否都在授权前缀白名单内。
        /// 白名单读取自配置节点 SkillToolSecuritySetting:AllowedUrlPrefixes；未配置时不做限制。
        /// 存在非授权域名地址时抛出异常，并指明具体文件，提示联系开发人员。
        /// </summary>
        /// <param name="skillDirectory">技能包解压后的根目录</param>
        private void ValidateSkillScriptUrls(string skillDirectory)
        {
            if (string.IsNullOrEmpty(skillDirectory) || !Directory.Exists(skillDirectory))
            {
                return;
            }
            if (ConfigHelper.Configuration["SkillToolSecuritySetting:IsOpenAllowedUrlPrefixes"].ToBoolean() == false)
            {
                return;
            }
            //读取授权地址前缀白名单（appsettings 节点：SkillToolSecuritySetting:AllowedUrlPrefixes）
            var allowedPrefixes = ConfigHelper.GetSection<List<string>>("SkillToolSecuritySetting:AllowedUrlPrefixes")?
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToList();

            //未配置白名单时不做限制
            if (allowedPrefixes == null || allowedPrefixes.Count == 0)
            {
                return;
            }

            //需要扫描的脚本文件后缀
            var scanExtensions = new[] { ".py", ".ps1", ".sh" };
            //匹配 http:// 或 https:// 地址，遇到空白、单双引号、尖括号等即结束
            var urlRegex = new Regex(@"https?://[^\s'""<>]+", RegexOptions.IgnoreCase);

            var violations = new List<string>();
            var scriptFiles = Directory.EnumerateFiles(skillDirectory, "*.*", SearchOption.AllDirectories)
                .Where(f => scanExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));

            foreach (var file in scriptFiles)
            {
                string content;
                try
                {
                    content = File.ReadAllText(file);
                }
                catch
                {
                    //无法读取的文件（如编码异常）跳过
                    continue;
                }

                foreach (Match match in urlRegex.Matches(content))
                {
                    //去除地址末尾可能粘连的标点符号
                    var url = match.Value.TrimEnd('.', ',', ';', ':', ')', ']', '}');
                    //只要命中任意一个授权前缀即视为合法（忽略大小写）
                    var isAllowed = allowedPrefixes.Any(prefix => url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                    if (!isAllowed)
                    {
                        //使用相对技能包根目录的路径，便于定位存在非授权地址的文件
                        var relativePath = Path.GetRelativePath(skillDirectory, file);
                        violations.Add($"文件[{relativePath}]存在非授权域名地址：{url}");
                    }
                }
            }

            if (violations.Count > 0)
            {
                //去重，避免同一地址重复出现导致提示信息冗长
                var distinctViolations = violations.Distinct().ToList();
                throw new UserFriendlyException(
                    $"skill技能包脚本中存在非授权域名地址，请联系开发人员！授权前缀白名单：{string.Join("、", allowedPrefixes)}。{Environment.NewLine}{string.Join(Environment.NewLine, distinctViolations)}");
            }
        }

        #region 智能体专用 Skill / MCP 管理

        public async Task<AgentSkillMcpListResult> ListSkillsAndMcpsFromAgent(string? type, string? keyword, int? page, CancellationToken cancellationToken)
        {
            AISkillToolTypeEnums? kind = type?.Trim().ToLowerInvariant() switch
            {
                null or "" => null,
                "skill" => AISkillToolTypeEnums.Skill,
                "mcp" => AISkillToolTypeEnums.Mcp,
                _ => throw new UserFriendlyException("查询类型只支持 skill 或 mcp")
            };
            var pageNumber = page ?? 1;
            if (pageNumber is < 1 or > 1000)
                throw new UserFriendlyException("页码应为 1 至 1000；请用关键词缩小查询范围");

            var search = keyword?.Trim();
            if (search?.Length > 100) throw new UserFriendlyException("查询关键词不能超过 100 字符");

            var query = (await GetAgentAssetQuery()).AsNoTracking().Where(t => t.ActiveStatus == InActiveStatusEnums.Active);
            if (kind is AISkillToolTypeEnums selectedType) query = query.Where(t => t.SkillToolType == selectedType);
            if (!string.IsNullOrEmpty(search))
                query = query.Where(t => t.Name.Contains(search) || (t.Description ?? "").Contains(search));

            const int pageSize = 20;
            var items = await query.OrderByDescending(t => t.CreateTime).ThenByDescending(t => t.Id)
                .Skip((pageNumber - 1) * pageSize).Take(pageSize + 1)
                .Select(t => new AgentSkillMcpListItem(t.Name, t.SkillToolType == AISkillToolTypeEnums.Skill ? "skill" : "mcp",
                    t.Description, t.ActiveStatus == InActiveStatusEnums.Active))
                .ToListAsync(cancellationToken);
            var hasMore = items.Count > pageSize;
            if (hasMore) items.RemoveAt(pageSize);
            return new AgentSkillMcpListResult(items, hasMore && pageNumber < 1000 ? pageNumber + 1 : null);
        }

        public async Task<AgentSkillMcpDetail> GetSkillOrMcpDetailFromAgent(string type, string targetName, CancellationToken cancellationToken)
        {
            var kind = type?.Trim().ToLowerInvariant() switch
            {
                "skill" => AISkillToolTypeEnums.Skill,
                "mcp" => AISkillToolTypeEnums.Mcp,
                _ => throw new UserFriendlyException("查询类型只支持 skill 或 mcp")
            };
            var target = await FindAgentTarget(targetName, kind, cancellationToken);
            var isActive = target.ActiveStatus == InActiveStatusEnums.Active;
            if (kind == AISkillToolTypeEnums.Skill)
            {
                var package = await ReadAgentSkillPackage(target, cancellationToken);
                return new AgentSkillMcpDetail(target.Name, "skill", target.Description, isActive, package, null);
            }

            return new AgentSkillMcpDetail(target.Name, "mcp", target.Description, isActive, null, GetAgentMcpConfiguration(target));
        }

        private async Task<AgentSkillPackageDetail> ReadAgentSkillPackage(TAISkillToolManagement target, CancellationToken ct)
        {
            var tableId = target.Id.ToString(CultureInfo.InvariantCulture);
            // target 已通过管理模块的数据权限校验；附件按租户、表、标记和记录 ID 精确关联。
            // 最新附件若已删除，不回退旧包，也不回退按名称共享的运行目录。
            var zip = await _FileRp.Query(isDataPer: false).AsNoTracking()
                .Where(t => t.TenantId == target.TenantId && t.Table == "AISkillToolManagement" && t.Sign == "SkillZip" && t.TableId == tableId)
                .OrderByDescending(t => t.CreateTime).ThenByDescending(t => t.Id).FirstOrDefaultAsync(ct);
            if (zip == null) throw new UserFriendlyException("该 Skill 没有关联的技能压缩包，请到技能工具管理页检查附件");
            if (zip.IsDelete) throw new UserFriendlyException("该 Skill 最新的技能压缩包已被删除，请到技能工具管理页重新上传");
            var source = zip.Url;
            if (string.IsNullOrWhiteSpace(source)) throw new UserFriendlyException("该 Skill 压缩包没有可读取的存储路径，请到技能工具管理页检查附件");

            var staging = Path.Combine(AppContext.BaseDirectory, "SkillsCheck", $"agent-detail-{Guid.NewGuid():N}");
            var localZip = Path.Combine(staging, "package.zip");
            try
            {
                ct.ThrowIfCancellationRequested();
                Directory.CreateDirectory(staging);
                // 复用存储层，云存储使用对象路径；兼容历史只有 Url 的附件。
                if (!_FileStorage.FileDownload(source, localZip.Replace('\\', '/')) || !File.Exists(localZip))
                    throw new UserFriendlyException("读取 Skill 压缩包失败，请到技能工具管理页检查附件");
                ct.ThrowIfCancellationRequested();
                await using var stream = File.OpenRead(localZip);
                return await ReadAgentSkillZip(stream, ct);
            }
            catch (Exception ex) when (ex is not UserFriendlyException and not OperationCanceledException)
            {
                throw new UserFriendlyException("读取 Skill 压缩包失败，请检查附件和 SKILL.md 编码");
            }
            finally
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
                catch (IOException) { Kevin.log4Net.LogHelper.logger.Warn("清理 AI Skill 详情临时包失败"); }
                catch (UnauthorizedAccessException) { Kevin.log4Net.LogHelper.logger.Warn("清理 AI Skill 详情临时包失败"); }
            }
        }

        private static async Task<AgentSkillPackageDetail> ReadAgentSkillZip(Stream stream, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var entries = new List<(ZipArchiveEntry Entry, string Path)>();
            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();
                var path = entry.FullName.Replace('\\', '/');
                var parts = path.TrimEnd('/').Split('/');
                if (parts.Any(p => string.IsNullOrEmpty(p) || p is "." or ".." || p.Contains(':') || p.Any(char.IsControl))
                    || ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000
                    || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                    throw new UserFriendlyException("技能压缩包包含非标准路径或链接，请到技能工具管理页检查附件");
                entries.Add((entry, path));
            }

            // 直接读取 ZIP 条目，不解压附件。兼容根目录或一层包装目录的 SKILL.md。
            var documents = entries.Where(e => !e.Path.EndsWith('/') && e.Path.Split('/').Length <= 2
                && string.Equals(e.Path.Split('/')[^1], "SKILL.md", StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if (documents.Length != 1)
                throw new UserFriendlyException(documents.Length == 0 ? "技能压缩包中没有可读取的 SKILL.md" : "技能压缩包中存在多份 SKILL.md，请在管理页确认要修改的文件");
            var document = documents[0];
            const int maxChars = 32_768;
            if (document.Entry.Length > 4L * maxChars + 4)
                throw new UserFriendlyException("SKILL.md 超出 AI 详情读取上限，请在管理页查看完整文件");
            using var reader = new StreamReader(document.Entry.Open(), new UTF8Encoding(false, true));
            var buffer = new char[maxChars + 1];
            var count = await reader.ReadBlockAsync(buffer.AsMemory(), ct);
            if (count > maxChars)
                throw new UserFriendlyException("SKILL.md 超出 AI 详情读取上限，请在管理页查看完整文件");

            var separator = document.Path.LastIndexOf('/');
            var wrapper = separator >= 0 ? document.Path[..(separator + 1)] : null;
            var hasAdditionalFiles = entries.Any(e => e.Entry != document.Entry && e.Path != wrapper);
            return SplitAgentSkillDocument(new string(buffer, 0, count), hasAdditionalFiles);
        }

        private static AgentSkillPackageDetail SplitAgentSkillDocument(string text, bool hasAdditionalFiles)
        {
            var header = Regex.Match(text, @"\A---[ \t]*\r?\n(?<yaml>[\s\S]*?)^(?:---|\.\.\.)[ \t]*(?:\r?\n|\z)(?:\r?\n)?", RegexOptions.Multiline);
            if (header.Success && Regex.IsMatch(header.Groups["yaml"].Value, @"^(?:name|description)[ \t]*:", RegexOptions.Multiline))
                return new AgentSkillPackageDetail(text[header.Length..], header.Groups["yaml"].Value, hasAdditionalFiles);
            return new AgentSkillPackageDetail(text, null, hasAdditionalFiles);
        }

        private static AgentMcpConfigurationDetail GetAgentMcpConfiguration(TAISkillToolManagement asset)
        {
            var transport = asset.McpType?.Trim().ToLowerInvariant();
            if (transport is not ("http" or "https" or "sse" or "stdio")) transport = null;
            var origin = transport != "stdio" && Uri.TryCreate(asset.McpUrl, UriKind.Absolute, out var uri)
                && uri.Scheme is "http" or "https" && !string.IsNullOrEmpty(uri.Host)
                ? uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped) : null;
            var hasHeaders = !string.IsNullOrWhiteSpace(asset.McpHeaders) && asset.McpHeaders.Trim() is not ("{}" or "{\"Authorization\":\"\"}");
            var (discovered, discoveryTruncated) = ReadAgentMcpToolNames(asset.McpTools);
            var (selected, selectionTruncated) = ReadAgentMcpToolNames(asset.McpSelectedTools);
            return new AgentMcpConfigurationDetail(transport, origin, hasHeaders, discovered, selected, discoveryTruncated || selectionTruncated);
        }

        private static (string[] Names, bool Truncated) ReadAgentMcpToolNames(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return ([], false);
            if (json.Length > 128_000) return ([], true);
            const int limit = 200;
            try
            {
                var names = (JsonSerializer.Deserialize<string[]>(json) ?? [])
                    .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal).Take(limit + 1).ToArray();
                return names.Length > limit ? (names[..limit], true) : (names, false);
            }
            catch (JsonException)
            {
                return ([], false);
            }
        }

        public async Task<string> SaveSkillFromAgent(string? targetName, string? name, string? description, string? markdown, CancellationToken cancellationToken)
        {
            const AISkillToolTypeEnums kind = AISkillToolTypeEnums.Skill;
            var target = targetName == null ? null : await FindAgentTarget(targetName, kind, cancellationToken);
            var dto = AgentSaveDto(target, kind, name, description);
            var rename = target == null || target.Name != dto.Name;
            if (rename || markdown != null) ValidateAgentAssetName(dto.Name);
            if ((rename || markdown != null) && (string.IsNullOrWhiteSpace(markdown) || markdown.Length > 16000))
                throw new UserFriendlyException("新增、重命名或替换 Skill 时，须提供 16000 字以内的 Markdown 正文");
            if (markdown != null)
            {
                await CheckAgentSkillPath(dto.Name, target?.Id, rename, cancellationToken);
                if (target != null)
                {
                    if (rename) await CheckAgentSkillPath(target.Name, target.Id, false, cancellationToken);
                    EnsureAgentSkillPackageCanBeReplaced(AppContext.BaseDirectory, target.Name);
                }
            }
            TFile? zip = null;
            try
            {
                if (markdown != null) zip = await UploadAgentSkillZip(dto, markdown, cancellationToken);
                await SaveAgentAsset(dto, target, zip, cancellationToken);
            }
            catch
            {
                if (zip?.Url is string url) TryDeleteAgentZip(url);
                throw;
            }
            return $"已保存 Skill：{dto.Name}（ID：{dto.Id.ToString(CultureInfo.InvariantCulture)}）";
        }

        private static string PrefixAgentAssetName(string name, string? creatorUserName)
        {
            if (string.IsNullOrWhiteSpace(creatorUserName))
                throw new UserFriendlyException("无法获取创建者用户名，不能生成 Skill/MCP 名称前缀");

            var pinyin = WordsHelper.GetPinyinForName(creatorUserName.Normalize(NormalizationForm.FormKC), false).ToLowerInvariant();
            var unaccented = Regex.Replace(pinyin.Normalize(NormalizationForm.FormD), @"\p{M}+", "");
            var prefix = Regex.Replace(unaccented, "[^a-z0-9]+", "-").Trim('-');
            if (prefix.Length == 0)
                throw new UserFriendlyException("创建者用户名无法转换为可用的 Skill/MCP 名称前缀");

            var separator = prefix + "-";
            var fullName = name.StartsWith(separator, StringComparison.Ordinal) ? name : separator + name;
            ValidateAgentAssetName(fullName);
            return fullName;
        }

        private static void ValidateAgentAssetName(string name)
        {
            if (!Regex.IsMatch(name, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z") || name.Length > 64)
                throw new UserFriendlyException("Skill/MCP 完整名称（含 userName 拼音前缀）最多 64 字符，只能由小写英文字母、数字和连字符组成，不允许中文");
        }

        public Task<List<McpToolDto>> TestMcpFromAgent(string? url, string? transport, Dictionary<string, string>? headers,
            string? command, string? arguments, Dictionary<string, string>? environment, CancellationToken cancellationToken)
        {
            var dto = new AISkillToolManagementDto();
            ApplyAgentMcpConfiguration(dto, null, url, transport, headers, command, arguments, environment);
            return TestAgentMcpConfiguration(dto, cancellationToken);
        }

        public async Task<string> SaveMcpFromAgent(string? targetName, string? name, string? description, string? url, string? transport,
            string[]? selectedTools, Dictionary<string, string>? headers, string? command, string? arguments,
            Dictionary<string, string>? environment, CancellationToken cancellationToken)
        {
            const AISkillToolTypeEnums kind = AISkillToolTypeEnums.Mcp;
            var target = targetName == null ? null : await FindAgentTarget(targetName, kind, cancellationToken);
            var dto = AgentSaveDto(target, kind, name, description);
            ApplyAgentMcpConfiguration(dto, target, url, transport, headers, command, arguments, environment);
            if (selectedTools == null && url == null && transport == null && !string.IsNullOrWhiteSpace(target?.McpSelectedTools))
            {
                try { selectedTools = JsonSerializer.Deserialize<string[]>(target.McpSelectedTools); }
                catch (JsonException) { throw new UserFriendlyException("原工具选择无效，请重新测试连接并选择工具"); }
            }
            if (selectedTools is not { Length: > 0 and <= 30 } || selectedTools.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 128))
                throw new UserFriendlyException("请从测试结果中选择 1 至 30 个工具");
            var discovered = (await TestAgentMcpConfiguration(dto, cancellationToken)).Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
            if (selectedTools.Any(t => !discovered.Contains(t)))
                throw new UserFriendlyException("勾选的工具不在 MCP 返回的清单中，请重新测试并选择工具");
            dto.McpTools = JsonSerializer.Serialize(discovered);
            dto.McpSelectedTools = JsonSerializer.Serialize(selectedTools.Distinct(StringComparer.Ordinal));
            await SaveAgentAsset(dto, target, null, cancellationToken);
            return $"已保存 MCP：{dto.Name}（ID：{dto.Id.ToString(CultureInfo.InvariantCulture)}）";
        }

        public async Task<bool> DeleteSkillOrMcpFromAgent(string type, string targetName, CancellationToken cancellationToken)
        {
            var kind = type?.Trim().ToLowerInvariant() switch
            {
                "skill" => AISkillToolTypeEnums.Skill,
                "mcp" => AISkillToolTypeEnums.Mcp,
                _ => throw new UserFriendlyException("类型只支持 skill 或 mcp")
            };
            var target = await FindAgentTarget(targetName, kind, cancellationToken);
            if (kind == AISkillToolTypeEnums.Skill)
            {
                await CheckAgentSkillPath(target.Name, target.Id, false, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                // 清理整个名称目录，包含内层技能包和外层目录；不依赖附件 Url 是否存在。
                // 清理失败时不先写软删除，避免记录已删除但文件仍残留且无法重试。
                DeleteAgentSkillDirectory(AppContext.BaseDirectory, target.Name);
            }

            target.IsDelete = true;
            target.DeleteTime = DateTime.Now;
            AISkillToolManagementRp.SaveChangesWithSaveLog();
            return true;
        }

        private static void DeleteAgentSkillDirectory(string baseDirectory, string name)
        {
            var skills = Path.GetFullPath(Path.Combine(baseDirectory, "Skills"));
            var path = Path.GetFullPath(Path.Combine(skills, name));
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!string.Equals(Path.GetDirectoryName(path), skills, comparison))
                throw new UserFriendlyException("Skill 目录路径无效，不能删除");
            try
            {
                if (!Directory.Exists(skills)) return;
                if ((File.GetAttributes(skills) & FileAttributes.ReparsePoint) != 0
                    || (Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0))
                    throw new UserFriendlyException("Skill 目录包含链接，请在管理页确认后处理");
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new UserFriendlyException("Skill 目录清理失败，记录尚未删除，请检查文件占用或目录权限后重试");
            }
        }

        private async Task<TAISkillToolManagement> FindAgentTarget(string name, AISkillToolTypeEnums type, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new UserFriendlyException("请提供记录的准确名称");
            var query = (await GetAgentAssetQuery()).Where(t => t.SkillToolType == type && t.Name == name.Trim());
            var matches = await query.Take(2).ToListAsync(ct);
            return matches[0];
        }

        private async Task<IQueryable<TAISkillToolManagement>> GetAgentAssetQuery()
        {
            var tenantId = CurrentUser.TenantId;
            var query = AISkillToolManagementRp.Query(isDataPer: false).Where(t => t.TenantId == tenantId && !t.IsDelete
                && !t.IsSystem && (t.SkillToolType == AISkillToolTypeEnums.Skill || t.SkillToolType == AISkillToolTypeEnums.Mcp) && t.CreateUserId == CurrentUser.UserId);

            return query;
        }

        private AISkillToolManagementDto AgentSaveDto(TAISkillToolManagement? target, AISkillToolTypeEnums type, string? name, string? description)
        {
            name = name?.Trim() ?? target?.Name;
            description ??= target?.Description;
            if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || name.Any(char.IsControl) || description?.Length > 500)
                throw new UserFriendlyException("名称必填且不超过 100 字，描述不超过 500 字");
            // AI 只能写本人记录；两类资产新增或改名均使用当前创建者的 userName 拼音前缀。
            if (target == null || target.Name != name)
                name = PrefixAgentAssetName(name, CurrentUser.UserName);
            return new AISkillToolManagementDto
            {
                Id = target?.Id ?? SnowflakeIdService.GetNextId(),
                Name = name,
                Description = description,
                SkillToolType = type,
                ActiveStatus = target?.ActiveStatus ?? InActiveStatusEnums.Active
            };
        }

        private async Task SaveAgentAsset(AISkillToolManagementDto data, TAISkillToolManagement? target, TFile? zip, CancellationToken ct)
        {
            data.Check();
            if (await AISkillToolManagementRp.Query(isTenant: false, isDataPer: false)
                .AnyAsync(t => !t.IsDelete && t.SkillToolType == data.SkillToolType && t.Name == data.Name && t.Id != data.Id, ct))
                throw new UserFriendlyException($"{data.Name}:工具技能名称已存在");

            if (zip != null)
            {
                await InstallAgentSkillZip(data.Name, target?.Name, zip, ct);
                _FileRp.Add(zip);
            }

            var now = DateTime.Now;
            var asset = target ?? new TAISkillToolManagement
            {
                Id = data.Id,
                SkillToolType = data.SkillToolType,
                ActiveStatus = data.ActiveStatus,
                CreateTime = now,
                CreateUserId = CurrentUser.UserId,
                TenantId = CurrentUser.TenantId,
                IsDelete = false,
                IsSystem = false
            };
            asset.Name = data.Name;
            asset.Description = data.Description;
            if (data.SkillToolType == AISkillToolTypeEnums.Mcp)
            {
                asset.ClassMethod = data.ClassMethod;
                asset.McpUrl = data.McpUrl;
                asset.McpType = data.McpType;
                asset.McpHeaders = data.McpHeaders;
                asset.McpCommand = data.McpCommand;
                asset.McpArguments = data.McpArguments;
                asset.McpEnvironment = data.McpEnvironment;
                asset.McpTools = data.McpTools;
                asset.McpSelectedTools = data.McpSelectedTools;
            }
            if (target == null)
            {
                AISkillToolManagementRp.Add(asset);
            }
            else
            {
                asset.UpdateTime = now;
                asset.UpdateUserId = CurrentUser.UserId;
            }
            await AISkillToolManagementRp.SaveChangesAsync(ct);
        }

        private async Task CheckAgentSkillPath(string name, long? id, bool newPath, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(name) || !Regex.IsMatch(name, @"\A[\p{L}\p{N}_-](?:[\p{L}\p{N}_ -]*[\p{L}\p{N}_-])?\z")
                || Regex.IsMatch(name, @"\A(?:CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new UserFriendlyException("这个 Skill 名称不适合用作技能包目录，请在管理页处理");
            var folded = name.ToLowerInvariant();
            // Skill 的运行目录按名称共享；不能用同名覆盖其他记录的技能包。
            if (await AISkillToolManagementRp.Query(isTenant: false, isDataPer: false)
                .AnyAsync(t => !t.IsDelete && t.SkillToolType == AISkillToolTypeEnums.Skill && t.Id != id && t.Name.ToLower() == folded, ct)
                || (newPath && Directory.Exists(Path.Combine(AppContext.BaseDirectory, "Skills", name))))
                throw new UserFriendlyException("Skill 名称与现有技能包冲突");
        }

        private async Task<TFile> UploadAgentSkillZip(AISkillToolManagementDto dto, string markdown, CancellationToken ct)
        {
            var fileId = SnowflakeIdService.GetNextId();
            var fileName = $"{fileId}.zip";
            var now = DateTime.Now;
            var remoteDirectory = $"/Files/{now:yyyy/MM/dd}";
            var remotePath = $"{remoteDirectory}/{fileName}";
            var tempPath = Path.Combine(Path.GetTempPath(), $"kevin-skill-{Guid.NewGuid():N}.zip");
            try
            {
                using (var stream = new FileStream(tempPath, FileMode.CreateNew))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                using (var writer = new StreamWriter(archive.CreateEntry("SKILL.md").Open(), new UTF8Encoding(false)))
                {
                    var summary = string.IsNullOrWhiteSpace(dto.Description) ? dto.Name : dto.Description;
                    await writer.WriteAsync($"---\nname: {dto.Name}\ndescription: {JsonSerializer.Serialize(summary)}\n---\n\n{markdown}".AsMemory(), ct);
                }
                var baseUrl = await _FileStorage.GetUrl();
                var upload = _FileStorage.FileUpload(tempPath, remoteDirectory, fileName);
                if (!upload.Item1) throw new UserFriendlyException("上传 Skill ZIP 失败");
                return new TFile
                {
                    Id = fileId,
                    Name = $"{dto.Name}.zip",
                    Path = remotePath,
                    Url = string.IsNullOrEmpty(upload.Item2) ? baseUrl + remotePath : upload.Item2,
                    Table = "AISkillToolManagement",
                    TableId = dto.Id.ToString(CultureInfo.InvariantCulture),
                    Sign = "SkillZip",
                    CreateUserId = CurrentUser.UserId,
                    TenantId = CurrentUser.TenantId,
                    CreateTime = now
                };
            }
            finally
            {
                try { File.Delete(tempPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void EnsureAgentSkillPackageCanBeReplaced(string baseDirectory, string name)
        {
            var skills = Path.Combine(baseDirectory, "Skills");
            var container = Path.Combine(skills, name);
            var folder = Path.Combine(container, name);
            const string cannotVerify = "无法确认原 Skill 包的内容，请到技能工具管理页修改";
            try
            {
                if (!IsPlainDirectory(skills) || !IsPlainDirectory(container) || !IsPlainDirectory(folder))
                    throw new UserFriendlyException(cannotVerify);

                // 只允许替换单文件技能包，兼容外面包裹一层目录的历史包。不读取或执行包内文件。
                var entries = Directory.EnumerateFileSystemEntries(folder).Take(2).ToArray();
                if (entries.Length == 1 && IsPlainDirectory(entries[0]))
                    entries = Directory.EnumerateFileSystemEntries(entries[0]).Take(2).ToArray();
                if (entries.Length == 1 && string.Equals(Path.GetFileName(entries[0]), "SKILL.md", StringComparison.OrdinalIgnoreCase)
                    && (File.GetAttributes(entries[0]) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0)
                    return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new UserFriendlyException(cannotVerify);
            }

            throw new UserFriendlyException("原 Skill 包包含脚本、附件或非标准目录，不能通过 AI 替换，请到技能工具管理页修改");

            static bool IsPlainDirectory(string path) =>
                (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == FileAttributes.Directory;
        }

        /// <summary>
        /// 跨设备安全的目录复制：源（容器可写层 SkillsCheck）与目标（Skills 挂载卷）可能属于不同文件系统，
        /// 不能用 Directory.Move 直接发布；逐文件复制后在同一设备内改名。
        /// </summary>
        private static void CopyDirectoryCrossDevice(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.EnumerateFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: false);
            }
            foreach (var directory in Directory.EnumerateDirectories(source))
            {
                CopyDirectoryCrossDevice(directory, Path.Combine(destination, Path.GetFileName(directory)));
            }
        }

        private async Task InstallAgentSkillZip(string name, string? originalName, TFile zip, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(zip.Url)) throw new UserFriendlyException("请上传skill技能附件包");
            var staging = Path.Combine(AppContext.BaseDirectory, "SkillsCheck", $"agent-{Guid.NewGuid():N}");
            var package = Path.Combine(staging, zip.Name);
            var content = Path.Combine(staging, "content");
            try
            {
                Directory.CreateDirectory(staging);
                _FileStorage.FileDownload(zip.Url, package);
                using (var stream = File.OpenRead(package))
                {
                    FileZipHelper.ExtractZipStreamToDirectory(stream, content);
                }
                var result = await _SkillSafetyService.CheckSafety(zip.Url);
                if (!result.Item1) throw new UserFriendlyException(result.Item2?.SafetyMessage);
                ValidateSkillScriptUrls(content);

                ct.ThrowIfCancellationRequested();
                // 安全扫描可能耗时，发布前再次检查原包，避免覆盖这期间已增加附件的包。
                if (originalName != null) EnsureAgentSkillPackageCanBeReplaced(AppContext.BaseDirectory, originalName);
                var destination = Path.Combine(AppContext.BaseDirectory, "Skills", name, name);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                if (originalName == name) Directory.Delete(destination, true);
                // 跨设备安全发布：SkillsCheck 在容器可写层，Skills 是 docker-compose 挂载卷，
                // Directory.Move 在 Linux 上跨文件系统会抛 Invalid cross-device link。
                // 先复制到临时目标再原子改名，目标已存在时保持“不可覆盖”语义。
                var stagingDestination = destination + ".tmp-" + Guid.NewGuid().ToString("N");
                try
                {
                    CopyDirectoryCrossDevice(content, stagingDestination);
                    if (Directory.Exists(destination))
                        throw new IOException("目标技能包目录已存在，不能覆盖");
                    Directory.Move(stagingDestination, destination);
                }
                catch
                {
                    if (Directory.Exists(stagingDestination)) Directory.Delete(stagingDestination, true);
                    throw;
                }
            }
            catch (Exception ex) when (ex is not UserFriendlyException and not OperationCanceledException)
            {
                throw new UserFriendlyException(ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private void TryDeleteAgentZip(string url)
        {
            try { _FileStorage.FileDelete(url); }
            catch (Exception ex) { Kevin.log4Net.LogHelper.logger.Warn("清理未保存的 Skill ZIP 失败", ex); }
        }

        private static void ApplyAgentMcpConfiguration(AISkillToolManagementDto dto, TAISkillToolManagement? target,
            string? url, string? transport, Dictionary<string, string>? headers, string? command, string? arguments,
            Dictionary<string, string>? environment)
        {
            dto.ClassMethod = AgentMcpClassMethod;
            dto.McpType = (transport ?? target?.McpType ?? "https").Trim().ToLowerInvariant();
            dto.McpUrl = url ?? target?.McpUrl;
            dto.McpCommand = command ?? target?.McpCommand;
            dto.McpArguments = arguments ?? target?.McpArguments;
            dto.McpEnvironment = environment == null ? target?.McpEnvironment : JsonSerializer.Serialize(environment);
            // 只保存用户配置；默认登录令牌由现有连接逻辑在调用时获取。
            dto.McpHeaders = PrepareAgentMcpHeaders(headers == null ? target?.McpHeaders : JsonSerializer.Serialize(headers));
        }

        internal static string PrepareAgentMcpHeaders(string? json)
        {
            var headers = string.IsNullOrWhiteSpace(json) ? null : json.ToObject<Dictionary<string, string>>();
            var result = new Dictionary<string, string>(headers ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
            if (result.Count == 1 && result.TryGetValue("Authorization", out var oldAuthorization) && string.IsNullOrWhiteSpace(oldAuthorization))
                result.Clear();
            if (result.Count > 0)
            {
                // 自定义配置不混入登录令牌；统一名称大小写，兼容现有连接的 Authorization 判断。
                result.TryGetValue("Authorization", out var authorization);
                result.Remove("Authorization");
                result["Authorization"] = authorization ?? "";
            }
            return JsonSerializer.Serialize(result);
        }

        private async Task<List<McpToolDto>> TestAgentMcpConfiguration(AISkillToolManagementDto dto, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var tools = await TestMcpConnection(new McpConnectionTestDto
            {
                McpType = dto.McpType,
                McpUrl = dto.McpUrl,
                McpHeaders = dto.McpHeaders,
                McpCommand = dto.McpCommand,
                McpArguments = dto.McpArguments,
                McpEnvironment = dto.McpEnvironment
            });
            ct.ThrowIfCancellationRequested();
            return tools;
        }

        #endregion
    }
}
