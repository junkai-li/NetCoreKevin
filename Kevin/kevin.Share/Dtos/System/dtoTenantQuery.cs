using kevin.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.System
{
    /// <summary>
    /// 租户分页查询参数
    /// </summary>
    public class dtoTenantQuery : dtoPagePar<string>
    {
        [Description("租户编码")]
        public int? Code { get; set; }

        [Description("租户状态：1有效 0无效")]
        public int? Status { get; set; }
    }
}
