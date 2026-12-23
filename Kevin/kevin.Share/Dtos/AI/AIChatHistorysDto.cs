using kevin.Domain.Share.Dtos.Bases;
using kevin.Domain.Share.Enums;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 聊天记录
    /// </summary>
    public class AIChatHistorysDto : CD_User_Dto
    {
        /// <summary>
        /// 对话id
        /// </summary>
        public long AIChatsId { get; set; }
        public virtual string? AIChats { get; set; }

        /// <summary>
        /// 消息内容
        /// </summary> 
        [Description("消息内容")]
        public String Content { get; set; } = "";

        /// <summary>
        /// 发送是true  接收是false
        /// </summary>
        [Description("发送是true  接收是false")]
        public Boolean IsSend { get; set; } = false;

        /// <summary>
        /// 1非流式 2.流式
        /// </summary>
        [Description("发送是true  接收是false")]
        public int MsgType { get; set; } = 1;


        /// <summary>
        /// 是否联网搜索
        /// </summary>
        [Description("是否联网搜索")]
        public Boolean IsOnlineSearch { get; set; } = false;
        /// <summary>
        ///AI思考过程
        /// </summary>
        [Description("思考过程")]
        public String? AIReasoningContent { get; set; }

        /// <summary>
        ///AI工具调用过程
        /// </summary>
        [Description("AI工具调用过程")]
        public String? AIToolsContent { get; set; }

        /// <summary>
        /// 文件名
        /// </summary>
        [Description("文件名s,多个用,隔开")]
        public String? FileNames { get; set; }
        /// <summary>
        ///发送的文件urls
        /// </summary>
        [Description("发送的文件urls,多个用,隔开")]
        public String? ContentFileUrls { get; set; }

        /// <summary>
        /// 输入消耗的token数
        /// </summary>
        [Description("输入消耗的token数")]
        public long? InputTokenCount { get; set; }

        /// <summary>
        /// 输出消耗的token数
        /// </summary>
        [Description("输出消耗的token数")]
        public long? OutputTokenCount { get; set; }

        /// <summary>
        /// 总消耗的token数
        /// </summary>
        [Description("总消耗的token数")]
        public long? TotalTokenCount { get; set; }

        /// <summary>
        /// 缓存中读取的输入标记的数量 缓存的输入标记应计入<see cref="InputTokenCount"/>中。
        /// </summary>
        [Description("缓存中读取的输入标记的token数量")]
        public long? CachedInputTokenCount { get; set; }

        /// <summary>
        /// “推理”/“思考”标记的数量
        /// by the model.
        /// </summary>
        /// <remarks>
        /// 推理标记应计入<see cref="OutputTokenCount"/>中。
        /// </remarks>
        [Description("“推理”/“思考”token数量")]
        public long? ReasoningTokenCount { get; set; }

        /// <summary>
        /// 本轮回复耗时（秒）
        /// </summary>
        [Description("耗时（秒）")]
        public double? DurationSeconds { get; set; }

        /// <summary>
        /// 相关日志记录
        /// </summary> 
        public List<AIChatHistorysBindLogDto> aIChatHistorysBindLogs { get; set; } = new List<AIChatHistorysBindLogDto>();

        /// <summary>
        /// 发送状态：0.正常 1.失败(可重试) 2.重试中
        /// </summary>
        [Description("发送状态 0.正常 1.失败可重试 2.重试中")]
        public AIChatHistorysSendStatusEnums SendStatus { get; set; } = AIChatHistorysSendStatusEnums.Success;

        /// <summary>
        /// 失败原因，仅 <see cref="SendStatus"/> 非正常时有值
        /// </summary>
        [Description("失败原因")]
        public String? FailReason { get; set; }

        /// <summary>
        /// 该提问已重试次数
        /// </summary>
        [Description("已重试次数")]
        public int RetryCount { get; set; }

        /// <summary>
        /// 重试来源：前端点红色重试按钮时回传上次失败的提问记录Id，服务端据此废弃旧的失败问答并累加重试次数。
        /// <para>不落库，仅作为 <c>Add</c> 的入参使用，为 0 表示这是一次普通发送。</para>
        /// </summary>
        public long RetryOfId { get; set; }

        /// <summary>
        /// 是否开启推荐问题：本轮一开始就后台“二次问一次 AI”（只看用户提问，与本轮回答并行）生成 3 个追问建议，
        /// 回答结束后经流式通道 <c>recommendmsg</c> 事件下发。
        /// <para>
        /// 该开关本身不落库；推荐结果不写聊天记录正文，只以一条绑定日志（日志类型 5）挂在回复记录上：
        /// 既供前端历史回显，也会作为下一轮的“上一轮推荐追问”上下文回给模型，以便“用你推荐的第二个问题”这类指代能被理解。
        /// </para>
        /// </summary>
        [Description("是否开启推荐问题")]
        public Boolean IsRecommendQuestion { get; set; } = false;

        /// <summary>
        /// 外部客户端声明的工具白名单（OpenAI 兼容接口的 tools 字段）：非空时本轮工具收敛为
        /// 智能体已配置工具中命中声明的部分（命中即由服务端执行），未声明的工具本轮不挂载；未命中的声明直接忽略。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        public List<AIExternalToolDto>? ExternalTools { get; set; }

        /// <summary>
        /// 外部协议工具结果消息（OpenAI 兼容接口 role=tool 的续轮消息）：非空时本轮模型输入用它们
        /// 替代普通用户消息（该调用的 assistant 工具调用帧已随上一轮回复入库，历史会先行下发）。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        public List<AIExternalMessageDto>? ExternalMessages { get; set; }

        /// <summary>
        /// tool_choice 映射的本轮工具选择策略：auto / none / required / function（空=沿用默认 auto）。
        /// <para>仅 OpenAI 兼容接口使用，不落库。</para>
        /// </summary>
        public string? ToolMode { get; set; }

        /// <summary>tool_choice 指定函数时的函数名（<see cref="ToolMode"/> 为 function 时生效）</summary>
        public string? ToolModeFunctionName { get; set; }

        /// <summary>
        /// 会话工作模式：0.默认执行（官方 execute 模式） 1.计划（官方 plan 模式，先出计划待确认）。
        /// <para>会话级、仅作为本轮入参使用，不落库。</para>
        /// </summary>
        [Description("会话工作模式 0.默认执行 1.计划")]
        public int AgentMode { get; set; }

        /// <summary>
        /// 本轮追加挂载的知识库 Id 列表（字符串数字，非法忽略）：发送时临时叠加知识库检索工具，仅本轮生效，
        /// 与智能体默认绑定的 TAIApps.KmsId 合并挂载。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        [Description("本轮追加知识库Id列表，仅入参不落库")]
        public List<string>? SelectedKmsIds { get; set; }

        /// <summary>
        /// 本轮追加挂载的 Skill Id 列表（字符串数字，非法忽略）：发送时临时叠加技能，仅本轮生效，
        /// 与智能体默认绑定的 Skill 合并挂载。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        [Description("本轮追加Skill Id列表，仅入参不落库")]
        public List<string>? SelectedSkillIds { get; set; }

        /// <summary>
        /// 本轮追加挂载的 MCP Id 列表（字符串数字，非法忽略）：发送时临时叠加 MCP 服务，仅本轮生效，
        /// 与智能体默认绑定的 MCP 合并挂载（该 MCP 服务下勾选的工具列表照常生效）。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        [Description("本轮追加MCP Id列表，仅入参不落库")]
        public List<string>? SelectedMcpIds { get; set; }

        /// <summary>
        /// 忽略智能体默认绑定知识库 TAIApps.KmsId（仅本轮生效，true 时本轮只挂载追加的知识库）。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        [Description("忽略智能体默认知识库，仅入参不落库")]
        public bool ExcludeDefaultKmss { get; set; }

        /// <summary>
        /// 忽略智能体默认绑定 Skill（仅本轮生效，true 时本轮只挂载追加的技能）。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        [Description("忽略智能体默认技能，仅入参不落库")]
        public bool ExcludeDefaultSkills { get; set; }

        /// <summary>
        /// 发言智能体Id（群聊场景下 AI 回复对应的智能体，单智能体对话为空）
        /// </summary>
        public long? AuthorAppId { get; set; }

        /// <summary>
        /// 发言人名称（群聊场景下用于前端区分是哪位智能体在发言）
        /// </summary>
        public string? AuthorName { get; set; }

        /// <summary>
        /// 群聊发言轮次：0=主持人开场规划，1..N=成员发言轮次，N+1=总结；单智能体对话为空
        /// </summary>
        public int? Round { get; set; }

        /// <summary>
        /// 是否群聊总结发言（后端落库硬标志，历史接口直接带出，前端无需再按成员顺序推导）
        /// </summary>
        public bool IsGroupFinal { get; set; }

        /// <summary>
        /// 群聊@点名直答：用户指定某成员继续回复时传该成员的 AppId，
        /// 服务端跳过主持人开场规划与总结，只让被点名成员发言一次。
        /// <para>仅作为本轮入参使用，不落库。</para>
        /// </summary>
        public long? AtAppId { get; set; }
    }

    /// <summary>外部客户端声明的工具定义（白名单匹配用：以 Name 为匹配键）</summary>
    public class AIExternalToolDto
    {
        /// <summary>函数名</summary>
        public string Name { get; set; } = "";

        /// <summary>函数描述（发给模型用于语义判断）</summary>
        public string? Description { get; set; }

        /// <summary>参数 JSON Schema 原文（原样透传给上游模型）</summary>
        public string? ParametersJson { get; set; }
    }

    /// <summary>外部协议消息（OpenAI 兼容接口 role=tool 的工具结果）</summary>
    public class AIExternalMessageDto
    {
        /// <summary>角色（当前仅 tool）</summary>
        public string Role { get; set; } = "tool";

        /// <summary>对应 assistant 工具调用的 id</summary>
        public string? ToolCallId { get; set; }

        /// <summary>工具结果文本</summary>
        public string? Content { get; set; }
    }
}
