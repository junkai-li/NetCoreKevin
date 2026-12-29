using kevin.Domain.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// AI提示词分页查询参数
    /// </summary>
    public class dtoAIPromptsQuery : dtoPagePar<string>
    {
        /// <summary>
        /// 创建人名称
        /// </summary>
        [Description("创建人名称")]
        public string? CreateUser { get; set; }
    }
}
