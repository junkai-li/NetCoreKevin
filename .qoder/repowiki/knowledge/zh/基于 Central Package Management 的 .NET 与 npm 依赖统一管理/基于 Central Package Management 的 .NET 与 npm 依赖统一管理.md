---
kind: dependency_management
name: 基于 Central Package Management 的 .NET 与 npm 依赖统一管理
category: dependency_management
scope:
    - '**'
source_files:
    - Directory.Packages.props
    - NetCoreKevin.sln
    - App/WebApi/App.WebApi.csproj
    - App/WebApiMcp/App.WebApi.Mcp/App.WebApi.Mcp.csproj
    - Kevin/Domain/kevin.Domain.csproj
    - Kevin/RepositorieRps/kevin.RepositorieRps.csproj
    - Kevin/kevin.Module/Kevin.Common/Kevin.Common.csproj
    - Kevin/kevin.Module/Kevin.Authentication.Jwt/Kevin.Authentication.Jwt.csproj
    - Kevin/kevin.Module/Kevin.RabbitMQ/kevin.RabbitMQ.csproj
    - Kevin/kevin.Module/Kevin.SignalR/Kevin.SignalR.csproj
    - Kevin/kevin.Module/Kevin.Cap/kevin.Cap.csproj
    - Kevin/kevin.Module/Kevin.FileStorage/kevin.FileStorage.csproj
    - Kevin/kevin.Module/kevin.AI.AgentFramework/kevin.AI.AgentFramework.csproj
    - Kevin/kevin.Module/kevin.Share/kevin.Domain.Share.csproj
    - Kevin/kevin.Module/Kevin.ALL.Module/Kevin.ALL.Module.csproj
    - Test/Kevin.Web.Test/Kevin.Unit.Tests.csproj
    - Test/Kvin.Integration.Tests/Kevin.Integration.Tests.csproj
    - vue/kevin.web.vue/package.json
    - vue/kevin.web.vue/package-lock.json
---

## 1. 使用的系统/方法

仓库采用两套并行的依赖管理方案：

- **.NET（服务端）**：使用 NuGet 的 **Central Package Management (CPM)**，通过根目录 `Directory.Packages.props` 集中声明所有 `PackageVersion`，各 `.csproj` 仅写包名不写版本。同时启用 `ManagePackageVersionsCentrally=true` 与 `CentralPackageTransitivePinningEnabled=true`，使传递依赖也按此处版本对齐。
- **Vue（前端）**：使用 npm + `package.json` + `package-lock.json`，位于 `vue/kevin.web.vue/`。

未检出 `nuget.config`、`PackageSourceMapping`、`PrivatePackages` 等私有源配置，也未发现 `vendor/` 或源码级 vendoring 策略；NuGet 包通过默认 nuget.org 源解析。

## 2. 关键文件

- `Directory.Packages.props`：全仓唯一的 NuGet 版本清单（约 100+ 个包），包含 CPM 开关与全部 `<PackageVersion>`。
- `NetCoreKevin.sln`：解决方案聚合了 App / Kevin / Test / Module 四大分组下的 30+ 个项目，所有项目均引用 CPM。
- 各 `.csproj`（如 `App/WebApi/App.WebApi.csproj`、`Kevin/Domain/kevin.Domain.csproj`、`Kevin/kevin.Module/Kevin.Common/Kevin.Common.csproj` 等）：仅含 `<PackageReference Include="..." />`，无版本号。
- `vue/kevin.web.vue/package.json`：前端依赖与脚本定义。
- `vue/kevin.web.vue/package-lock.json`：npm 锁定文件。

## 3. 架构与约定

- **版本单一来源**：`Directory.Packages.props` 是 NuGet 版本的唯一真相源。新增/升级包时只需修改该文件，所有项目的 `PackageReference` 自动生效。
- **传递依赖强制对齐**：`CentralPackageTransitivePinningEnabled=true` 使第三方库的间接依赖也被统一到此处版本，避免“最低版本冲突”导致的漏洞告警（文件中注释明确说明了这一意图）。
- **示例性显式覆盖**：对已知不兼容 .NET 10 的传递依赖，以显式 `<PackageVersion>` 覆盖——例如 `Lib.Harmony` 被抬升到 `2.4.3`，注释写明“抬升 HttpMataki.NET.Auto 的 Harmony 传递依赖：2.4.1 不支持 .NET 10”。
- **模块化分层**：`.csproj` 按领域分层组织（Domain / Application / RepositorieRps / WebApi / Mcp），以及 `Kevin.Module` 下按能力拆分的子模块（`Kevin.Cache`、`Kevin.Cap`、`Kevin.RabbitMQ`、`Kevin.SignalR`、`Kevin.SMS`、`Kevin.Email`、`Kevin.Asr`、`Kevin.Authentication.Jwt`、`Kevin.log4Net`、`Kevin.Permission`、`Kevin.Ioc`、`Kevin.HttpApiClients`、`Kevin.Consul`、`Kevin.DistributedLock`、`Kevin.CodeGenerator`、`Kevin.Versioning.Swagger`、`Kevin.Hangfire`、`kevin.AI.AgentFramework`、`kevin.Cache`、`kevin.Cap`、`kevin.Domain.EventBus`、`kevin.FileStorage`、`kevin.RAG`、`kevin.SnowflakeId`、`kevin.Share` 等），每个模块独立声明自身所需的最小包集合。
- **前端依赖**：`package.json` 中 `dependencies` 与 `devDependencies` 分离，脚本提供 `serve` / `build` / `lint` 及 `:dev` / `:pre` 变体，对应不同环境模式。

## 4. 观察到的约定与约束

- **约定（描述性）**：所有 `.csproj` 中的 `<PackageReference>` 都不带 `Version` 属性，版本统一由 `Directory.Packages.props` 提供。
- **约束（可验证）**：`Directory.Packages.props` 中设置了 `ManagePackageVersionsCentrally=true`，因此若在 `.csproj` 中直接指定版本会触发 CPM 校验错误（这是 MSBuild/NuGet 层面的硬性约束）。
- **约束（可验证）**：`CentralPackageTransitivePinningEnabled=true` 使传递依赖版本被强制收敛到此处声明的版本，构建期会拒绝不一致的传递依赖图。
- **约束（可验证）**：`vue/kevin.web.vue/package-lock.json` 存在，npm 安装行为受其锁定，保证前端依赖树可复现。
- **约束（可验证）**：`.csproj` 中大量出现 `Microsoft.EntityFrameworkCore.*`、`Microsoft.Extensions.*`、`Microsoft.AspNetCore.*` 系列包，且版本集中在 `10.0.14` 附近，表明整个后端栈对齐 .NET 10 SDK。
- **约束（可验证）**：测试相关包（`xunit`、`FluentAssertions`、`AutoFixture.Xunit2`、`Microsoft.NET.Test.Sdk`、`coverlet.collector`、`Microsoft.AspNetCore.Mvc.Testing`）集中在 `Directory.Packages.props` 中，供 `Test/` 下项目复用。
- **约束（可验证）**：未见 `nuget.config`、`GlobalPackagesFolder`、`PackageSourceMapping` 或 `PrivatePackages` 配置，说明当前未接入私有 NuGet 源或包映射规则。
- **约束（可验证）**：未发现任何 `vendor/`、`third_party/` 或源码级 vendoring 目录，NuGet 包均以远程下载方式恢复。
