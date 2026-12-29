namespace kevin.Domain.Share.Dtos.User
{
    public class dtoUserPar
    {
        /// <summary>
        /// 岗位id
        /// </summary>
        public long PositionId { get; set; }

        /// <summary>
        /// 部门id
        /// </summary>
        public long DepartmentId { get; set; }

        /// <summary>
        /// 状态
        /// </summary>
        public bool? Status { get; set; }

        /// <summary>
        /// 角色id
        /// </summary>
        public long? RoleId { get; set; }

        /// <summary>
        /// 是否超级管理员
        /// </summary>
        public bool? IsSuperAdmin { get; set; }

        /// <summary>
        /// 是否锁定
        /// </summary>
        public bool? IsLocked { get; set; }

        /// <summary>
        /// 最近登录开始时间
        /// </summary>
        public DateTime? RecentLoginStart { get; set; }

        /// <summary>
        /// 最近登录结束时间
        /// </summary>
        public DateTime? RecentLoginEnd { get; set; }

        /// <summary>
        /// 排序字段
        /// </summary>
        public string? SortField { get; set; }

        /// <summary>
        /// 排序方向
        /// </summary>
        public string? SortOrder { get; set; }
    }
}
