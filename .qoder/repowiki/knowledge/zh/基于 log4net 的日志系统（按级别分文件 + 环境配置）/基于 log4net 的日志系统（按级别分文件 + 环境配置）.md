---
kind: logging_system
name: 基于 log4net 的日志系统（按级别分文件 + 环境配置）
category: logging_system
scope:
    - '**'
source_files:
    - Kevin/kevin.Module/Kevin.log4Net/LoggingBuilderExtensions.cs
    - Kevin/kevin.Module/Kevin.log4Net/LogHelper.cs
    - Kevin/kevin.Module/Kevin.log4Net/EnvironmentConfigHelper.cs
    - Kevin/kevin.Module/Kevin.log4Net/Kevin.log4Net.csproj
    - App/WebApi/LogConfigs/log4.config
    - App/WebApi/LogConfigs/log4.Development.config
    - App/WebApi/LogConfigs/log4.Test.config
    - App/WebApi/Program.cs
---

## 1. 使用的框架与工具

- 核心日志框架：**log4net**（`Kevin.log4Net.csproj` 引用 `log4net`、`Microsoft.Extensions.Logging.Log4Net.AspNetCore`、`log4net.ElasticSearch`）。
- 通过 `Microsoft.Extensions.Logging.Log4Net.AspNetCore` 将 log4net 接入 .NET 的 `ILoggingBuilder`，在 `Program.cs` 中调用 `builder.Logging.UseKevinLog4Net()` 完成初始化。
- 输出目标：`RollingFileAppender`，按 **Debug / Info / Warn / Error** 四个级别分别写入独立文件；ElasticSearch Appender 已预留但被注释掉。

## 2. 关键文件与包

| 文件 | 作用 |
|---|---|
| `Kevin/kevin.Module/Kevin.log4Net/LoggingBuilderExtensions.cs` | `UseKevinLog4Net` 扩展方法，解析配置文件路径并调用 `AddLog4Net` |
| `Kevin/kevin.Module/Kevin.log4Net/EnvironmentConfigHelper.cs` | 读取 `NETCORE_ENVIRONMENT` / `ASPNETCORE_ENVIRONMENT` 环境变量 |
| `Kevin/kevin.Module/Kevin.log4Net/LogHelper.cs` | 提供 `LogHelper.logger`、`LogHelper.GetLog(name)`、泛型 `LogHelper<T>.logger` 两种静态 ILog 入口 |
| `App/WebApi/LogConfigs/log4.config` | 默认 log4net 配置（Debug/Info/Warn/Error 四个 RollingFileAppender） |
| `App/WebApi/LogConfigs/log4.Development.config` | Development 环境覆盖配置（与默认一致） |
| `App/WebApi/LogConfigs/log4.Test.config` | Test 环境覆盖配置 |
| `App/WebApi/Program.cs` | 启动时调用 `UseKevinLog4Net()`，并在顶层 catch 中记录异常 |
| `Kevin/kevin.Module/Kevin.log4Net/Kevin.log4Net.csproj` | 声明依赖 `log4net`、`log4net.ElasticSearch`、`Microsoft.Extensions.Logging.Log4Net.AspNetCore` |

## 3. 架构与约定

### 3.1 初始化流程
1. `Program.Main` 先设置环境变量，再创建 `WebApplication.CreateBuilder`。
2. 紧接着调用 `builder.Logging.UseKevinLog4Net()`，该方法根据 `EnvironmentConfigHelper.GetEnvironment()` 决定加载 `LogConfigs/log4.{env}.config`（如 `log4.Development.config`），若不存在则打印警告并跳过。
3. 最终调用 `log.AddLog4Net(configPath)` 把 log4net 注册为 ASP.NET Core 的日志提供者。

### 3.2 配置结构
- 每个级别一个 `RollingFileAppender`，使用 `LevelRangeFilter` 严格限定只接收该级别（`LevelMin=LevelMax=对应级别`）。
- 输出目录统一为 `Log/`，文件名格式 `yyyy-MM-dd/'Xxx.log'`（即每天生成 `Debug.log` / `Info.log` / `Warn.log` / `Error.log`）。
- 滚动策略同时设置了 `rollingStyle=Size`（`maximumFileSize=1MB`）和 `rollingStyle=Date`，`maxSizeRollBackups=100`，`staticLogFileName=false`，`lockingModel=MinimalLock`。
- root logger 级别设为 `DEBUG`，并单独对 `NHibernate` 设置为 `WARN`。

### 3.3 代码中的使用方式
- 业务代码普遍直接使用 `Kevin.log4Net.LogHelper.logger`（静态 ILog），例如 `AIAgentToolSkillService`、`AIAppsService`、`AIChatsService`、`AITokenQuotaService`、`TAIChatHistorysCreatedEventHandler` 等。
- 也使用泛型形式 `LogHelper<T>.logger`，如 `Program.cs` 顶层 catch 中用 `LogHelper<Program>.logger.Error(...)`。
- 日志内容采用中文占位符 + 字符串拼接的方式（如 `LogHelper.logger.Error("获取 MCP 工具失败...", ex)`），未使用结构化字段序列化。

### 3.4 动态日志（LogHelper.GetLog）
`LogHelper.GetLog(string logName)` 会为每个 `logName+日期` 组合创建一个独立的 log4net repository 和 RollingFileAppender，输出到 `Log/{date}/{logName}.log`，单文件最大 5MB、最多 100 个备份。该 API 用于需要“按业务名 + 天”隔离输出的场景。

## 4. 约定与约束

- **日志级别**：仅使用 Debug / Info / Warn / Error 四级，由 `log4.config` 中四个 appender 的 `LevelRangeFilter` 强制隔离；root 级别为 `DEBUG`。
- **输出位置**：默认 `Log/` 目录，文件名按日期切分（`yyyy-MM-dd`），级别决定文件名后缀（`Debug.log` / `Info.log` / `Warn.log` / `Error.log`）。
- **环境切换**：通过 `NETCORE_ENVIRONMENT` 或 `ASPNETCORE_ENVIRONMENT` 环境变量选择 `log4.{env}.config`；若文件不存在则跳过 log4net 注册并输出警告。
- **线程安全**：`LogHelper.GetLog` 使用 `lockObj` 双重检查锁保证 repository 创建唯一性。
- **多进程写入**：appender 使用 `FileAppender.MinimalLock` 允许多进程写入同一文件。
- **第三方库降噪**：`NHibernate` 的日志级别被显式限制为 `WARN`。
- **ElasticSearch 集成**：`log4net.ElasticSearch` 包已引用，但 appender 及 `<appender-ref>` 均被注释，当前未启用。
- **HTTP 请求日志**：项目还包含 `HttpLogFilter`（`IAsyncActionFilter`）以及 `THttpLog` 实体、`HttpLogService`、`HttpLogRp`，用于把 HTTP 请求/响应落库，属于数据库侧的审计日志，与 log4net 文件日志是两条并行通道。
- **全局异常兜底**：`Program.Main` 的顶层 `catch` 使用 `LogHelper<Program>.logger.Error(ex.Message, ex)` 记录启动期异常后重新抛出。

## 5. 总结

该项目采用 **log4net + Microsoft.Extensions.Logging.Log4Net.AspNetCore** 作为统一的日志基础设施，通过 `UseKevinLog4Net` 扩展方法在启动阶段按环境变量加载对应的 `log4.{env}.config`，以“按级别分文件 + 按天滚动”的方式输出到 `Log/` 目录。业务层主要使用 `LogHelper.logger` 静态 ILog 进行记录，尚未启用结构化日志或 ElasticSearch 输出。