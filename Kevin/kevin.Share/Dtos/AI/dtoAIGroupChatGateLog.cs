using System;
using System.Collections.Generic;
using System.Text;

namespace kevin.Domain.Share.Dtos.AI
{
    /// <summary>
    /// 群聊协调流转轨迹（主持人规划/门控决策/依赖交接/@点名直答）：
    /// 后端执行时落库，历史回看接口直接带出，刷新后前端按时间插入提示条与流式展示一致
    /// </summary>
    public class dtoAIGroupChatGateLog
    {
        /// <summary>记录Id</summary>
        public long Id { get; set; }

        /// <summary>所属群聊会话Id</summary>
        public long AIChatsId { get; set; }

        /// <summary>发生轮次：0=开场规划/@点名，1..N=轮内门控与交接</summary>
        public int Round { get; set; }

        /// <summary>决策类型：PLAN:xxx（开场模式）/DIRECT（@点名直答）/FINALIZE（收尾总结）/CONTINUE（点名接力）/HANDOFF（阶段交付）</summary>
        public string? Decision { get; set; }

        /// <summary>被点名成员 AppId（CONTINUE/HANDOFF/DIRECT 时有值）</summary>
        public long? NominatedAppId { get; set; }

        /// <summary>被点名成员名称</summary>
        public string? NominatedName { get; set; }

        /// <summary>轨迹文案（前端提示条直接展示，如"【A】已完成，交付给 @B"）</summary>
        public string? Summary { get; set; }

        /// <summary>发生时间</summary>
        public DateTime CreateTime { get; set; }
    }
}
