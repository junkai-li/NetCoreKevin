using System;
using System.Collections.Generic;
using System.Text;

namespace kevin.AI.AgentFramework.Dto
{
    /// <summary>
    /// AI 自动任务管理端查询入参（独立于 dtoPagePar&lt;T&gt;，避免泛型 Parameter 非空必填的模型绑定问题）
    /// </summary>
    public class dtoAITaskPagePar
    {
        /// <summary>
        /// 任务名称模糊搜索（可空）
        /// </summary>
        public string searchKey { get; set; } = "";

        /// <summary>
        /// 状态筛选：running 运行中 / paused 已暂停 / 空=全部
        /// </summary>
        public string state { get; set; } = "";

        /// <summary>
        /// 分页大小
        /// </summary>
        public int pageSize { get; set; } = 20;

        /// <summary>
        /// 分页页数
        /// </summary>
        public int pageNum { get; set; } = 1;
    }

    /// <summary>
    /// AI 自动任务列表项（管理端结构化返回，替代旧的字符串拼接解析）
    /// </summary>
    public class dtoAITaskItem
    {
        /// <summary>
        /// 任务配置主键（TAITaskConfig.Id，执行记录按此关联）
        /// </summary>
        public long id { get; set; }

        /// <summary>
        /// 任务名称
        /// </summary>
        public string name { get; set; } = "";

        /// <summary>
        /// 绑定智能体ID（0=未绑定）
        /// </summary>
        public long appId { get; set; }

        /// <summary>
        /// 任务类型：cron 周期性 / once 一次性 / range 日期区间
        /// </summary>
        public string taskType { get; set; } = "cron";

        /// <summary>
        /// cron 表达式（周期性任务）
        /// </summary>
        public string cron { get; set; } = "";

        /// <summary>
        /// 日期区间任务开始时间（yyyy-MM-dd HH:mm:ss）；周期性任务生效开始时间（yyyy-MM-dd 00:00:00，空=长期生效）
        /// </summary>
        public string startTime { get; set; } = "";

        /// <summary>
        /// 日期区间任务结束时间（yyyy-MM-dd HH:mm:ss）；周期性任务生效结束时间（yyyy-MM-dd 23:59:59，空=长期生效）
        /// </summary>
        public string endTime { get; set; } = "";

        /// <summary>
        /// 任务内容
        /// </summary>
        public string content { get; set; } = "";

        /// <summary>
        /// 是否暂停
        /// </summary>
        public bool isPaused { get; set; }

        /// <summary>
        /// 是否已执行结束（一次性：执行时间已过且未暂停；日期区间/周期性：生效结束时间已过且未暂停）
        /// </summary>
        public bool isExecuted { get; set; }

        /// <summary>
        /// 下次执行时间（周期性=Hangfire 计算值；一次性=执行时间点；日期区间=区间内下一个执行点；暂停任务为空）
        /// </summary>
        public string next { get; set; } = "";

        /// <summary>
        /// 上次执行时间
        /// </summary>
        public string last { get; set; } = "";

        /// <summary>
        /// 时区
        /// </summary>
        public string timeZone { get; set; } = "";
    }

    /// <summary>
    /// AI 自动任务分页结果
    /// </summary>
    public class dtoAITaskPage
    {
        /// <summary>
        /// 数据总量
        /// </summary>
        public int total { get; set; }

        /// <summary>
        /// 当前页数据
        /// </summary>
        public List<dtoAITaskItem> list { get; set; } = new List<dtoAITaskItem>();
    }

    /// <summary>
    /// AI 自动任务新增/编辑入参（管理端：选择时间、选择智能体、描述任务内容）
    /// </summary>
    public class dtoAITaskSave
    {
        /// <summary>
        /// 任务主键（编辑时客户端通过 id 定位任务；与 oldName 同时传入时优先 id）
        /// </summary>
        public long id { get; set; }

        /// <summary>
        /// 任务名称（同用户下唯一）
        /// </summary>
        public string name { get; set; } = "";

        /// <summary>
        /// 编辑时的原任务名称（改名时用于定位旧配置与移除旧调度；新增不传）
        /// </summary>
        public string oldName { get; set; } = "";

        /// <summary>
        /// 任务类型：cron 周期性 / once 一次性 / range 日期区间
        /// </summary>
        public string taskType { get; set; } = "cron";

        /// <summary>
        /// cron 表达式（周期性任务）
        /// </summary>
        public string cron { get; set; } = "";

        /// <summary>
        /// 一次性任务执行时间点字符串（yyyy-MM-dd HH:mm）
        /// </summary>
        public string executeTime { get; set; } = "";

        /// <summary>
        /// 日期区间任务首次执行时间（开始日期 + 每日执行时间，yyyy-MM-dd HH:mm）；周期性任务生效开始日期（yyyy-MM-dd，空=长期生效）
        /// </summary>
        public string startTime { get; set; } = "";

        /// <summary>
        /// 日期区间任务末次执行时间（结束日期 + 每日执行时间，yyyy-MM-dd HH:mm）；周期性任务生效结束日期（yyyy-MM-dd，空=长期生效）
        /// </summary>
        public string endTime { get; set; } = "";

        /// <summary>
        /// AI 上下文快照（AIShareInfoDto JSON，至少含 AIAppsId 绑定智能体ID；后端会用智能体配置补全其余上下文）
        /// </summary>
        public string taskData { get; set; } = "";

        /// <summary>
        /// 任务内容（一句话描述让智能体干什么）
        /// </summary>
        public string content { get; set; } = "";
    }

    /// <summary>
    /// AI 自动任务执行记录列表项
    /// </summary>
    public class dtoAITaskRunLogItem
    {
        /// <summary>
        /// 执行记录主键
        /// </summary>
        public long id { get; set; }

        /// <summary>
        /// 任务名称快照
        /// </summary>
        public string taskName { get; set; } = "";

        /// <summary>
        /// 本次执行新建的隐藏对话ID（0=无对话）
        /// </summary>
        public long chatId { get; set; }

        /// <summary>
        /// 执行状态：success 成功 / fail 失败
        /// </summary>
        public string status { get; set; } = "success";

        /// <summary>
        /// 执行结果摘要
        /// </summary>
        public string resultContent { get; set; } = "";

        /// <summary>
        /// 执行时间（本地时区）
        /// </summary>
        public string runTime { get; set; } = "";

        /// <summary>
        /// 执行耗时（秒）
        /// </summary>
        public double? durationSeconds { get; set; }
    }

    /// <summary>
    /// AI 自动任务执行记录查询入参
    /// </summary>
    public class dtoAITaskRunLogPagePar
    {
        /// <summary>
        /// 任务配置主键（TAITaskConfig.Id）
        /// </summary>
        public long taskConfigId { get; set; }

        /// <summary>
        /// 分页大小
        /// </summary>
        public int pageSize { get; set; } = 10;

        /// <summary>
        /// 分页页数
        /// </summary>
        public int pageNum { get; set; } = 1;
    }

    /// <summary>
    /// AI 自动任务执行记录分页结果
    /// </summary>
    public class dtoAITaskRunLogPage
    {
        /// <summary>
        /// 数据总量
        /// </summary>
        public int total { get; set; }

        /// <summary>
        /// 当前页数据
        /// </summary>
        public List<dtoAITaskRunLogItem> list { get; set; } = new List<dtoAITaskRunLogItem>();
    }
}
