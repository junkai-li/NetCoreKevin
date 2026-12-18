---
kind: error_handling
name: 全局异常处理与统一响应包装（GlobalError + ResultFilter + ApiResponseHandler）
category: error_handling
scope:
    - '**'
source_files:
    - Kevin/kevin.Module/Kevin.Common/App/Exceptions/UserFriendlyException.cs
    - Kevin/kevin.Share/FieldValidationException.cs
    - Kevin/kevin.Module/Kevin.Common/App/Global/GlobalError.cs
    - Kevin/kevin.Web.Basics/Filters/ResultFilter.cs
    - Kevin/kevin.Web.Basics/Filters/SkipResultFilterAttribute.cs
    - Kevin/Domain/Auth/ApiResponseHandler.cs
    - App/WebApi/Program.cs
    - Kevin/kevin.Web.Basics/Extensions/ServiceConfiguration.cs
---

## 1. 整体方案

该 .NET 10 项目采用「自定义异常类型 + ASP.NET Core 全局异常管道 + MVC 结果过滤器」三层组合的方式统一处理错误：

- **业务/校验异常**：`UserFriendlyException`、`FieldValidationException`，由 Application / DTO 层抛出。
- **全局异常捕获**：`Program.cs` 中通过 `app.UseExceptionHandler(...)` 注册 `GlobalError.ErrorEvent`，在开发环境使用 `UseDeveloperExceptionPage`。
- **返回体统一包装**：`ResultFilter`（实现 `IResultFilter`）作为全局 MVC 过滤器，把控制器返回值统一封装为 `{ code, IsSuccess, msg, errMsg, data }` 结构；认证失败由 `ApiResponseHandler` 单独处理。

## 2. 关键文件与位置

| 角色 | 文件 | 说明 |
| --- | --- | --- |
| 用户友好异常 | `Kevin/kevin.Module/Kevin.Common/App/Exceptions/UserFriendlyException.cs` | 表示可展示给用户的业务异常，支持 message / innerException / params 三种构造 |
| 字段校验异常 | `Kevin/kevin.Share/FieldValidationException.cs` | 参数校验失败时抛出，同样实现 `ISerializable` 并暴露 `InnerException` |
| 全局异常处理器 | `Kevin/kevin.Module/Kevin.Common/App/Global/GlobalError.cs` | 读取 `IExceptionHandlerFeature.Error`，记录日志并按异常类型区分 400/500 响应 |
| 全局结果过滤器 | `Kevin/kevin.Web.Basics/Filters/ResultFilter.cs` | 统一包装成功/400/401/500 的 JSON 返回体，支持 `SkipResultFilterAttribute` 跳过 |
| 跳过标记 | `Kevin/kevin.Web.Basics/Filters/SkipResultFilterAttribute.cs` | 标注在 Controller/Action 上以绕过 `ResultFilter` 包装 |
| 认证挑战处理 | `Kevin/Domain/Auth/ApiResponseHandler.cs` | 重写 `HandleChallengeAsync` / `HandleForbiddenAsync`，返回 401/403 的统一 JSON |
| 管道注册 | `App/WebApi/Program.cs` | 调用 `UseExceptionHandler` 注入 `GlobalError.ErrorEvent`，并在 `AddControllers` 后注册 `ResultFilter` |
| 过滤器注册 | `Kevin/kevin.Web.Basics/Extensions/ServiceConfiguration.cs` | `config.Filters.Add(new ResultFilter())` |

## 3. 架构与约定

### 3.1 异常分类与语义

- `UserFriendlyException`：业务规则不满足（如“数据不存在或已删除”“智能体名称已存在”），由 Service 层抛出。`GlobalError` 将其映射为 HTTP 400 + `IsSuccess=false` + `errMsg=Message`。
- `FieldValidationException`：DTO 属性级校验失败（如“记忆内容最长 4000 字符”“重要程度必须在 0-10 之间”），同样映射为 400。
- 其他未识别异常：走 `else` 分支，HTTP 500 + `errMsg="Global internal exception of the system"`，同时把请求 path、参数、Authorization 头、原始 exception 序列化到日志内容中。

### 3.2 全局异常管道

`Program.cs` 中：

```csharp
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler(builder => builder.Run(async context => await GlobalError.ErrorEvent(context)));
}
```

即：**开发环境**直接输出开发者异常页；**非开发环境**统一进入 `GlobalError.ErrorEvent`。

### 3.3 返回体统一包装

`ResultFilter.OnResultExecuting` 中按 `Response.StatusCode` 分派：

- `400` → `{ code:400, IsSuccess:false, msg:"errmsg", errMsg: HttpContext.Items["errMsg"] }`
- `401` → `{ code:401, IsSuccess:false, msg:"errmsg", errMsg:"未授权" }`
- `500` → `{ code:500, IsSuccess:false, msg:"errmsg", errMsg:"系统内部异常" }`
- 其他 → `{ code:200, msg:"success", IsSuccess:true, data: ... }`

同时 `resultFormatting` 递归遍历返回值对象，把 `string` 类型的 null 替换为 `""`、`List<T>` 类型的 null 替换为空集合，最大递归深度限制为 `MaxRecursionDepth = 128`，避免深层嵌套导致性能问题或栈溢出。

### 3.4 跳过机制

`ResultFilter` 会检查 Action/Controller 是否被 `[SkipResultFilter]` 标记（例如 `OpenAICompatibleController`、`AIChatHistorysController` 等流式接口），若命中则直接 return，不做任何包装。

### 3.5 认证相关错误

`ApiResponseHandler` 继承 `AuthenticationHandler<AuthenticationSchemeOptions>`，重写：

- `HandleAuthenticateAsync` → 抛 `NotImplementedException`（仅用于占位）
- `HandleChallengeAsync` → 写 `application/json`，状态码 401，`errMsg="很抱歉，您无权访问该接口，请确保已经登录!"`
- `HandleForbiddenAsync` → 状态码 403，`errMsg="很抱歉，您的访问权限等级不够，联系管理员!"`

## 4. 约定与约束

1. **业务异常必须抛出 `UserFriendlyException` 或 `FieldValidationException`**，而非裸 `throw new Exception(...)`，这样才能被 `GlobalError` 识别为 400 友好错误。代码中大量 Service/DTO 遵循此约定（如 `AIAppsService`、`AIAgentMemoryDto`、`dtoUser` 等）。
2. **所有 HTTP 响应最终经 `ResultFilter` 包装**，除非显式标注 `[SkipResultFilter]`。因此新增控制器默认返回 `{ code, IsSuccess, msg, errMsg, data }` 结构。
3. **认证失败不走 `ResultFilter` 的 401 分支**，而是由 `ApiResponseHandler` 直接写入响应体，其结构与 `ResultFilter` 的 401 分支保持一致（`code/msg/errMsg` 三字段）。
4. **全局异常日志**：`GlobalError.ErrorEvent` 始终调用 `Kevin.log4Net.LogHelper<Exception>.logger.Error(error.Message ?? "", error)`，保证未预期异常有堆栈落盘。
5. **敏感信息截断**：当请求参数 JSON 超过 102400 字节时，`GlobalError` 只截取前 102400 字节再写入日志，避免超大 payload 撑大日志。
6. **`UserFriendlyException` / `FieldValidationException` 均实现 `ISerializable` 并覆盖 `new InnerException`**，以便跨进程/序列化场景传递内层异常。
7. **`Program.Main` 外层 try/catch**：启动阶段异常会被 log4net 记录后重新抛出，保证容器启动失败可见。

## 5. 观察到的不足（描述性）

- `GlobalError.ErrorEvent` 中 `else` 分支构造了 `content` 变量但并未真正写入响应体（`context.Response.WriteAsync(ret.ToJson(), Encoding.UTF8)` 仍写的是 `ret`），因此非友好异常的详细诊断信息不会随 HTTP 响应返回客户端。
- `ResultFilter` 对 400 分支从 `HttpContext.Items["errMsg"]` 取值，而 `FieldValidationException` 的抛出点并不设置该 Item，实际 400 消息可能取不到值。
- `UserFriendlyException` 与 `FieldValidationException` 定义分散在两个不同命名空间（`Web.Global.Exceptions` 与 `kevin.Domain.Share`），且两者构造函数签名几乎一致，存在重复定义的可能。
- `ApiResponseHandler.HandleAuthenticateAsync` 直接抛 `NotImplementedException`，属于占位实现，后续接入 JWT 时需替换。