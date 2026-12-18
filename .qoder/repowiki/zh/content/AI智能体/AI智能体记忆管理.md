# AI智能体记忆管理

<cite>
**本文引用的文件**   
- [TAIAgentMemory.cs](file://Kevin/Domain/Entities/AI/TAIAgentMemory.cs)
- [AIAgentMemoryService.cs](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs)
- [IAIQdrantAgentMemoryService.cs](file://Kevin/Domain/Interfaces/IServices/AI/IAIQdrantAgentMemoryService.cs)
- [AIAgentMemoriesController.cs](file://Kevin/ Kevin.Web.Basics/Controllers/AI/AIAgentMemoriesController.cs)
- [AIMemoryModuleConfigTasks.cs](file://Kevin/Application/TaskModuleConfigs/AIMemoryModuleConfigTasks.cs)
</cite>

## 目录

1. [简介](#简介)
2. [项目结构](#项目结构)
3. [核心组件](#核心组件)
4. [架构总览](#架构总览)
5. [关键组件详解](#关键组件详解)
6. [依赖关系分析](#依赖关系分析)
7. [性能与可用性特征](#性能与可用性特征)
8. [故障排查指南](#故障排查指南)
9. [结论](#结论)

## 简介

AI智能体记忆管理用于在用户、租户、智能体三维隔离下，持久化并检索用户的长期与短期记忆。系统支持：

- 通过对话中的内置记忆工具自动沉淀偏好、事实、任务、决策、踩坑、技能等类型记忆；
- 按关键词或语义向量检索记忆，并在 Qdrant 不可用时自动降级到数据库关键词搜索；
- 对短期记忆设置过期时间，由定时任务批量软删除并清理向量；
- 提供管理端分页查询、新增编辑、删除和按智能体分组统计能力；
- 在写入主流程时优先落库，再异步同步向量，保证数据库主流程不受外部存储影响。

该功能同时服务于两类调用方：

- **AI 工具侧**：`SaveMemory` / `SearchMemory` / `UpdateMemory` / `DeleteMemory` 等工具方法；
- **管理端 HTTP 接口**：分页列表、新增编辑、删除、按智能体计数。

## 项目结构

记忆管理相关代码分布在领域实体、应用服务、控制器、定时任务和向量检索接口中：

```mermaid
graph TB
Controller["AIAgentMemoriesController<br/>HTTP 管理接口"] --> Service["AIAgentMemoryService<br/>记忆业务服务"]
Service --> Entity["TAIAgentMemory<br/>记忆实体"]
Service --> Repo["IAIAgentMemoryRp<br/>数据访问接口"]
Service --> VectorInterface["IAIQdrantAgentMemoryService<br/>Qdrant 向量接口"]
Task["AIMemoryModuleConfigTasks<br/>Hangfire 定时任务"] --> Service
```

**图表来源**   
- [AIAgentMemoriesController.cs:18-85](file://Kevin/ Kevin.Web.Basics/Controllers/AI/AIAgentMemoriesController.cs#L18-L85)
- [AIAgentMemoryService.cs:24-33](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L24-L33)
- [TAIAgentMemory.cs:13-20](file://Kevin/Domain/Entities/AI/TAIAgentMemory.cs#L13-L20)
- [IAIQdrantAgentMemoryService.cs:24-69](file://Kevin/Domain/Interfaces/IServices/AI/IAIQdrantAgentMemoryService.cs#L24-L69)
- [AIMemoryModuleConfigTasks.cs:10-26](file://Kevin/Application/TaskModuleConfigs/AIMemoryModuleConfigTasks.cs#L10-L26)

**章节来源**   
- [AIAgentMemoriesController.cs:18-85](file://Kevin/ Kevin.Web.Basics/Controllers/AI/AIAgentMemoriesController.cs#L18-L85)
- [AIAgentMemoryService.cs:24-33](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L24-L33)
- [TAIAgentMemory.cs:13-20](file://Kevin/Domain/Entities/AI/TAIAgentMemory.cs#L13-L20)
- [IAIQdrantAgentMemoryService.cs:24-69](file://Kevin/Domain/Interfaces/IServices/AI/IAIQdrantAgentMemoryService.cs#L24-L69)
- [AIMemoryModuleConfigTasks.cs:10-26](file://Kevin/Application/TaskModuleConfigs/AIMemoryModuleConfigTasks.cs#L10-L26)

## 核心组件

### 记忆实体 TAIAgentMemory

`TAIAgentMemory` 是用户级记忆的持久化模型，字段设计围绕“谁的记忆、属于哪个智能体、是否过期、重要程度、如何检索”展开：

| 字段 | 含义 | 行为说明 |
|---|---|---|
| `UserId` | 记忆归属用户 | 与租户、智能体共同构成检索隔离维度 |
| `TenantId` | 租户标识 | 多租户隔离 |
| `AIAppsId` | 记忆归属智能体 | 不同智能体的记忆互不可见 |
| `AIChatsId` | 写入时的对话标识 | 仅记录来源 |
| `MemoryType` | 记忆类型 | 支持偏好、事实、任务、决策、踩坑、技能、其他 |
| `Keywords` | 逗号分隔关键词 | 用于数据库关键词检索 |
| `Content` | 记忆内容 | 展示与召回的主要文本 |
| `Importance` | 重要程度 0~10 | 高重要度参与排序与 fallback 召回 |
| `ExpireTime` | 短期记忆过期时间 | 为空表示长期记忆 |
| `HitCount` | 自动召回命中次数 | 高频经验信号 |
| `LastHitTime` | 最近一次自动召回时间 | 高频经验信号 |

**章节来源**   
- [TAIAgentMemory.cs:13-83](file://Kevin/Domain/Entities/AI/TAIAgentMemory.cs#L13-L83)

### 记忆业务服务 AIAgentMemoryService

`AIAgentMemoryService` 是记忆管理的核心服务，承担以下职责：

- 管理端分页查询、按智能体分组统计；
- 保存、更新、删除记忆；
- 显式搜索记忆；
- 自动召回上下文构建；
- 过期记忆清理；
- 数据库与 Qdrant 向量之间的降级与同步。

服务采用“数据库为主、向量为辅”的策略：写操作先落库，再尝试同步向量；读操作优先走 Qdrant 语义检索，失败或无结果时降级到数据库关键词检索。

**章节来源**   
- [AIAgentMemoryService.cs:16-33](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L16-L33)

### Qdrant 向量检索接口 IAIQdrantAgentMemoryService

该接口定义向量层的契约，包括：

- 客户端可用性判断；
- 向量写入；
- 语义搜索；
- 结构化命中返回；
- 向量删除。

当该服务未注册或不可用时，`AIAgentMemoryService` 会自动降级到数据库关键词搜索，不会中断主流程。

**章节来源**   
- [IAIQdrantAgentMemoryService.cs:5-69](file://Kevin/Domain/Interfaces/IServices/AI/IAIQdrantAgentMemoryService.cs#L5-L69)

### 管理端控制器 AIAgentMemoriesController

控制器暴露四个 HTTP 接口：

| 接口 | 方法 | 用途 |
|---|---|---|
| `GetPageData` | POST | 分页获取当前用户的记忆，支持智能体、重要程度区间、关键词筛选 |
| `AddEdit` | POST | 新增或编辑记忆，白名单字段映射，服务端强制维护归属 |
| `Delete` | DELETE | 软删除记忆并同步删除向量 |
| `GetCountsByAIApps` | GET | 按智能体分组统计当前用户的有效记忆数 |

所有接口均要求登录态，并在服务层进行用户归属校验。

**章节来源**   
- [AIAgentMemoriesController.cs:18-85](file://Kevin/ Kevin.Web.Basics/Controllers/AI/AIAgentMemoriesController.cs#L18-L85)

### 定时任务 AIMemoryModuleConfigTasks

定时任务负责每天凌晨清理已过期的短期记忆：

- 使用 Hangfire 注册重复任务；
- 调用服务的过期清理方法；
- 清理过程幂等，可重复执行；
- 软删除后同步删除 Qdrant 向量。

**章节来源**   
- [AIMemoryModuleConfigTasks.cs:10-26](file://Kevin/Application/TaskModuleConfigs/AIMemoryModuleConfigTasks.cs#L10-L26)

## 架构总览

整体数据流分为三类：

1. **写入流**：保存、更新、新增 → 数据库落库 → 尝试同步向量；
2. **读取流**：显式搜索 → 优先 Qdrant 语义检索 → 降级数据库关键词检索；
3. **自动召回流**：提问过滤 → Qdrant 高阈值检索 → 累加命中次数 → 格式化注入上下文。

```mermaid
sequenceDiagram
participant Client as "前端或 AI 工具"
participant Controller as "AIAgentMemoriesController"
participant Service as "AIAgentMemoryService"
participant Repo as "IAIAgentMemoryRp"
participant Vector as "IAIQdrantAgentMemoryService"
Client->>Controller : "POST GetPageData"
Controller->>Service : "GetPageData"
Service->>Repo : "查询未删除且未过期的记忆"
Repo-->>Service : "分页结果"
Service-->>Controller : "dtoPageData"
Controller-->>Client : "记忆列表"
Client->>Service : "SaveMemoryAsync"
Service->>Repo : "新增记忆"
Repo-->>Service : "持久化成功"
Service->>Vector : "UpsertMemoryVectorAsync"
Vector-->>Service : "成功或异常"
Service-->>Client : "保存结果"
```

**图表来源**   
- [AIAgentMemoriesController.cs:37-44](file://Kevin/ Kevin.Web.Basics/Controllers/AI/AIAgentMemoriesController.cs#L37-L44)
- [AIAgentMemoryService.cs:105-158](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L105-L158)
- [AIAgentMemoryService.cs:190-308](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L190-L308)
- [IAIQdrantAgentMemoryService.cs:31-35](file://Kevin/Domain/Interfaces/IServices/AI/IAIQdrantAgentMemoryService.cs#L31-L35)

## 关键组件详解

### 保存记忆 SaveMemoryAsync

保存流程包含完整校验、去重检查、独立作用域落库和向量同步：

```mermaid
flowchart TD
Start(["进入 SaveMemoryAsync"]) --> CheckUser["校验当前用户"]
CheckUser --> CheckContent["校验内容与长度"]
CheckContent --> CheckType["校验 memoryType"]
CheckType --> CheckImportance["校验 importance 范围"]
CheckImportance --> CheckKeywords["校验 keywords 非空与长度"]
CheckKeywords --> CheckExpire["校验 task 类型必须带 expireTime"]
CheckExpire --> Dedup["按关键词查重"]
Dedup --> Insert["独立作用域插入记录"]
Insert --> SyncVector["尝试同步向量"]
SyncVector --> End(["返回保存结果"])
```

**图表来源**   
- [AIAgentMemoryService.cs:190-308](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L190-L308)

关键行为：

- `task` 类型必须传入过期时间；
- 相同用户、租户、智能体下若内容高度相似，提示改用更新；
- 写入使用独立作用域，避免影响本轮对话的后续落库；
- 向量同步失败不阻断数据库主流程。

**章节来源**   
- [AIAgentMemoryService.cs:190-308](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L190-L308)

### 搜索记忆 SearchMemoryAsync

搜索流程优先走 Qdrant 语义检索，失败或无结果时降级到数据库关键词检索：

```mermaid
flowchart TD
Start(["进入 SearchMemoryAsync"]) --> TryVector["尝试 Qdrant 语义检索"]
TryVector --> HasResult{"是否有结果"}
HasResult --> |是| ReturnVector["返回向量搜索结果"]
HasResult --> |否| Fallback["降级到数据库关键词检索"]
Fallback --> BuildPredicate["按关键词构建 OR 条件"]
BuildPredicate --> FilterType["按 memoryType 过滤"]
FilterType --> Sort["按重要度、命中次数、创建时间排序"]
Sort --> TakeTop["取前 10 条"]
TakeTop --> HasExact{"是否精确匹配"}
HasExact --> |是| ReturnExact["返回精确匹配结果"]
HasExact --> |否| ReturnFallback["返回重要度≥7 的高价值记忆"]
```

**图表来源**   
- [AIAgentMemoryService.cs:332-437](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L332-L437)

关键行为：

- 向量检索失败会打印日志并继续降级；
- 数据库检索支持逗号分隔的多类型过滤；
- 无精确匹配时返回重要度不低于阈值的记忆，避免无关信息干扰；
- 返回结果包含 Id、类型、重要度、内容和关键词。

**章节来源**   
- [AIAgentMemoryService.cs:332-437](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L332-L437)

### 自动召回 BuildAutoRecallContextAsync

自动召回用于在模型回复前注入高相关用户记忆，但门槛更严格：

```mermaid
flowchart TD
Start(["进入 BuildAutoRecallContextAsync"]) --> CheckAvailable["检查 Qdrant 是否可用"]
CheckAvailable --> Compact["压缩查询：去除空白、标点、控制字符"]
Compact --> ShouldRecall{"是否值得召回"}
ShouldRecall --> |否| ReturnEmpty["返回空字符串"]
ShouldRecall --> |是| SearchHits["按相似度阈值检索命中"]
SearchHits --> TouchHits["累加 HitCount 与 LastHitTime"]
TouchHits --> Format["格式化为系统提示词片段"]
Format --> ReturnContext["返回自动召回上下文"]
```

**图表来源**   
- [AIAgentMemoryService.cs:448-483](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L448-L483)
- [AIAgentMemoryService.cs:491-551](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L491-L551)
- [AIAgentMemoryService.cs:557-589](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L557-L589)

关键行为：

- 纯寒暄、确认类输入直接跳过；
- 短查询需命中触发词或含英文、数字词才放行；
- 命中后使用原子更新累加命中次数；
- 任何异常都降级为空字符串，不影响主流程。

**章节来源**   
- [AIAgentMemoryService.cs:448-589](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L448-L589)

### 更新与删除 UpdateMemoryAsync、DeleteMemoryAsync

更新与删除都遵循“归属校验 + 独立作用域 + 向量同步”的模式：

- 更新时只修改 DTO 白名单字段；
- 删除时标记软删除并记录删除时间；
- 两者都会尝试同步删除或更新 Qdrant 向量；
- 向量失败静默降级，数据库主流程不受影响。

**章节来源**   
- [AIAgentMemoryService.cs:594-697](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L594-L697)

### 管理端新增编辑 AddEdit

管理端新增编辑使用 DTO 白名单映射，服务端强制维护归属字段：

- 新增时归属取当前登录用户；
- 编辑时保留原 UserId、TenantId、AIAppsId；
- 命中次数与最近召回时间由自动召回维护，编辑不覆盖；
- 新增或编辑成功后尝试同步向量。

**章节来源**   
- [AIAgentMemoryService.cs:795-870](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L795-L870)

### 管理端删除 Delete

管理端删除执行软删除并同步删除向量：

- 使用 CurrentUser 做归属校验；
- 查不到记录抛友好异常；
- 删除后尝试删除 Qdrant 向量；
- 向量失败不影响数据库删除结果。

**章节来源**   
- [AIAgentMemoryService.cs:872-900](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L872-L900)

### 过期清理 CleanupExpiredMemoriesAsync

过期清理由定时任务驱动，按批次处理：

```mermaid
flowchart TD
Start(["CleanupExpiredMemoriesAsync"]) --> QueryExpired["查询未删除且已过期记忆"]
QueryExpired --> HasExpired{"是否存在过期记忆"}
HasExpired --> |否| End(["结束"])
HasExpired --> |是| MarkSoft["标记 IsDelete 与 DeleteTime"]
MarkSoft --> SaveBatch["批量保存"]
SaveBatch --> DeleteVectors["逐个删除 Qdrant 向量"]
DeleteVectors --> End
```

**图表来源**   
- [AIAgentMemoryService.cs:909-935](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L909-L935)

关键行为：

- 每次最多处理固定批次；
- 按过期时间升序处理；
- 清理过程幂等；
- 向量删除失败静默降级。

**章节来源**   
- [AIAgentMemoryService.cs:909-935](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L909-L935)

## 依赖关系分析

记忆管理模块的依赖关系如下：

```mermaid
classDiagram
class AIAgentMemoriesController {
+GetPageData(par)
+AddEdit(par)
+Delete(Id)
+GetCountsByAIApps()
}
class AIAgentMemoryService {
+GetPageData(par)
+GetCountGroupByAIApps()
+SaveMemoryAsync(content, keywords, memoryType, importance, expireTime)
+SearchMemoryAsync(keyword, memoryType)
+BuildAutoRecallContextAsync(query)
+UpdateMemoryAsync(id, content, keywords, importance)
+DeleteMemoryAsync(id)
+AddEdit(data)
+Delete(id)
+CleanupExpiredMemoriesAsync()
}
class TAIAgentMemory {
+long UserId
+long TenantId
+long AIAppsId
+long AIChatsId
+string MemoryType
+string Keywords
+string Content
+int Importance
+DateTime? ExpireTime
+int HitCount
+DateTime? LastHitTime
}
class IAIQdrantAgentMemoryService {
+bool IsAvailable
+UpsertMemoryVectorAsync(memory)
+SearchMemoryVectorAsync(keyword, userId, tenantId, aiAppsId, memoryType)
+SearchMemoryVectorHitsAsync(keyword, userId, tenantId, aiAppsId, topN, minScore)
+DeleteMemoryVectorAsync(memoryId, tenantId, aiAppsId, userId)
}
class AIMemoryModuleConfigTasks {
+ConfigTasks(recurringJobManager)
}
AIAgentMemoriesController --> AIAgentMemoryService : "调用"
AIAgentMemoryService --> TAIAgentMemory : "读写"
AIAgentMemoryService --> IAIQdrantAgentMemoryService : "可选依赖"
AIMemoryModuleConfigTasks --> AIAgentMemoryService : "定时调用"
```

**图表来源**   
- [AIAgentMemoriesController.cs:23-85](file://Kevin/ Kevin.Web.Basics/Controllers/AI/AIAgentMemoriesController.cs#L23-L85)
- [AIAgentMemoryService.cs:24-33](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L24-L33)
- [TAIAgentMemory.cs:20-83](file://Kevin/Domain/Entities/AI/TAIAgentMemory.cs#L20-L83)
- [IAIQdrantAgentMemoryService.cs:24-69](file://Kevin/Domain/Interfaces/IServices/AI/IAIQdrantAgentMemoryService.cs#L24-L69)
- [AIMemoryModuleConfigTasks.cs:10-26](file://Kevin/Application/TaskModuleConfigs/AIMemoryModuleConfigTasks.cs#L10-L26)

依赖特点：

- 控制器与服务解耦，仅暴露必要 HTTP 接口；
- 服务依赖数据访问接口和可选向量接口；
- 向量接口为可选依赖，未注册时自动降级；
- 定时任务通过服务接口调用清理逻辑，不直接操作数据。

## 性能与可用性特征

### 检索性能

- 列表查询先排序再分页，保证跳页顺序稳定；
- 关键词检索使用 OR 条件匹配关键词或内容；
- 自动召回限制最大命中条数和相似度阈值，避免噪声；
- 命中次数更新使用原子自增，减少并发冲突。

### 降级策略

- Qdrant 不可用或搜索无结果时，自动降级到数据库关键词检索；
- 向量同步失败静默降级，不阻断数据库主流程；
- 自动召回异常降级为空字符串，不影响模型回复。

### 过期清理

- 按批次处理，避免一次性加载大量过期记录；
- 清理过程幂等，可重复执行；
- 向量删除失败不影响数据库软删除结果。

[本节为通用性能讨论，不直接分析具体代码行]

## 故障排查指南

### 无法获取当前登录用户

管理端接口和服务层多处要求当前用户存在。若 `CurrentUser` 为空或用户 ID 无效，会抛出友好异常。常见原因：

- 请求未携带有效登录态；
- 权限中间件未正确解析用户；
- 管理端入口被绕过认证。

**章节来源**   
- [AIAgentMemoryService.cs:133-138](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L133-L138)
- [AIAgentMemoryService.cs:170-175](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L170-L175)
- [AIAgentMemoryService.cs:877-880](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L877-L880)

### 保存记忆失败

保存失败可能来自：

- 内容为空或过长；
- `memoryType` 非法；
- `importance` 超出 0~10；
- `keywords` 为空或过长；
- `task` 类型未传过期时间；
- 过期时间格式错误或已过期；
- 内容高度相似，应改用更新；
- 数据库写入异常。

**章节来源**   
- [AIAgentMemoryService.cs:190-308](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L190-L308)

### 搜索记忆返回未找到

搜索返回未找到可能因为：

- Qdrant 不可用或未配置；
- 关键词无法匹配现有记忆；
- 记忆已被软删除或已过期；
- 无精确匹配时仅返回重要度不低于阈值的记忆。

**章节来源**   
- [AIAgentMemoryService.cs:332-437](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L332-L437)

### 自动召回未生效

自动召回受多重门槛限制：

- Qdrant 不可用；
- 查询有效字符过短；
- 输入属于寒暄或确认类；
- 短查询未命中触发词或不含英文、数字词；
- 相似度低于阈值；
- 命中计数更新异常。

**章节来源**   
- [AIAgentMemoryService.cs:448-589](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L448-L589)

### 定时任务未清理过期记忆

检查项：

- Hangfire 是否启动；
- 任务是否注册；
- 时区配置是否正确；
- 数据库中是否存在 `ExpireTime` 不为空且小于当前时间的记录；
- 清理过程中是否因异常提前退出。

**章节来源**   
- [AIMemoryModuleConfigTasks.cs:15-26](file://Kevin/Application/TaskModuleConfigs/AIMemoryModuleConfigTasks.cs#L15-L26)
- [AIAgentMemoryService.cs:909-935](file://Kevin/Application/Services/AI/Tools/AIAgentMemoryService.cs#L909-L935)

## 结论

AI智能体记忆管理以 `TAIAgentMemory` 为核心实体，通过 `AIAgentMemoryService` 统一封装保存、搜索、更新、删除、自动召回和过期清理逻辑。系统在可用性方面采用“数据库优先、向量辅助”的设计，确保 Qdrant 不可用时仍可正常读写；在安全性方面通过用户、租户、智能体三维归属校验防止越权；在可维护性方面通过 DTO 白名单、独立作用域、幂等清理和降级日志降低线上风险。

对于使用者而言：

- 若需要语义检索，请确保 Qdrant 可用；
- 若只需基础检索，数据库关键词模式仍可用；
- 短期记忆务必传入合理过期时间；
- 管理端操作需保持登录态；
- 出现异常时优先查看用户归属、参数校验、向量可用性和定时任务状态。