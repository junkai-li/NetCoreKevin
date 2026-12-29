using kevin.Domain.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// AI应用（智能体）分页查询参数
    /// </summary>
    public class dtoAIAppsQuery : dtoPagePar<string>
    {
        /// <summary>
        /// 类型
        /// </summary>
        [Description("类型")]
        public string? Type { get; set; }

        /// <summary>
        /// 会话模型ID
        /// </summary>
        [Description("会话模型ID")]
        public string? ChatModelID { get; set; }

        /// <summary>
        /// 创建人名称
        /// </summary>
        [Description("创建人名称")]
        public string? CreateUser { get; set; }
    }
}
