namespace Kevin.Hangfire.Models
{
    public class HangfireRedisSetting
    {
        public int Db { get; set; } = 0;
        public string RedisConnectionString { get; set; } = "";

        public string Prefix { get; set; } = "{hangfire}:";

        /// <summary>
        /// Hangfire 同时执行的后台任务数上限（对应 BackgroundJobServerOptions.WorkerCount）。
        /// 不配置或 &lt;=0 时默认 100；Hangfire 自带默认值为 min(CPU核数*5, 20)，并发会被压在 20 以内。
        /// </summary>
        public int WorkerCount { get; set; } = 100;
    }
}
