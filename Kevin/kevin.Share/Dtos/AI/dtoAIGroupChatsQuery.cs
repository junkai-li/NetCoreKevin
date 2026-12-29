using kevin.Domain.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 智能体群聊分页查询参数
    /// </summary>
    public class dtoAIGroupChatsQuery : dtoPagePar<string>
    {
        /// <summary>
        /// 是否系统预置
        /// </summary>
        [Description("是否系统预置")]
        public bool? IsSystem { get; set; }

        /// <summary>
        /// 成员智能体Id
        /// </summary>
        [Description("成员智能体Id")]
        public long? MemberAppId { get; set; }

        /// <summary>
        /// 创建人名称
        /// </summary>
        [Description("创建人名称")]
        public string? CreateUser { get; set; }
    }
}
