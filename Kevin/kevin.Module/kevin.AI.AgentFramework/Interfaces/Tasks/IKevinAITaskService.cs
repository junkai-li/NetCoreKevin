using kevin.AI.AgentFramework.Dto;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace kevin.AI.AgentFramework.Interfaces.Tasks
{

    /// <summary>
    /// 用于给AI使用的自动任务服务接口，提供自动任务相关的功能和操作 你可以让它在每天、每周、每月，或者某个固定时间自动运行，帮助你完成常见的日常工作。 
    /// </summary>
    [Description("用于给AI使用的自动任务服务接口，提供自动任务相关的功能和操作 你可以让它在每天、每周、每月，或者某个固定时间自动运行，帮助你完成常见的日常工作。")]
    public interface IKevinAITaskService 
    {

        /// <summary>
        /// 创建或更新一个周期性自动任务：cron 可指定星期（如 0 9 * * 1-5 表示每周一至周五9点），可选生效开始/结束日期（留空表示长期有效），支持「每周一到周五长期执行」或「某段日期内按星期执行」
        /// </summary>
        Task<string> AddOrUpdateCronTask([Description("可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结")][Required] string name,
      [Description("可传入具体的任务内容（禁止传入自动任务相关词汇，只能传入任务步骤！！！）。 比如：第一步：搜索并总结AI领域的热门资讯，包括技术突破、产品发布、行业动态等，第二步：生成总结报告为MkD格式")] string content,
            [Description("cron表达式：用于定义任务的执行周期，不可为空 比如：每六分钟执行一次传 0 0/6 0/1 * * ?；每周一至周五9点传 0 9 * * 1-5  ")] string cronExpression,
            [Description("可选：生效开始日期，格式 yyyy-MM-dd，如 2026-01-01；和 endDate 同时留空表示立即生效且长期有效")] string startDate = "",
            [Description("可选：生效结束日期，格式 yyyy-MM-dd，如 2026-03-31；填写后结束日期当天结束后自动停止执行；留空表示长期有效")] string endDate = ""
         );

        /// <summary>
        /// 创建一个按日期区间执行的自动任务：在开始日期到结束日期之间的每天指定时间各执行一次，结束日期后自动停止，无需手动移除；同名重复添加会覆盖旧任务（等同于更新日期区间/时间/内容）
        /// </summary>
        Task<string> AddOrUpdateRangeTask([Description("可传入具体的任务名称，不可为空 比如：下周一到周四早八资讯总结，同名重复添加会覆盖旧任务等同于更新")][Required] string name,
      [Description("可传入具体的任务内容（禁止传入自动任务相关词汇，只能传入任务步骤！！！）。 比如：第一步：搜索并总结AI领域的热门资讯，包括技术突破、产品发布、行业动态等，第二步：生成总结报告为MkD格式")] string content,
            [Description("开始日期，格式 yyyy-MM-dd，不可为空，如 2026-12-28（需晚于当前时间）")][Required] string startDate,
            [Description("结束日期，格式 yyyy-MM-dd，不可为空，如 2026-12-31（不早于开始日期，区间最长 366 天）")][Required] string endDate,
            [Description("每天执行时间，格式 HH:mm，不可为空，如 08:00")][Required] string dailyTime
         );

        /// <summary>
        /// 创建一个一次性任务：在指定的未来时间点执行一次后自动结束，不会重复执行，也无需移除；同名的未执行一次性任务会被覆盖（等同于更新执行时间）
        /// </summary>
        Task<string> AddOnceTask([Description("可传入具体的任务名称，不可为空 比如：明天上午九点总结AI热门资讯，同名重复添加会覆盖旧任务等同于更新执行时间")][Required] string name,
      [Description("可传入具体的任务内容（禁止传入自动任务相关词汇，只能传入任务步骤！！！）。 比如：第一步：搜索并总结AI领域的热门资讯，包括技术突破、产品发布、行业动态等，第二步：生成总结报告为MkD格式")] string content,
            [Description("executeTime: future time, format: yyyy-MM-dd HH:mm, e.g. 2026-08-27 09:00")][Required] string executeTime
         );

        /// <summary>
        /// 移除任务（同时兼容周期性任务、未执行的一次性任务和未结束的按日期任务），已执行完成的一次性任务会自动结束无需移除
        /// <param name="name">name ：可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结"</param>
        /// </summary>
        Task<string> RemoveCronTask([Description("name：可传入具体的任务名称，不可为空（同时兼容周期性任务、一次性任务和按日期任务） 比如：每六分钟AI热门资讯总结")][Required] string name);

        /// <summary>
        /// 立即触发某个任务一次（同时兼容周期性任务、未执行的一次性任务和未结束的按日期任务；按日期任务立即触发不影响已排期的执行时间）
        /// <param name="name">name ：可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结"</param>
        /// </summary>
        Task<string> TriggerCronTask([Description("name：可传入具体的任务名称，不可为空（同时兼容周期性任务、一次性任务和按日期任务） 比如：每六分钟AI热门资讯总结")][Required] string name);

        /// <summary>
        /// 获取我的所有任务列表（包含周期性任务、未执行的一次性任务和按日期任务），返回任务名称列表
        /// </summary>
        Task<List<string>> GetTaskList();

        /// <summary>
        /// AI 工具：移除任务（失败时返回字符串提示，不抛异常）
        /// </summary>
        Task<string> AiRemoveCronTask([Description("name：可传入具体的任务名称，不可为空（同时兼容周期性任务、一次性任务和按日期任务） 比如：每六分钟AI热门资讯总结")][Required] string name);

        /// <summary>
        /// AI 工具：立即触发某个任务一次（失败时返回字符串提示，不抛异常）
        /// </summary>
        Task<string> AiTriggerCronTask([Description("name：可传入具体的任务名称，不可为空（同时兼容周期性任务、一次性任务和按日期任务） 比如：每六分钟AI热门资讯总结")][Required] string name);

        /// <summary>
        /// AI 工具：获取我的所有任务列表（失败时返回包含错误文案的列表，不抛异常）
        /// </summary>
        Task<List<string>> AiGetTaskList();

        /// <summary>
        /// 管理端：分页查询当前用户的任务（权威源为 TAITaskConfig 落库配置，Hangfire 侧仅补充下次/上次执行时间），state 支持 running/paused/空
        /// </summary>
        Task<dtoAITaskPage> GetMyTaskPage(dtoAITaskPagePar par);

        /// <summary>
        /// 管理端：暂停任务（暂停后不再执行；Hangfire 侧作业被移除，元数据保留在 TAITaskConfig，恢复时重新注册）
        /// </summary>
        Task<string> PauseTask([Description("name：可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结")][Required] string name);

        /// <summary>
        /// 管理端：恢复已暂停的任务（按 TAITaskConfig 落库元数据重新注册到 Hangfire；已过期的一次性任务恢复后不再执行）
        /// </summary>
        Task<string> ResumeTask([Description("name：可传入具体的任务名称，不可为空 比如：每六分钟AI热门资讯总结")][Required] string name);

        /// <summary>
        /// 管理端：新增自动任务（选择执行时间/智能体/任务描述，落 TAITaskConfig 并注册到 Hangfire）
        /// </summary>
        Task<string> AddTask(dtoAITaskSave par);

        /// <summary>
        /// 管理端：编辑自动任务（原地更新配置与调度，不删除重建；改名时同步迁移 Hangfire 作业，历史执行记录按任务主键保持归属）
        /// </summary>
        Task<string> UpdateTask(dtoAITaskSave par);

        /// <summary>
        /// 管理端：分页查询任务执行记录（按任务配置主键，任务改名不受影响）
        /// </summary>
        Task<dtoAITaskRunLogPage> GetTaskRunLogPage(dtoAITaskRunLogPagePar par);

        /// <summary>
        /// 基础设施：启动对账——以 TAITaskConfig 为权威源把任务状态同步到 Hangfire。
        /// 内存存储重启后由本方法重建全部未暂停任务；Redis 持久化存储下 AddOrUpdate 幂等重放等于 no-op，一次性任务先去重防双排
        /// </summary>
        Task<string> ReconcileTasksFromConfigAsync();

        /// <summary>
        /// 执行任务, 返回任务执行结果
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <param name="taskName">任务名称</param>
        /// <param name="taskContent">任务内容</param>
        /// <returns></returns>
        [Description("执行任务, 返回任务执行结果")]
        public Task<string> RunTask([Required][Description("用户ID")] string userId, [Required][Description("任务名称")] string taskName, [Required][Description("任务内容")] string taskContent, [Required] AIShareInfoDto taskdata);
    }

}
