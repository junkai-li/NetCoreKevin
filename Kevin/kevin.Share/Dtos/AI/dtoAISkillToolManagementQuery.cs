using kevin.Domain.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// AI技能工具分页查询参数
    /// </summary>
    public class dtoAISkillToolManagementQuery : dtoPagePar<int>
    {
        /// <summary>
        /// 启用状态（1启用 0禁用）
        /// </summary>
        [Description("启用状态")]
        public int? ActiveStatus { get; set; }

        /// <summary>
        /// 是否系统内置
        /// </summary>
        [Description("是否系统内置")]
        public bool? IsSystem { get; set; }
    }
}
