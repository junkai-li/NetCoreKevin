using kevin.Domain.Interfaces.IServices.AI;
using kevin.Domain.Share.Dtos.AI;
using Kevin.Web.Basics.Controllers.AI.OpenAI;
using Kevin.log4Net;
using Microsoft.Agents.AI.Hosting.OpenAI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Web.Filters;

namespace Kevin.Web.Basics.Extensions
{
    /// <summary>
    /// 官方 OpenAI 协议托管端点（Microsoft.Agents.AI.Hosting.OpenAI）的注册与映射：
    /// Chat Completions 协议由官方处理器负责（请求解析 + SSE 流式帧），
    /// 网关智能体按请求 model 动态解析目标智能体并复用网页端同款处理管线。
    /// </summary>
    public static class OpenAIHostingExtensions
    {
        /// <summary>model 字段在请求作用域的存放键（RunOptionsFactory 写入，网关智能体读取）</summary>
        public const string ModelItemsKey = "kevin_openai_model";

        /// <summary>tools 字段在请求作用域的存放键（RunOptionsFactory 写入，网关智能体读取为本轮工具白名单）</summary>
        public const string ToolNamesItemsKey = "kevin_openai_tool_names";

        /// <summary>tool_choice 字段在请求作用域的存放键（映射为管线本轮工具选择策略）</summary>
        public const string ToolModeItemsKey = "kevin_openai_tool_mode";

        /// <summary>tool_choice 映射结果（RunOptionsFactory 写入，网关智能体读取）</summary>
        public sealed class ToolModeSetting
        {
            public string Mode { get; init; } = "";
            public string? FunctionName { get; init; }
        }

        private static readonly JsonSerializerOptions ModelJsonOptions = new()
        {
            // 中文内容按原文下发，不转成 \uXXXX 转义
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public static IServiceCollection AddKevinOpenAIHosting(this IServiceCollection services)
        {
            // 官方协议 JSON 序列化器（CreateChatCompletion 等请求模型的反序列化）
            services.AddOpenAIChatCompletions();
            // 网关智能体：单例，按请求动态解析目标智能体
            services.AddSingleton<KevinOpenAIHostingAgent>();
            return services;
        }

        public static IEndpointRouteBuilder MapKevinOpenAIHosting(this IEndpointRouteBuilder endpoints)
        {
            var agent = endpoints.ServiceProvider.GetRequiredService<KevinOpenAIHostingAgent>();
            var httpContextAccessor = endpoints.ServiceProvider.GetRequiredService<IHttpContextAccessor>();

            // Chat Completions：路径与原自研端点一致，客户端无缝切换；官方处理器内置 SSE 流式支持
            endpoints.MapOpenAIChatCompletions(agent, "/api/v1/chat/completions", new OpenAIChatCompletionsMapOptions
            {
                // 官方默认拒绝请求里的 temperature/tools 等设置；这里把官方解析好的 tools/tool_choice
                // 存入请求作用域，由网关智能体按"智能体已配置工具 ∩ 客户端声明"白名单应用，其余参数智能体按自身配置执行
                RunOptionsFactory = info =>
                {
                    var http = httpContextAccessor.HttpContext;
                    http?.Items[ModelItemsKey] = info.Model;

                    if (info.Tools is { Count: > 0 })
                    {
                        http?.Items[ToolNamesItemsKey] = info.Tools.Select(t => t.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
                    }

                    if (info.ToolChoice is { } toolMode)
                    {
                        ToolModeSetting? setting = toolMode switch
                        {
                            NoneChatToolMode => new ToolModeSetting { Mode = "none" },
                            RequiredChatToolMode { RequiredFunctionName: { Length: > 0 } requiredName } => new ToolModeSetting { Mode = "function", FunctionName = requiredName },
                            RequiredChatToolMode => new ToolModeSetting { Mode = "required" },
                            // auto：沿用智能体默认策略，不传
                            _ => null,
                        };
                        if (setting != null)
                        {
                            http?.Items[ToolModeItemsKey] = setting;
                        }
                    }
                    return null;
                },
            });
            // 鉴权不在端点过滤器上挂：官方 MapOpenAIChatCompletions 返回的是 RouteGroupBuilder，
            // 事后 AddEndpointFilter 的约定不会回填到官方内部已注册的端点（实测从未执行），
            // chat/completions 的鉴权与请求体修复统一由 UseKevinOpenAIHostingMiddleware 中间件承担

            // 模型列表：把当前身份可用的智能体映射为 OpenAI 模型条目，客户端据此选择 model
            var modelsEndpoint = endpoints.MapGet("/api/v1/models", async (HttpContext http) =>
            {
                var aIAppsService = http.RequestServices.GetRequiredService<IAIAppsService>();
                var myApps = await aIAppsService.GetMyALLList();
                var list = new OpenAICompatibleModelList
                {
                    Data = myApps.Select(t => new OpenAICompatibleModelItem
                    {
                        // 模型 Id 默认即智能体名称，客户端原样回传以定位智能体；名称为空时退回智能体 Id
                        Id = string.IsNullOrWhiteSpace(t.Name) ? t.Id.ToString() : t.Name.Trim(),
                        Created = t.CreateTime == default ? 0 : new DateTimeOffset(t.CreateTime).ToUnixTimeSeconds(),
                        OwnedBy = "net_ai_web",
                    }).ToList(),
                };
                return Results.Json(list, ModelJsonOptions);
            });
            modelsEndpoint.AddEndpointFilter(OpenAIHostingApiKeyAuth.InvokeAsync);

            return endpoints;
        }

        /// <summary>
        /// 官方 Chat Completions 端点的前置中间件：API Key 鉴权 + 请求体修复。
        /// 中间件在 UseEndpoints 之前注册，先于端点路由执行；鉴权命中后换发内部 JWT 重写 Authorization 头
        /// </summary>
        public static IApplicationBuilder UseKevinOpenAIHostingMiddleware(this IApplicationBuilder app)
        {
            return app.Use(async (context, next) =>
            {
                if (!context.Request.Path.StartsWithSegments("/api/v1/chat/completions"))
                {
                    await next();
                    return;
                }

                // 鉴权：命中后重写 Authorization 头为内部 JWT，下游管线与网页端登录用户同路径
                var error = await OpenAIHostingApiKeyAuth.AuthenticateAsync(context, context.RequestAborted);
                if (error != null)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(new OpenAICompatibleErrorResponse
                    {
                        Error = new OpenAICompatibleErrorBody
                        {
                            Message = error,
                            Type = "invalid_request_error",
                            Code = "invalid_api_key",
                        }
                    });
                    return;
                }

                await FixRequestBodyAsync(context);
                await next();
            });
        }

        /// <summary>
        /// 修复请求体：官方包反序列化要求 messages 每条消息带合法 role，缺 role 直接抛 500；
        /// 第三方客户端（如 WorkBuddy）会发缺 role 的消息，这里统一补为 user 后替换请求流
        /// </summary>
        private static async Task FixRequestBodyAsync(HttpContext http)
        {
            try
            {
                http.Request.EnableBuffering();
                var body = http.Request.Body;
                body.Position = 0;
                string text;
                using (var reader = new StreamReader(body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true))
                {
                    text = await reader.ReadToEndAsync();
                }
                body.Position = 0;

                if (string.IsNullOrWhiteSpace(text)) return;

                JsonNode? root;
                try
                {
                    root = JsonNode.Parse(text);
                }
                catch
                {
                    // 非法 JSON：交给官方端点按正常流程报错
                    return;
                }

                if (root is not JsonObject rootObj || rootObj["messages"] is not JsonArray messages) return;

                // 记录每条消息的字段与 role 值，排查第三方客户端非标消息结构用（不记正文内容）
                var meta = new StringBuilder();
                foreach (var item in messages)
                {
                    if (item is not JsonObject msg)
                    {
                        meta.Append("[非对象消息];");
                        continue;
                    }
                    var keys = new StringBuilder();
                    foreach (var kv in msg)
                    {
                        if (keys.Length > 0) keys.Append(',');
                        keys.Append(kv.Key);
                    }
                    var roleText = msg.TryGetPropertyValue("role", out var roleNode) && roleNode != null
                        ? roleNode.ToJsonString()
                        : "<缺失>";
                    meta.Append('[').Append(keys).Append("] role=").Append(roleText);
                    // content 块摘要（图片消息排查用）：text 记长度，image_url 记 url 前缀与总长度
                    if (msg.TryGetPropertyValue("content", out var contentNode) && contentNode is JsonArray blocks)
                    {
                        meta.Append(" content[");
                        for (var b = 0; b < blocks.Count; b++)
                        {
                            if (b > 0) meta.Append('|');
                            if (blocks[b] is not JsonObject block)
                            {
                                meta.Append("非对象");
                                continue;
                            }
                            var typeText = block.TryGetPropertyValue("type", out var typeNode) && typeNode != null
                                ? typeNode.GetValue<string>()
                                : "?";
                            meta.Append(typeText);
                            if (typeText == "image_url" && block["image_url"] is JsonObject img
                                && img.TryGetPropertyValue("url", out var urlNode) && urlNode != null)
                            {
                                var urlText = urlNode.GetValue<string>() ?? "";
                                var prefix = urlText.Length > 40 ? urlText.Substring(0, 40) + "..." : urlText;
                                meta.Append("(url.len=").Append(urlText.Length).Append(",prefix=").Append(prefix).Append(')');
                            }
                            else if (typeText == "text" && block.TryGetPropertyValue("text", out var textNode) && textNode != null)
                            {
                                meta.Append("(len=").Append(textNode.GetValue<string>()?.Length ?? 0).Append(')');
                            }
                        }
                        meta.Append(']');
                    }
                    meta.Append(';');
                }
                LogHelper.logger.Info("OpenAI协议端点消息结构：" + meta);

                // 官方包判别器要求 role 是消息对象的第一个属性（实测 role 在后、缺失或为 null 均会抛
                // "must specify a type discriminator"），这里统一重建消息对象把 role 提到首位；缺失或 null 补为 user
                var changed = false;
                for (var i = 0; i < messages.Count; i++)
                {
                    if (messages[i] is not JsonObject msg) continue;
                    var hasRole = msg.TryGetPropertyValue("role", out var roleNode);
                    var roleIsValid = hasRole && roleNode != null && roleNode.GetValueKind() != JsonValueKind.Null;
                    if (roleIsValid)
                    {
                        string? firstKey = null;
                        foreach (var kv in msg)
                        {
                            firstKey = kv.Key;
                            break;
                        }
                        if (firstKey == "role") continue;
                    }
                    var reordered = new JsonObject();
                    reordered["role"] = roleIsValid ? roleNode!.DeepClone() : JsonValue.Create("user");
                    foreach (var kv in msg)
                    {
                        if (kv.Key == "role") continue;
                        reordered[kv.Key] = kv.Value?.DeepClone();
                    }
                    messages[i] = reordered;
                    changed = true;
                }

                if (!changed) return;

                var fixedText = root.ToJsonString();
                LogHelper.logger.Info("OpenAI协议端点请求体已修复（role 提到首位，缺失/null 补 user）");
                var fixedBody = new MemoryStream(Encoding.UTF8.GetBytes(fixedText));
                http.Request.Body = fixedBody;
                http.Request.ContentLength = fixedBody.Length;
            }
            catch (Exception ex)
            {
                LogHelper.logger.Warn("OpenAI协议端点请求体修复失败：" + ex.Message);
            }
        }
    }
}
