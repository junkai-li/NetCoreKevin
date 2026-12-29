using kevin.Domain.Attributes;

namespace kevin.Domain.Entities
{

    /// <summary>
    /// 角色信息表
    /// </summary>
    [Description("角色信息表")]
    [Table("TRole")]
    public partial class TRole : CD
    {

        /// <summary>
        /// 角色名称
        /// </summary>
        [ForeignName]
        [StringLength(100)]
        [Description("角色名称")]
        public string? Name { get; set; }


        /// <summary>
        /// 备注信息
        /// </summary>
        [StringLength(500)]
        [Description("备注信息")]
        public string? Remarks { get; set; }


        /// <summary>
        /// 每月 AI Token 额度（Token 数，0 表示沿用系统默认额度；用户多角色时取已配置角色中的最大值）
        /// </summary>
        [Description("每月AI Token额度（0表示沿用系统默认额度）")]
        public long MonthlyTokenQuota { get; set; }



        /// <summary>
        /// 该角色所有用户
        /// </summary>
        //[InverseProperty("Role")]
        //public virtual List<TUser>? RoleUserList { get; set; }


    }
}
