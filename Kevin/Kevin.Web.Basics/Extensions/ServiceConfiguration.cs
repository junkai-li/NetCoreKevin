using kevin.Application.Services.AI;
using kevin.Cache;
using kevin.CodeGenerator;
using kevin.CodeGenerator.Dto;
using kevin.DistributedLock;
using kevin.Domain.EventBus;
using kevin.FileStorage;
using kevin.Ioc;
using kevin.Ioc.TieredServiceRegistration;
using kevin.Permission;
using kevin.RabbitMQ;
using Kevin.AI;
using Kevin.Api.Versioning;
using Kevin.Asr;
using Kevin.Asr.AliCloud.Models;
using Kevin.Authentication.Jwt;
using Kevin.Common.App.Global;
using Kevin.Common.Helper;
using Kevin.Cors;
using Kevin.Cors.Models;
using Kevin.Email;
using Kevin.Hangfire;
using Kevin.Hangfire.Models;
using Kevin.HttpApiClients.Helper;
using Kevin.RAG;
using Kevin.RAG.Ollama.Models;
using Kevin.RAG.Qdrant.Models;
using Kevin.RAG.Rerank.Models;
using Kevin.SignalR;
using Kevin.SignalR.Models;
using Kevin.SMS;
using Kevin.SnowflakeId;
using Kevin.SnowflakeId.Models;
using Kevin.Web.Filters;
using Kevin.Web.Filters.TransactionScope;
using Kevin.Web.Basics.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Repository.Database;
using System.Text.Encodings.Web;
using Web.Filters;
namespace Web.Extension
{
    public static class ServiceConfiguration
    {
        public static IServiceCollection ConfigureServices(this IServiceCollection services, IConfiguration Configuration)
        {
            Console.InputEncoding = System.Text.Encoding.UTF8;
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            ConsoleHelper.PrintFrameworkName("欢迎使用NetCoreKevin🤖 AI企业级Agent框架");
            ConsoleHelper.PrintWithTypewriterEffect("🤖...初始化......");
            #region json配置
            //json动态响应压缩https://docs.microsoft.com/zh-cn/aspnet/core/performance/response-compression?view=aspnetcore-5.0
            services.AddResponseCompression();
            services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = long.MaxValue;
            });
            //请求配置
            services.Configure<KestrelServerOptions>(options =>
            {
                options.AllowSynchronousIO = true;
                options.Limits.MaxRequestBodySize = int.MaxValue;//请求流大小
            });

            services.Configure<IISServerOptions>(options =>
            {
                options.AllowSynchronousIO = true;
            });

            services.AddHsts(options =>
            {
                options.MaxAge = TimeSpan.FromDays(365);
            });
            #endregion

            #region JWT鉴权

            services.AddKevinAuthenticationJwt(Configuration);

            #endregion

            #region 权限校验 
            //权限校验
            services.AddKevinAuthorizationPermission(Configuration);
            #endregion

            #region 注册常用 

            //注册全局过滤器
            services.AddMvc(config =>
            {
                //数据权限预热：必须排在最前，保证后续仓储查询直接读请求缓存，而不是同步等待数据库
                config.Filters.Add(typeof(DataPermissionWarmupFilter));
                config.Filters.Add(new ResultFilter());
                //添加过滤器
                config.Filters.Add(typeof(HttpLogFilter));

                config.Filters.Add(typeof(TransactionScopeFilter));
            });
            ConfigHelper.Initialize(Configuration);
            //注册HttpContext
            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            //IMemoryCache 供 OpenAI 兼容接口网关层按租户缓存启用中的 Key 列表（避免每次请求都走 DB + AES 解密）
            services.AddMemoryCache();
            #endregion

            services.AddControllers()
                .AddJsonOptions(option =>
                {
                    option.JsonSerializerOptions.Converters.Add(new Common.Json.DateTimeConverter());
                    option.JsonSerializerOptions.Converters.Add(new Common.Json.DateTimeNullConverter());
                    option.JsonSerializerOptions.Converters.Add(new Common.Json.LongConverter());
                    option.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;// 或者使用其他适当的编码器
                    option.JsonSerializerOptions.WriteIndented = true; // 可选，美化输出 
                    option.JsonSerializerOptions.MaxDepth = 128; // 可选，设置最大深度
                })
                .AddControllersAsServices(); //控制器当做实例创建 
            services.AddKevinApiVersioning(); //api版本

            #region 缓存服务模式
            //注册缓存服务 内存模式
            services.AddKevinMemoryCache();
            #endregion

            #region 分布式锁服务注册 
            services.AddKevinDistributedLockRedis(Configuration.GetConnectionString("redisConnection"));
            #endregion


            //App服务注册
            RegisterAppServices(services, Configuration);
            services.AddKevinCors(Configuration.GetSection("CorsSetting").Get<CorsSetting>());

            #region 注入SignalRRedis
            services.AddKevinSignalRRedis(options =>
            {
                var newoptions = Configuration.GetRequiredSection("SignalrRdisSetting").Get<SignalrRdisSetting>();
                options.url = newoptions.url;
                options.password = newoptions.password;
                options.port = newoptions.port;
                options.defaultDatabase = newoptions.defaultDatabase;
                options.configurationChannel = newoptions.configurationChannel;
                options.hostname = newoptions.hostname;
                options.cacheMySignalRKeyName = newoptions.cacheMySignalRKeyName;
            });
            #endregion

            services.AddKevinMediatRDomainEventBus(ReflectionScheduler.GetAllReferencedAssemblies());//初始化

            #region 注册短信服务  

            services.AddAliCloudSMS(options =>
            {
                var settings = Configuration.GetRequiredSection("AliCloudSMS").Get<Kevin.SMS.AliCloud.Models.SMSSetting>()!;
                options.AccessKeyId = settings.AccessKeyId;
                options.AccessKeySecret = settings.AccessKeySecret;
            });

            #endregion

            #region 注册文件服务 
            //注册文件服务 需要和静态文件中间件配合使用 配置保持一致
            services.AddKevinStaticFilesStorage(options =>
            {
                options.Endpoint = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "KevinFlies");
            });
            #endregion

            #region MCP服务注册
            //services.AddKevinMCPServer(options =>
            //{
            //    var settings = Configuration.GetRequiredSection("MCPSseClient").Get<MCPSseClientSetting>()!;
            //    options.Name = settings.Name;
            //    options.Url = settings.Url;
            //    options.UseStreamableHttp = false;
            //    options.AdditionalHeaders = default;
            //    options.ConnectionTimeout = default;
            //});  
            #endregion

            #region MQ服务注入

            services.AddKevinRabbitMQ(options =>
            {
                var settings = Configuration.GetRequiredSection("RabbitMQ").Get<RabbitMQOptions>()!;
                options.HostName = settings.HostName;
                options.Port = settings.Port;
                options.UserName = settings.UserName;
                options.Password = settings.Password;
                options.VirtualHost = settings.VirtualHost;
            });

            #endregion 

            #region 邮件服务

            services.AddEmailService(options =>
            {
                var settings = Configuration.GetRequiredSection("EmailSetting").Get<EmailSetting>()!;
                options.SmtpServer = settings.SmtpServer;
                options.AccountName = settings.AccountName;
                options.AccountPassword = settings.AccountPassword;
                options.Port = settings.Port;
            });

            #endregion

            #region Asr

            services.AddAliCloudAsrService(options =>
            {
                var settings = Configuration.GetRequiredSection("AliyunAsr").Get<AliAsrSetting>()!;
                options.AccessKeyId = settings.AccessKeyId;
                options.AccessKeySecret = settings.AccessKeySecret;
                options.AsrAppKey = settings.AsrAppKey; 
            });

            #endregion

            #region 雪花id
            services.AddKevinSnowflakeId(options =>
            {
                var settings = Configuration.GetRequiredSection("SnowflakeIdSetting").Get<SnowflakeIdSetting>()!;
                options.MachineId = settings.MachineId;
                options.DataCenterId = settings.DataCenterId;
            });
            #endregion

            #region AI相关注入

            //services.AddAIClient();
            services.AddAIAgentClient();

            services.AddRAGQdrantAndOllama(options =>
            {
                var settings = Configuration.GetRequiredSection("OllamaApiSetting").Get<OllamaApiSetting>()!;
                options.Url = settings.Url;
                options.DefaultModel = settings.DefaultModel;
                options.ApiKey = settings.ApiKey;
            }, options2 =>
            {
                var settings = Configuration.GetRequiredSection("QdrantClientSetting").Get<QdrantClientSetting>()!;
                options2.Url = settings.Url;
                options2.ApiKey = settings.ApiKey;
                options2.CertificateThumbprint = settings.CertificateThumbprint;
                options2.MemoryEmbeddingSize = settings.MemoryEmbeddingSize;
            }, options3 =>
            {
                var settings = Configuration.GetRequiredSection("AliRerankApiSetting").Get<RerankApiSetting>()!;
                options3.Url = settings.Url;
                options3.ApiKey = settings.ApiKey;
                options3.DefaultModel = settings.DefaultModel;
            });
            #endregion

            #region 代码生成器

            services.AddKevinCodeGenerator(options =>
            {
                var settings = Configuration.GetRequiredSection("CodeGeneratorSetting").Get<CodeGeneratorSetting>()!;
                options.CodeGeneratorItems = settings.CodeGeneratorItems;

            });

            #endregion

            #region Hangfire服务注入 
            //services.AddKevinHangfireRedis(options =>
            //{
            //    var newoptions = Configuration.GetRequiredSection("HangfireRedisSetting").Get<HangfireRedisSetting>();
            //    if (newoptions != default)
            //    {
            //        options.Db = newoptions.Db;
            //        options.RedisConnectionString = newoptions.RedisConnectionString;
            //        options.Prefix = newoptions.Prefix;
            //    }
            //});
            services.AddKevinHangfireMemoryStorage();
            // AI 自动任务启动对账：以 TAITaskConfig 为权威源同步任务到 Hangfire（内存存储重启重建 / Redis 持久化幂等重放，双存储兼容）
            services.AddHostedService<kevin.Application.Services.AI.Tools.AITaskStartupReconcileService>();
            #endregion

            #region 反射统一注入，最后注入可以替换掉之前注册的服务，达到全局替换的目的
            //把控制器作为服务注册，然后使用它内置的ioc来替换原来的控制器的创建器
            services.AddControllersWithViews().AddControllersAsServices();
            services.ReplaceIocControllerActivator();
            #endregion  

            // 官方 OpenAI 协议托管端点（/api/v1/chat/completions、/api/v1/models）
            services.AddKevinOpenAIHosting();

            return services;
        }

        /// <summary>
        /// 使用UseKevin
        /// UseKevin
        /// </summary>
        /// <param name="app"></param>
        /// <returns></returns>
        public static IApplicationBuilder UseKevin(this IApplicationBuilder app, IConfiguration Configuration)
        {
            /////json压缩
            app.UseResponseCompression();
            app.UseHsts();
            //注册跨域信息
            app.UseKevinCors();
            //强制重定向到Https
            app.UseHttpsRedirection();
            //静态文件中间件 (UseStaticFiles) 返回静态文件，并简化进一步请求处理。 
            string staticFilePath = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "KevinFlies");
            Directory.CreateDirectory(staticFilePath);
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(staticFilePath), // 自定义文件夹路径
                RequestPath = new PathString("/KevinFlies") // 自定义 URL 前缀路径
            });

            app.UseKevinUseSwagger();

            app.UseRouting();

            //注册用户认证机制,必须放在 UseCors UseRouting 之后
            app.UseAuthentication();
            app.UseAuthorization();

            // 官方 OpenAI 协议托管端点的 API Key 鉴权 + 请求体修复（中间件版，先于端点路由执行）
            app.UseKevinOpenAIHostingMiddleware();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                // 官方 OpenAI 协议托管端点（Chat Completions + 模型列表，API Key 鉴权）
                endpoints.MapKevinOpenAIHosting();
                   // 一对一智能体聊天室 Hub：与 MySignalRHub 走同一套 Redis 背板分组，只是多一个可双向收发的房间 Hub            
                endpoints.MapHub<ChatRoomHub>("/api/ChatRoomHub");
            });
            app.UseKevinRedisSignalR(options =>
            {
                var newoptions = Configuration.GetRequiredSection("SignalrRdisSetting").Get<SignalrRdisSetting>();
                options.url = newoptions.url;
                options.password = newoptions.password;
                options.port = newoptions.port;
                options.defaultDatabase = newoptions.defaultDatabase;
                options.configurationChannel = newoptions.configurationChannel;
                options.hostname = newoptions.hostname;
                options.cacheMySignalRKeyName = newoptions.cacheMySignalRKeyName;
            });
            
            GlobalServices.Set(app.ApplicationServices);
            //静态助手（HttpClientHelper 等）要从容器取 IHttpClientFactory，这里显式把根容器喂进去：
            //Program 的请求中间件会把 GlobalServices.ServiceProvider 覆盖成逐个请求的作用域容器，
            //靠反射探测既可能取到已释放的作用域，也可能在容器就绪前被首次调用而拿到null
            HttpClientHelper.Init(app.ApplicationServices);
            #region Hangfire服务注入  
            app.UseKevinHangfire(options =>
            {
                var newoptions = Configuration.GetRequiredSection("HangfireSetting").Get<HangfireSetting>();
                options.userSetting = newoptions.userSetting;
            });
            #endregion

            return app;
        }

        /// <summary>
        /// App服务注册
        /// </summary>
        /// <param name="services"></param>
        /// <param name="assembly"></param>
        /// <returns></returns>
        public static void RegisterAppServices(this IServiceCollection services, IConfiguration Configuration)
        {
            //AddSingleton→AddTransient→AddScoped 
            //AddSingleton的生命周期：

            //项目启动 - 项目关闭   相当于静态类 只会有一个

            //AddScoped的生命周期：

            //请求开始 - 请求结束  在这次请求中获取的对象都是同一个

            //  AddTransient的生命周期：

            //请求获取 -（GC回收 - 主动释放） 每一次获取的对象都不是同一个
            //为各数据库注入连接字符串 
            Repository.Database.KevinDbContext.ConnectionString = Configuration.GetConnectionString("dbConnection");
            Repository.Database.KevinDbContext.DBDefaultHasIndexFields = Configuration.GetRequiredSection("DBDefaultHasIndexFields").Get<string>().Split(",").ToList();
            services.AddDbContextPool<Repository.Database.KevinDbContext>(options => { }, 100);
            services.AddScoped<KevinDbContext, KevinDbContext>();
        }

    }
}
