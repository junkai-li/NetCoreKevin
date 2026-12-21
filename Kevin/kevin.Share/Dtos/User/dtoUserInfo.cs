using kevin.Domain.Share.Dtos.Bases;
using kevin.Domain.Share.Enums;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.Domain.Share.Dtos.User
{
    public class dtoUserInfo : CD_Dto
    {
        /// <summary>
        /// 用户ID
        /// </summary>
        [Description("用户ID")]
        public long UserId { get; set; }
        public virtual string? User { get; set; }

        /// <summary>
        /// 员工状态 0:离职 1:在职 2:休假 3:停职 4:退休 5:实习
        /// </summary>
        [Description("员工状态 -1:离职 1:在职 2:休假 3:停职 4:退休 5:实习")]
        public EmployeeStatus EmployeeStatus { get; set; } = EmployeeStatus.Resignation;

        /// <summary>
        /// 入职时间
        /// </summary>
        [Description("入职时间")]
        public DateTime? HireDate { get; set; }

        /// <summary>
        /// 个性签名
        /// </summary>
        [StringLength(200)]
        [Description("个性签名")]
        public string? Signature { get; set; }


        /// <summary>
        /// 性别
        /// </summary>
        [Description("性别")]
        public bool? Sex { get; set; }


        /// <summary>
        /// 部门ID
        /// </summary> 
        [Description("部门ID")]
        public long DepartmentId { get; set; }
        public virtual string? DepartmentName { get; set; }
        /// <summary>
        /// 上级用户id
        /// </summary>
        [Description("上级用户id")]
        public long? SupervisorId { get; set; }

        /// <summary>
        /// 工号
        /// </summary>
        [StringLength(200)]
        public string? EmployeeNo { get; set; }

        /// <summary>
        /// 微信号
        /// </summary>
        [StringLength(200)]
        public string? WeChat { get; set; }


        /// <summary>
        /// QQ
        /// </summary>
        [StringLength(100)]
        public string? QQ { get; set; }


        /// <summary>
        /// AI 身份设定：告诉 AI 你是谁（职业、角色、工作背景等）
        /// </summary>
        [StringLength(2000)]
        [Description("AI 身份设定")]
        public string? AIIdentity { get; set; }


        /// <summary>
        /// AI 用户偏好：希望 AI 始终遵循的偏好与规则（回答语言、风格、格式等）
        /// </summary>
        [StringLength(2000)]
        [Description("AI 用户偏好")]
        public string? AIPreference { get; set; }
    }
}
