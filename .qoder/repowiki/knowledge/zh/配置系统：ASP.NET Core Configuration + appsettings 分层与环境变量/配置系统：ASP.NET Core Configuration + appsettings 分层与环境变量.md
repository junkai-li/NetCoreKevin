---
kind: configuration_system
name: 配置系统：ASP.NET Core Configuration + appsettings 分层与环境变量
category: configuration_system
scope:
    - '**'
source_files:
    - App/WebApi/Program.cs
    - App/WebApi/appsettings.json
    - App/WebApi/appsettings.Development.json
    - App/WebApi/appsettings.Test.json
    - App/WebApiMcp/Program.cs
    - App/WebApiMcp/EnvironmentConfigHelper.cs
    - Kevin/kevin.Module/Kevin.Common/Helper/ConfigHelper.cs
    - Kevin/kevin.Module/Kevin.Common/Helper/EnvironmentConfigHelper.cs
    - Kevin/kevin.Module/kevin.log4Net/LoggingBuilderExtensions.cs
    - Kevin/kevin.Module/kevin.log4Net/EnvironmentConfigHelper.cs
    - Kevin/kevin.Module/Kevin.Web.Basics/Extensions/ServiceConfiguration.cs
    - Kevin/kevin.EntityFrameworkCore/Database/KevinDbContext.cs
---

## 1. 使用的系统与框架

项目采用 ASP.NET Core 内置的 `Microsoft.Extensions.Configuration` 体系，通过 `WebApplication.CreateBuilder(args)` 自动加载 `appsettings.json`、`appsettings.{Environment}.json`、环境变量与命令行参数。项目没有引入第三方配置库（如 Consul/Vault 作为主配置源），而是以 JSON 文件 + 进程环境变量为主，辅以少量运行时注入。

## 2. 关键文件

- `App/WebApi/Program.cs` — WebApi 入口，调用 `builder.Services.ConfigureServices(builder.Configuration)` 并初始化日志、迁移等。
- `App/WebApi/appsettings.json` — 默认配置（连接串、JWT、Redis、RabbitMQ、AI 相关设置等）。
- `App/WebApi/appsettings.Development.json` / `appsettings.Test.json` — 环境覆盖文件。
- `App/WebApiMcp/Program.cs` + `App/WebApiMcp/EnvironmentConfigHelper.cs` — MCP 网关服务，同样使用 `Configuration.GetRequiredSection("HttpInterToMcpService")` 读取配置。
- `Kevin/kevin.Module/Kevin.Common/Helper/ConfigHelper.cs` — 静态 `IConfiguration` 包装，提供 `GetSection<T>` / `GetValue`。
- `Kevin/kevin.Module/Kevin.Common/Helper/EnvironmentConfigHelper.cs` — 环境常量（`Development` / `Test` / `Formal`）与 `GetEnvironment` / `SetEnvironment`。
- `Kevin/kevin.Module/kevin.log4Net/LoggingBuilderExtensions.cs` + `LogConfigs/log4.{env}.config` — 按环境选择 log4net 配置文件。
- `Kevin/kevin.Module/Kevin.Web.Basics/Extensions/ServiceConfiguration.cs` — 集中注册各模块服务的扩展方法，从 `IConfiguration` 读取各类 Settings 类。
- `Kevin/kevin.EntityFrameworkCore/Database/KevinDbContext.cs` — 从 `IConfiguration` 读取 `dbConnection`、`DBDefaultHasIndexFields`、`MigrationsAssembly`。

## 3. 架构与约定

### 3.1 启动流程中的配置装配

`Program.Main` 中先调用 `EnvironmentConfigHelper.SetEnvironment(EnvironmentConfigHelper.GetEnvironment())`，把 `NETCORE_ENVIRONMENT` / `ASPNETCORE_ENVIRONMENT` 统一写入，再创建 `WebApplication`，随后依次调用 `UseKevinLog4Net()`、`ConfigureServices(Configuration)`、`AddControllers()`、`Build()`、`UseKevin(Configuration)`。

`ServiceConfiguration.ConfigureServices` 中第 105 行调用 `ConfigHelper.Initialize(Configuration)`，把 `IConfiguration` 注入到静态字段，供非 DI 场景（如 `JwtToken`、`AISetting` 等）直接读取。

### 3.2 环境分层

- 三个环境常量：`Development` = "Development"、`Test` = "Test"、`Formal` = ""（空字符串对应 `appsettings.json`）。
- `EnvironmentDictionary` 映射环境名到说明文本，用于打印当前生效的环境。
- `SetEnvironment` 会把传入值同时写入 `NETCORE_ENVIRONMENT` 和 `ASPNETCORE_ENVIRONMENT`；若为 null 则回退到 `Formal`。
- 日志子系统在 `LoggingBuilderExtensions` 中根据 `EnvironmentConfigHelper.GetEnvironment()` 动态拼接 `LogConfigs/log4.{env}.config` 文件名。

### 3.3 配置读取方式

项目中存在两种读取路径：

1. **DI 注入 `IConfiguration`**：`ServiceConfiguration` 中大量使用 `Configuration.GetConnectionString(...)`、`Configuration.GetSection("XxxSetting").Get<XxxSetting>()`，例如 `CorsSetting`、`SignalrRdisSetting`、`AliCloudSMS`、`RabbitMQ`、`EmailSetting`、`AliyunAsr`、`SnowflakeIdSetting`、`OllamaApiSetting`、`QdrantClientSetting`、`AliRerankApiSetting`、`CodeGeneratorSetting`、`HangfireSetting` 等。
2. **静态 `ConfigHelper`**：`ConfigHelper.GetSection<T>(key)` / `GetSection(key)` / `GetValue(key)`，被 `JwtToken`、`AISkillToolManagementService`、`AIChatStorageSetting`、`AITokenQuotaSetting`、`ImageGenerationOptions`、`ModalityOptions`、`OpenAICompatibleSetting` 等使用。

### 3.4 特殊运行期开关

- `DB_AUTO_MIGRATE` 环境变量：`Program.cs` 中 `bool.TryParse(Environment.GetEnvironmentVariable("DB_AUTO_MIGRATE"), out var autoMigrate) && autoMigrate` 控制是否在启动时执行 EF Core 迁移（`Migrate()` 或 `EnsureCreated()`），带最多 10 次重试。
- `ASPNETCORE_IIS_PHYSICAL_PATH`：权限模块中读取该 IIS 物理路径。

### 3.5 配置模型

大部分配置节都有对应的强类型 POCO（如 `CorsSetting`、`SignalrRdisSetting`、`SMSSetting`、`RabbitMQOptions`、`EmailSetting`、`AliAsrSetting`、`SnowflakeIdSetting`、`OllamaApiSetting`、`QdrantClientSetting`、`RerankApiSetting`、`CodeGeneratorSetting`、`HangfireSetting`、`HttpInterToMcpSetting`、`OpenAICompatibleSetting`、`AIChatStorageSetting`、`AITokenQuotaSetting`、`ModalityOptions`、`ImageGenerationOptions` 等），通过 `GetSection<T>()` 绑定。

## 4. 约定与约束

- **环境命名约定**：环境名必须为 `Development`、`Test` 或空字符串（正式），由 `EnvironmentConfigHelper.EnvironmentDictionary` 定义；不在字典中的键会在 `SetEnvironment` 中访问字典时报错。
- **环境变量优先级**：`GetEnvironment()` 优先读 `NETCORE_ENVIRONMENT`，回退到 `ASPNETCORE_ENVIRONMENT`；`SetEnvironment` 会同时写两个变量以保证兼容性。
- **连接串命名约定**：数据库连接串固定键名为 `dbConnection`，Redis 连接串固定键名为 `redisConnection`，多处代码硬编码读取这两个键。
- **迁移程序集可覆盖**：`appsettings.json` 中 `MigrationsAssembly` 注释说明“其他环境可以覆盖这个配置项，指定不同的迁移程序集”。
- **AES Key/IV 轮换约束**：`appsettings.json` 中 `AESInfo` 注释明确说明 Key 必须是 16/24/32 字节、IV 必须是 16 字节，任意变动会导致历史密文不可解密，轮换时需同时迁移密文。
- **AI 存储上限约束**：`AIChatStorageSetting` 注释说明 MySQL 限制的是单条 SQL 包体积（`max_allowed_packet`，默认 4MB），建议同一行合计不超 80 万字符（约 2.4MB）；填 0 或负数视为未配置，沿用代码默认值。
- **技能脚本 URL 白名单**：`SkillToolSecuritySetting.IsOpenAllowedUrlPrefixes` 为 false 时关闭校验，开启后仅允许命中 `AllowedUrlPrefixes` 前缀的地址。
- **OpenAI 兼容 API Key 管理**：`OpenAICompatibleSetting.ApiKeys` 数组承载外部客户端密钥，包含 `Key`、`Name`、`UserId`、`TenantId`。
- **AI Token 额度**：`AITokenQuotaSetting.MonthlyQuota` 由每月 1 日定时任务按此值给所有用户颁发。
- **GC 堆限制**：`Program.cs` 中 `AppContext.SetData("GCHeapHardLimit", 2048 * 1_024 * 1_024)` 将堆硬限制设为 2GB。
- **线程池下限兜底**：`Program.cs` 中当 `ThreadPool.MinThreads` 小于 200 时强制设置为 200，避免容器内同步等待 Redis 导致积压。
- **log4net 配置文件路径**：`LogConfigs/log4.config` 为默认，`LogConfigs/log4.Development.config`、`LogConfigs/log4.Test.config` 为环境覆盖，由 `LoggingBuilderExtensions` 按环境拼接。
- **MCP 网关要求**：`App.WebApi.Mcp/Program.cs` 中 `builder.Configuration.GetRequiredSection("HttpInterToMcpService").Get<HttpInterToMcpSetting>() ?? throw ...` 强制要求该节点存在，否则启动即抛异常。
- **配置未初始化保护**：`ConfigHelper` 的 `Initialize` 未调用时，`GetSection` / `GetValue` 抛出 `InvalidOperationException("配置未初始化，请先调用Initialize方法")`。
- **Consul 端口不能写在 appsettings.json**：`ConsulSetting` 注释写明“服务端口 因为要运行多个实例，端口不能在appsettings.json里配置，在docker容器运行时传入”，实际由 `ApplicationBuilderExtensions` 解析 `setting.ServicePort`。
- **Shell/Python 工具的安全护栏**：`CommandGuardrails.cs` 与 `PythonToolsService.cs` 中禁止访问 `appsettings.json` 等配置文件，防止 AI 工具读取敏感配置。