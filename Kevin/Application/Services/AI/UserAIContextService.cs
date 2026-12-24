using kevin.AI.AgentFramework.Interfaces;
using kevin.Domain.Entities;
using kevin.Domain.Interfaces.IServices.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Text;

namespace kevin.Application.Services.AI
{
    /// <summary>
    /// 用户 AI 上下文服务：读取用户在个人中心配置的「身份设定 / 用户偏好」，
    /// 拼成稳定的系统提示词段落。拼装结果不随轮次变化，注入 system prompt 不会破坏跨轮提示词缓存。
    /// <para>
    /// 同时向智能体暴露「AI 代记」工具：模型从对话中识别出用户想长期保存的身份/偏好信息时，
    /// 调用 <see cref="SaveUserAIPreferenceAsync"/> 写回字段（对齐 WorkBuddy 用户级记忆的对话式录入）。
    /// </para>
    /// </summary>
    public class UserAIContextService : BaseService, IUserAIContextService
    {
        /// <summary>身份设定段标题</summary>
        private const string IdentityHeader = "## 当前用户身份设定";

        /// <summary>用户偏好段标题</summary>
        private const string PreferenceHeader = "## 当前用户偏好（始终遵守）";

        /// <summary>字段长度上限：与 TUserInfo 实体 StringLength(2000) 一致</summary>
        private const int MaxFieldLength = 2000;

        public IUserInfoRp userInfoRp { get; set; }

        /// <summary>
        /// AI 工具调用场景的用户上下文（UserId/TenantId/AIAppsId）：HTTP 请求与后台预热/定时任务均有 InitData 注入，
        /// 与 AIAgentMemoryService 工具方法同口径；未注入时 GetData().UserId 为 0，方法返回可读失败文案。
        /// </summary>
        public IAIShareInfoService aIShareInfoService { get; set; }

        /// <summary>
        /// 独立作用域工厂：SaveUserAIPreferenceAsync 是模型在对话中途调用的工具，
        /// 写入必须与请求作用域的 DbContext 解耦——共用同一上下文时，写失败会让本请求后续所有
        /// SaveChanges（含本轮回复落库）跟着失败，整轮对话内容丢失（与 AIAgentMemoryService 同口径）。
        /// </summary>
        private readonly IServiceScopeFactory _scopeFactory;

        public UserAIContextService(IHttpContextAccessor _httpContextAccessor, IUserInfoRp _userInfoRp, IAIShareInfoService _aIShareInfoService, IServiceScopeFactory scopeFactory) : base(_httpContextAccessor)
        {
            this.userInfoRp = _userInfoRp;
            this.aIShareInfoService = _aIShareInfoService;
            _scopeFactory = scopeFactory;
        }

        /// <summary>
        /// 按用户 Id 构建用户上下文提示词段落。定时任务等无请求上下文场景 CurrentUser 为空，
        /// 查库必须关闭租户/数据权限过滤（与 UserService.GetUserInfo 同口径）。
        /// </summary>
        public async Task<string?> BuildUserContextPromptAsync(long userId)
        {
            if (userId <= 0) return null;
            // isTenant=false,isDataPer=false：后台任务里没有租户与数据权限上下文，显式绕过过滤按 UserId 直查
            var info = await userInfoRp.Query(isTenant: false, isDataPer: false)
                .Where(t => t.UserId == userId && t.IsDelete == false)
                .FirstOrDefaultAsync();
            if (info == null) return null;
            var identity = string.IsNullOrWhiteSpace(info.AIIdentity) ? null : info.AIIdentity.Trim();
            var preference = string.IsNullOrWhiteSpace(info.AIPreference) ? null : info.AIPreference.Trim();
            if (identity == null && preference == null) return null;
            var sb = new StringBuilder();
            if (identity != null)
            {
                sb.Append(IdentityHeader).Append('\n').Append(identity);
            }
            if (preference != null)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(PreferenceHeader).Append('\n').Append(preference);
            }
            // 维护说明：告知模型以上身份/偏好由用户长期维护，身份已有内容时不能自动覆盖（须先询问用户；
            // 用户同意后用 SaveUserAIPreference 传 overwrite=true 更新）；用户要求记住新偏好时用工具追加，不重复记录已有规则
            sb.Append("\n（以上身份与偏好由用户长期维护：身份设定已有内容时不要自动覆盖，用户要求更新时须先询问用户，同意后用 SaveUserAIPreference（overwrite=true）覆盖，或引导用户到个人中心编辑；用户明确要求记住新偏好时，用 SaveUserAIPreference 工具追加，不重复记录已有规则）");
            return sb.ToString();
        }

        /// <summary>
        /// AI 工具方法：把模型从对话中识别出的内容写入用户的「身份设定 / 用户偏好」字段。
        /// <para>
        /// 写入策略（身份/偏好长期稳定，不轻易变动）：
        /// ①身份设定：字段为空时直接写入；已有内容且 overwrite=false 时拒绝并要求先询问用户，
        /// 用户明确同意后传 overwrite=true 覆盖为新内容；
        /// ②用户偏好换行追加 + 行级去重（逐行归一化比较，完全相同或互相包含的规则不重复记录）；
        /// ③追加后超长拒绝。读写都在同一独立作用域内完成（见 _scopeFactory 字段注释），
        /// 任何异常都转成可读文案返回，不向模型调用链抛异常。
        /// </para>
        /// </summary>
        /// <param name="type">identity（身份设定）或 preference（用户偏好）</param>
        /// <param name="content">要保存的具体内容（一句话精炼）</param>
        /// <param name="overwrite">仅 identity 生效：用户明确同意更新已有身份设定时传 true 覆盖</param>
        public async Task<string> SaveUserAIPreferenceAsync(string type, string content, bool overwrite = false)
        {
            var userId = aIShareInfoService.GetData().UserId;
            if (userId <= 0)
            {
                return "❌ 保存失败：无法获取当前用户，请在登录后使用。";
            }
            var field = ResolveField(type);
            if (field == null)
            {
                return "❌ 保存失败：type 必须为 identity（身份设定）或 preference（用户偏好）。";
            }
            var text = (content ?? "").Trim();
            if (text.Length == 0)
            {
                return "❌ 保存失败：内容不能为空。";
            }
            if (text.Length > MaxFieldLength)
            {
                return $"❌ 保存失败：内容过长（{text.Length} 字符），请精简到 {MaxFieldLength} 字符以内。";
            }
            var fieldLabel = field == AiProfileField.Identity ? "身份设定" : "用户偏好";
            var isIdentityUpdate = false;
            try
            {
                // 读写同一独立作用域（对齐 AIAgentMemoryService.UpdateMemoryAsync）：实体读出、修改、保存出自同一个隔离上下文
                using var scope = _scopeFactory.CreateScope();
                var writeRp = scope.ServiceProvider.GetRequiredService<IUserInfoRp>();
                var info = await writeRp.Query(isTenant: false, isDataPer: false)
                    .Where(t => t.UserId == userId && t.IsDelete == false)
                    .FirstOrDefaultAsync();
                var existing = info == null ? null : (field == AiProfileField.Identity ? info.AIIdentity : info.AIPreference);
                var existingTrim = string.IsNullOrWhiteSpace(existing) ? null : existing.Trim();
                if (field == AiProfileField.Identity)
                {
                    // 身份设定：为空直接写入；已有内容默认不自动覆盖——须先询问用户，用户明确同意后传 overwrite=true 才覆盖
                    if (existingTrim != null && !overwrite)
                    {
                        var preview = existingTrim.Length > 80 ? existingTrim.Substring(0, 80) + "…" : existingTrim;
                        return $"⚠️ 用户已有身份设定（{preview}）。不要自动覆盖，请先询问用户是否更新；用户明确同意后再调用本工具（type=identity，overwrite=true）覆盖，或引导用户到个人中心「AI 偏好与身份设定」编辑。";
                    }
                }
                else
                {
                    // 用户偏好：行级去重——逐行归一化比较，完全相同或互相包含的规则不重复追加；
                    // 换说法但语义重复的偏好由模型自行对照系统提示词中已有的偏好避免（已有偏好全文对模型可见）
                    if (existingTrim != null && ContainsSameLine(existingTrim, text))
                    {
                        return $"⚠️ 用户{fieldLabel}中已包含相同内容，无需重复保存。";
                    }
                }
                // 身份设定覆盖时直接替换为新内容；其余情况（首次写入）与偏好追加均为拼接
                var merged = field == AiProfileField.Identity
                    ? text
                    : (existingTrim == null ? text : existingTrim + "\n" + text);
                isIdentityUpdate = field == AiProfileField.Identity && existingTrim != null;
                if (merged.Length > MaxFieldLength)
                {
                    return $"❌ 保存失败：{fieldLabel}已有 {existingTrim!.Length} 字符，追加后超过 {MaxFieldLength} 字符上限。请先转告用户可到个人中心「AI 偏好与身份设定」整理现有内容。";
                }
                if (info == null)
                {
                    info = new TUserInfo
                    {
                        Id = SnowflakeIdService.GetNextId(),
                        IsDelete = false,
                        CreateTime = DateTime.Now,
                        CreateUserId = userId,
                        UserId = userId,
                    };
                    writeRp.Add(info);
                }
                else
                {
                    info.UpdateTime = DateTime.Now;
                    info.UpdateUserId = userId;
                }
                if (field == AiProfileField.Identity)
                {
                    info.AIIdentity = merged;
                }
                else
                {
                    info.AIPreference = merged;
                }
                await writeRp.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[UserAIContext] 保存用户{fieldLabel}失败（不影响对话）：{ex.Message}");
                return $"❌ 保存失败：数据库写入异常，请稍后重试。";
            }
            return isIdentityUpdate
                ? $"✅ 已更新用户{fieldLabel}：{text}"
                : $"✅ 已记住并写入用户{fieldLabel}：{text}";
        }

        /// <summary>
        /// 解析字段类型：宽容匹配 identity/aiIdentity/身份 与 preference/aiPreference/偏好，非法值返回 null
        /// </summary>
        private static AiProfileField? ResolveField(string type)
        {
            var t = (type ?? "").Trim().ToLowerInvariant();
            if (t is "identity" or "aiidentity" or "身份" or "身份设定") return AiProfileField.Identity;
            if (t is "preference" or "aipreference" or "偏好" or "用户偏好") return AiProfileField.Preference;
            return null;
        }

        /// <summary>
        /// 行级去重：把现有偏好按行拆分逐行归一化比较，待写内容与任一行完全相同或互相包含即视为重复
        /// </summary>
        private static bool ContainsSameLine(string existing, string incoming)
        {
            var text = incoming.Trim();
            foreach (var raw in existing.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (string.Equals(line, text, StringComparison.OrdinalIgnoreCase)) return true;
                if (line.Contains(text, StringComparison.OrdinalIgnoreCase) || text.Contains(line, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>目标字段枚举：身份设定 / 用户偏好</summary>
        private enum AiProfileField
        {
            Identity,
            Preference
        }
    }
}
