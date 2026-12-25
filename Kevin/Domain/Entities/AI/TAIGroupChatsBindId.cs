namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// 智能体群聊用户角色授权绑定-用于权限管理
    /// </summary>
    [Table("TAIGroupChatsBindId")]
    [Description("智能体群聊用户角色授权绑定")]
    public class TAIGroupChatsBindId : CUD_User
    {
        /// <summary>
        /// 智能体群聊Id
        /// </summary>
        [Description("TAIGroupChatsId")]
        public long TAIGroupChatsId { get; set; }

        public virtual TAIGroupChats? TAIGroupChats { get; set; }

        /// <summary>
        /// 关联Id （TUser Id）（TRole Id）
        /// </summary>
        [StringLength(100)]
        [Description(" 关联Id  （TUser Id）  TRole Id")]
        public string BindId { get; set; } = "";
    }
}
