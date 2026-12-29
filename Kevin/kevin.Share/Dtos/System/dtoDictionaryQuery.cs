using kevin.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.System
{
    /// <summary>
    /// 字典分页查询参数
    /// </summary>
    public class dtoDictionaryQuery : dtoPagePar<string>
    {
        [Description("字典键")]
        public string? Key { get; set; }

        [Description("字典值")]
        public string? Value { get; set; }

        [Description("备注信息")]
        public string? Remarks { get; set; }

        [Description("是否系统创建")]
        public bool? IsSystem { get; set; }
    }
}
