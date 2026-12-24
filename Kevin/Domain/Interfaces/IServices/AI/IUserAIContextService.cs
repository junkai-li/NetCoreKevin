namespace kevin.Domain.Interfaces.IServices.AI
{
    /// <summary>
    /// 用户 AI 上下文服务：把用户在个人中心配置的「身份设定 / 用户偏好」拼成系统提示词段落，
    /// 注入所有平台内智能体对话链路（主对话、预热、子智能体、定时任务等）。
    /// </summary>
    public interface IUserAIContextService : IBaseService
    {
        /// <summary>
        /// 按用户 Id 构建用户上下文提示词段落（身份设定 + 用户偏好）。
        /// 用户不存在或两项均为空时返回 null；userId &lt;= 0（无请求上下文的后台任务）返回 null。
        /// </summary>
        /// <param name="userId">用户 Id</param>
        /// <returns>可直接追加到系统提示词的文本块；null 表示无内容</returns>
        Task<string?> BuildUserContextPromptAsync(long userId);

        /// <summary>
        /// AI 工具方法：把模型从对话中识别出的内容写入用户的「身份设定 / 用户偏好」字段
        /// （对齐 WorkBuddy“说一句就让 AI 记住”的用户级记忆能力）。
        /// <para>
        /// identity：字段为空时直接写入；已有内容且 overwrite=false 时拒绝并提示先询问用户，
        /// overwrite=true 时覆盖为新内容。preference：追加 + 行级去重，不支持覆盖。
        /// 写入失败返回可读文案而不抛异常，避免影响本轮对话落库。
        /// </para>
        /// </summary>
        /// <param name="type">identity（身份设定）或 preference（用户偏好）</param>
        /// <param name="content">要保存的具体内容（一句话精炼）</param>
        /// <param name="overwrite">仅 identity 生效：用户明确同意更新已有身份设定时传 true 覆盖</param>
        /// <returns>给模型看的执行结果文案（✅/⚠️/❌）</returns>
        Task<string> SaveUserAIPreferenceAsync(string type, string content, bool overwrite = false);
    }
}
