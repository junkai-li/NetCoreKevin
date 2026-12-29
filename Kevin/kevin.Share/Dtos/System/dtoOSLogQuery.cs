using kevin.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.System
{
    /// <summary>
    /// 关键数据变动日志分页查询参数
    /// </summary>
    public class dtoOSLogQuery : dtoPageData<OSLogDto>
    {
        [Description("外链表名")]
        public string? Table { get; set; }

        [Description("操作人姓名")]
        public string? ActionUserName { get; set; }

        [Description("IP地址")]
        public string? Ip { get; set; }

        [Description("设备标记")]
        public string? DeviceMark { get; set; }
    }
}
