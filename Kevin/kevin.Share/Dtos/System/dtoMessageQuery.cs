using kevin.Domain.Share.Dtos;

namespace kevin.Domain.Share.Dtos.System
{
    /// <summary>
    /// 消息分页查询条件
    /// </summary>
    public class dtoMessageQuery : dtoPagePar<MsgGetPageDataParDto>
    {
        /// <summary>
        /// 创建人名称
        /// </summary>
        public string? CreateUser { get; set; }
    }
}
