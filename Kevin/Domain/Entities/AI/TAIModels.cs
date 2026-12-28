using kevin.Domain.Share.Enums;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// AI模型配置
    /// </summary>
    [Table("TAIModels")]
    [Description("AI模型配置")]
    public partial class TAIModels : CUD_User
    {
        /// <summary>
        /// AI类型
        /// </summary>

        [Required]
        [Description("AI类型")]
        public AIType AIType { get; set; } = AIType.OpenAI;
        /// <summary>
        /// 模型类型
        /// </summary>
        [Required]
        [Description("模型类型")]
        public AIModelType AIModelType { get; set; } = AIModelType.Chat;
        /// <summary>
        /// 模型地址
        /// </summary>
        [Required]
        [Description("模型地址")]
        public string EndPoint { get; set; } = "";
        /// <summary>
        /// 模型名称
        /// </summary>
        [Required]
        [MaxLength(50)]
        [Description("模型名称")]
        public string ModelName { get; set; } = "";
        /// <summary>
        /// 模型秘钥 原生直连不需要Key
        /// </summary> 
        [Description("模型秘钥")]
        public string ModelKey { get; set; } = "";
        /// <summary>
        /// 部署名，azure需要使用
        /// </summary> 
        [Description("部署名，azure需要使用")]
        public string? ModelDescription { get; set; }

        /// <summary>
        /// 矢量值大小
        /// </summary> 
        [Description("矢量值大小")]
        public int EmbeddingValueSize { get; set; } = 2048;

        /// <summary>
        /// 提问最大token数（模型上下文窗口预算，控制历史对话与补充上下文总量）
        /// </summary> 
        [Description("提问最大token数")]
        [DefaultValue(131072)]
        public int MaxAskPromptSize { get; set; } = 131072;

        /// <summary>
        /// 回答最大token数（模型最大输出长度）
        /// </summary>
        [Description("回答最大token数")]
        [DefaultValue(8192)]
        public int AnswerTokens { get; set; } = 8192;
    
        /// <summary>
        /// 输入 Token 单价（元/百万 Token）
        /// </summary>
        [Description("输入Token单价（元/百万Token）")]
        [Column(TypeName = "decimal(18,6)")]
        public decimal InputPricePerMillion { get; set; } = 0;
    
        /// <summary>
        /// 输出 Token 单价（元/百万 Token）
        /// </summary>
        [Description("输出Token单价（元/百万Token）")]
        [Column(TypeName = "decimal(18,6)")]
        public decimal OutputPricePerMillion { get; set; } = 0;
    
        /// <summary>
        /// 缓存命中输入 Token 单价（元/百万 Token），为 0 时按输入单价计算
        /// </summary>
        [Description("缓存命中输入Token单价（元/百万Token）")]
        [Column(TypeName = "decimal(18,6)")]
        public decimal CachedInputPricePerMillion { get; set; } = 0;
    }
}
