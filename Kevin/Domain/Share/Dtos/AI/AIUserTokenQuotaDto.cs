namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 当前用户当月 Token 额度（个人信息页展示）
    /// </summary>
    public class AIUserTokenQuotaDto
    {
        /// <summary>用户Id</summary>
        public long UserId { get; set; }

        /// <summary>额度月份（yyyyMM，如 202610）</summary>
        public int QuotaMonth { get; set; }

        /// <summary>当月可用额度</summary>
        public long TotalQuota { get; set; }

        /// <summary>当月已用额度</summary>
        public long UsedQuota { get; set; }

        /// <summary>当月剩余额度</summary>
        public long RemainingQuota { get; set; }
    }

    /// <summary>
    /// 当月用户 Token 额度管理列表行
    /// </summary>
    public class AIUserTokenQuotaPageDto
    {
        /// <summary>用户Id</summary>
        public long UserId { get; set; }

        /// <summary>用户名</summary>
        public string? UserName { get; set; }

        /// <summary>昵称</summary>
        public string? NickName { get; set; }

        /// <summary>手机号</summary>
        public string? Phone { get; set; }

        /// <summary>额度月份（yyyyMM）</summary>
        public int QuotaMonth { get; set; }

        /// <summary>当月总额度</summary>
        public long TotalQuota { get; set; }

        /// <summary>当月已用额度</summary>
        public long UsedQuota { get; set; }

        /// <summary>当月剩余额度</summary>
        public long RemainingQuota { get; set; }

        /// <summary>当月是否已颁发（false 表示无当月记录，额度为按角色/默认额度的预估值）</summary>
        public bool IsGranted { get; set; }

        /// <summary>当月额度颁发时间</summary>
        public DateTime? GrantedTime { get; set; }
    }

    /// <summary>
    /// 调整用户当月 Token 额度入参
    /// </summary>
    public class AIUserTokenQuotaAdjustDto
    {
        /// <summary>用户Id</summary>
        public long UserId { get; set; }

        /// <summary>调整后的当月总额度</summary>
        public long TotalQuota { get; set; }
    }

    /// <summary>
    /// 当月用户 Token 额度分页参数
    /// </summary>
    public class AIUserTokenQuotaPagePar : dtoPagePar<string>
    {
        /// <summary>排序字段（totalQuota / usedQuota）</summary>
        public string? SortField { get; set; }

        /// <summary>排序方向（ascend / descend）</summary>
        public string? SortOrder { get; set; }
    }
}
