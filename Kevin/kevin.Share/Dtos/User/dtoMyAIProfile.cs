using System.ComponentModel.DataAnnotations;

namespace kevin.Domain.Share.Dtos.User
{
    /// <summary>
    /// 当前登录用户 AI 偏好与身份设定
    /// </summary>
    public class dtoMyAIProfile
    {
        /// <summary>
        /// AI 身份设定：告诉 AI 你是谁（职业、角色、工作背景等）
        /// </summary>
        [StringLength(2000)]
        public string? AIIdentity { get; set; }

        /// <summary>
        /// AI 用户偏好：希望 AI 始终遵循的偏好与规则（回答语言、风格、格式等）
        /// </summary>
        [StringLength(2000)]
        public string? AIPreference { get; set; }
    }
}
