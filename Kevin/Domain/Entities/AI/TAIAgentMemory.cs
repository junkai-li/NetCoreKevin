using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace kevin.Domain.Entities.AI
{
    /// <summary>
    /// TAIAgentMemory
    /// </summary>
    [Table("TAIAgentMemory")]
    [Description("智能体记忆（用户级，含长期与短期）")]
    [Index(nameof(AIAppsId))]
    [Index(nameof(AIChatsId))]
    [Index(nameof(UserId))]
    [Index(nameof(MemoryType))]
    [Index(nameof(Keywords))]
    public class TAIAgentMemory : CUD
    {
        /// <summary>
        /// 记忆归属用户Id（隔离维度之一，与 TenantId、AIAppsId 共同隔离检索范围）
        /// </summary>
        [Description("记忆归属用户Id")]
        public long UserId { get; set; }

        /// <summary>
        /// 记忆归属智能体Id（隔离维度之一，不同智能体的记忆互不可见）
        /// </summary>
        [Description("记忆归属智能体Id")]
        public long AIAppsId { get; set; }

        /// <summary>
        /// 写入记忆时的对话Id（仅记录来源）
        /// </summary>
        [Description("写入记忆时的对话Id")]
        public long AIChatsId { get; set; }

        /// <summary>
        /// 记忆类型（7 种）：preference偏好/fact事实/task短期记忆/decision决策/pitfall踩坑/skill技能/other其他
        /// </summary>
        [Description("记忆类型：preference偏好/fact事实/task短期记忆/decision决策/pitfall踩坑/skill技能/other其他")]
        [MaxLength(50)]
        public string MemoryType { get; set; } = "other";

        /// <summary>
        /// 记忆关键词，逗号分隔，用于检索
        /// </summary>
        [MaxLength(200)]
        [Description("记忆关键词，逗号分隔，用于检索")]
        public string Keywords { get; set; } = "";

        /// <summary>
        /// 记忆内容
        /// </summary>
        [Description("记忆内容")]
        public string Content { get; set; } = "";

        /// <summary>
        /// 重要程度 0~10（AI 工具调用时必填）：9-10核心约束/7-8重要决策偏好/5-6一般事实经验/3-4边缘信息/0-2低价值。检索排序参考
        /// </summary>
        [Description("重要程度 0~10")]
        public int Importance { get; set; } = 5;

        /// <summary>
        /// 短期记忆（task）的过期时间；为空表示长期记忆永久有效
        /// </summary>
        [Description("短期记忆过期时间，为空表示长期记忆永久有效")]
        public DateTime? ExpireTime { get; set; }

        /// <summary>
        /// 被自动召回命中的次数（每次注入上下文前 +1，用于识别高频经验与排序参考）
        /// </summary>
        [Description("自动召回命中次数")]
        public int HitCount { get; set; }

        /// <summary>
        /// 是否已确认失效/已解决（观察型记忆被确认已修复或不再成立时置为 true：
        /// 不再参与自动召回，SearchMemory 仍可查到并标注为历史记录）
        /// </summary>
        [Description("是否已确认失效/已解决")]
        public bool IsResolved { get; set; }

        /// <summary>
        /// 最近验证时间（观察型记忆经工具/用户核实有效，或经管理端/AI 更新确认的时间；为空表示从未验证）
        /// </summary>
        [Description("最近验证时间")]
        public DateTime? LastVerifiedTime { get; set; }

        /// <summary>
        /// 最近一次被自动召回的时间
        /// </summary>
        [Description("最近一次自动召回时间")]
        public DateTime? LastHitTime { get; set; }
    }
}
