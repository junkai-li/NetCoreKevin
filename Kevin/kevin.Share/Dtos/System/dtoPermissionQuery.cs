using kevin.Permission.Permisson;
using kevin.Share.Dtos;
using System.ComponentModel;

namespace kevin.Domain.Share.Dtos.System
{
    /// <summary>
    /// 权限分页查询参数
    /// </summary>
    public class dtoPermissionQuery : dtoPageData<PermissionDto>
    {
        [Description("权限类型：0其他 1菜单权限 2功能权限 3数据权限 4接口权限")]
        public int? PermissionType { get; set; }

        [Description("请求方法")]
        public string? HttpMethod { get; set; }

        [Description("是否手动添加")]
        public bool? IsManual { get; set; }

        [Description("区域名称")]
        public string? AreaName { get; set; }

        [Description("模块名称")]
        public string? ModuleName { get; set; }

        [Description("功能名称")]
        public string? ActionName { get; set; }
    }
}
