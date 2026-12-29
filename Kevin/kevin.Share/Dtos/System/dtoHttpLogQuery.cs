using kevin.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.System
{
    /// <summary>
    /// 操作日志分页查询参数
    /// </summary>
    public class dtoHttpLogQuery : dtoPageData<HttpLogDto>
    {
        [Description("登录人")]
        public string? UserName { get; set; }

        [Description("操作类型")]
        public string? OperateType { get; set; }

        [Description("请求方法")]
        public string? HttpMethod { get; set; }

        [Description("IP")]
        public string? Ip { get; set; }

        [Description("接口地址")]
        public string? HttpAction { get; set; }

        [Description("请求内容")]
        public string? HttpBody { get; set; }

        [Description("设备")]
        public string? Device { get; set; }
    }
}
