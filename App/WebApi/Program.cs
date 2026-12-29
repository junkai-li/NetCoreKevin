

#region 全局引用

global using System;
#endregion

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.Extensions.Hosting;
using Web.Extension;
using Microsoft.Extensions.DependencyInjection;
using kevin.HttpApiClients;
using Kevin.Common.App.Global;
using Kevin.Common.App.IO;
using Kevin.log4Net;
using System.Threading;
using System.Linq;
namespace WebApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            try
            {
                //注册代码页编码，使 gbk/gb2312/big5 等字符集可按名称获取
                System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
                //设置环境变量-----如果需要手动切换环境 只需要修改这里即可 
                Kevin.Common.Helper.EnvironmentConfigHelper.SetEnvironment(Kevin.Common.Helper.EnvironmentConfigHelper.GetEnvironment());
                //线程池最小线程数默认等于逻辑核心数，而线程池每秒只补充约 2 个线程：
                //容器里只有 8 核时，一旦有同步等 Redis 的调用占住工作线程，积压会让后续同步调用整体超时
                //（StackExchange.Redis 自检里的 WORKER Busy 远大于 Min 就是这个信号）。
                //Hangfire 并发 worker 已按配置放开到百来个（HangfireRedisSetting:WorkerCount），
                //线程池下限同步抬到 300 兜底，避免后台任务 + Web 请求一起把线程池放爆。
                ThreadPool.GetMinThreads(out var minWorkerThreads, out var minCompletionPortThreads);
                if (minWorkerThreads < 300)
                {
                    ThreadPool.SetMinThreads(300, Math.Max(minCompletionPortThreads, 300));
                }
                var builder = WebApplication.CreateBuilder(args);
                builder.Logging.UseKevinLog4Net();//日志
                #region Kestrel Https并绑定证书
                //启用 Kestrel Https 并绑定证书
                //builder.WebHost.UseKestrel(options =>
                //{
                //    options.ConfigureHttpsDefaults(options =>
                //    {
                //        options.ServerCertificate = new System.Security.Cryptography.X509Certificates.X509Certificate2(Path.Combine(AppContext.BaseDirectory, "xxxx.pfx"), "123456");
                //    });
                //});
                //builder.WebHost.UseUrls("https://*");
                #endregion

                //builder.Services.AddKevinRedisCap(builder.Configuration.GetConnectionString("redisConnection"), builder.Configuration.GetConnectionString("dbConnection")); cap
                Path._hostingEnvironment = builder.Environment;
                builder.Services.ConfigureServices(builder.Configuration);


                builder.Services.AddKevinHttpApiClients();
                builder.Services.AddControllers(options =>
                {
                    options.OutputFormatters.RemoveType<StringOutputFormatter>();
                });
                var app = builder.Build();



                //app.MapMcp(); //MCP服务映射MCP端点
                //开启倒带模式运行多次读取HttpContext.Body中的内容 
                app.Use(async (context, next) =>
                {
                    GlobalServices.Set(context.Request.HttpContext.RequestServices);
                    context.Request.EnableBuffering();
                    await next.Invoke();
                });
                //app.Urls.Add("http://*:9901"); // 监听所有网络接口的9901端口
                if (app.Environment.IsDevelopment())
                {

                    app.UseDeveloperExceptionPage();
                    ////注册全局异常处理机制
                    // app.UseExceptionHandler(builder => builder.Run(async context => await GlobalError.ErrorEvent(context)));
                }
                else
                {
                    ////注册全局异常处理机制
                    app.UseExceptionHandler(builder => builder.Run(async context => await GlobalError.ErrorEvent(context)));
                }

                //堆的硬限制设置为2G字节（AI应用需要更多内存，从1G调整为2G）
                AppContext.SetData("GCHeapHardLimit", (ulong)2048 * 1_024 * 1_024);

                //容器化部署：DB_AUTO_MIGRATE=true 时启动阶段自动执行 EF Core 迁移，首次部署即可自动建表并写入种子数据
                //数据库已手工初始化（或需要严格管控升级窗口）时不设置该环境变量即可
                if (bool.TryParse(Environment.GetEnvironmentVariable("DB_AUTO_MIGRATE"), out var autoMigrate) && autoMigrate)
                {
                    using (var scope = app.Services.CreateScope())
                    {
                        var dbContext = scope.ServiceProvider.GetRequiredService<Repository.Database.KevinDbContext>();
                        for (var attempt = 1; ; attempt++)
                        {
                            try
                            {
                                //迁移程序集里没有任何迁移文件时 Migrate() 不会建表，改用 EnsureCreated 按实体模型建表（含种子数据）
                                if (!dbContext.Database.GetMigrations().Any())
                                {
                                    Console.WriteLine("未发现EF迁移文件，改用 EnsureCreated 建表");
                                    dbContext.Database.EnsureCreated();
                                }
                                else
                                {
                                    dbContext.Database.Migrate();
                                }
                                Console.WriteLine("数据库迁移完成");
                                break;
                            }
                            catch (Exception ex) when (attempt < 10)
                            {
                                //容器首次启动时 MySQL 可能还在初始化，这里做有限次重试
                                Console.WriteLine($"数据库迁移失败（第 {attempt} 次），5 秒后重试：{ex.Message}");
                                Thread.Sleep(5000);
                            }
                        }
                    }
                }

                //kevin初始化
                app.UseKevin(builder.Configuration);
                //app.UseKevinConsul(builder.Configuration.GetSection("ConsulSetting").Get<ConsulSetting>(), app.Lifetime);//服务网关  
                app.Run();
            }
            catch (Exception ex)
            {
                Kevin.log4Net.LogHelper<Program>.logger.Error(ex.Message, ex);
                Console.WriteLine(ex.Message);
                throw;
            }
        }
    }
}
