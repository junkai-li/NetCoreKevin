using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using Web.Global.User;

namespace Kevin.SignalR
{
    public class MySignalRHub : Hub
    {
        public IServiceProvider serviceProvider { get; set; }

        public ICurrentUser _currentUser { get; set; }

        public string identityId { get; set; } = "";


        public IHttpContextAccessor _httpContextAccessor { get; set; }

        public MySignalRHub(IHttpContextAccessor httpContextAccessor, IServiceProvider serviceProvider)
        {
            if (serviceProvider != default)
            {
                var currentUser = serviceProvider.GetService<ICurrentUser>();
                if (currentUser != default)
                {
                    _currentUser = currentUser;
                }
            }
            if (httpContextAccessor != default)
            {
                _httpContextAccessor = httpContextAccessor;
            }
        }

        private string GetIdentityId()
        {
            // Hub 激活用的是独立 scope（没有 HTTP 请求上下文），IHttpContextAccessor.HttpContext 为 null，
            // 身份必须从 SignalR 连接上下文 Context.User 读取（认证中间件在 negotiate / transport 请求时填充），
            // 否则拿到的一直是默认值 0，加入组 "0" 导致一对一推送永远收不到。
            // claim 名 "userid" 与 Kevin.Authentication.Jwt.Dto.JwtKeinClaimTypes.UserId 一致
            // （Kevin.SignalR 不引用认证模块，无法直接使用该常量）
            var userId = Context.User?.FindFirst("userid")?.Value;
            if (!string.IsNullOrEmpty(userId))
            {
                return userId;
            }
            // 兜底：显式传入的 IdentityId（请求头或 query string）
            var httpContext = Context.GetHttpContext();
            if (httpContext != null)
            {
                var identityIdHeader = httpContext.Request.Headers["IdentityId"].FirstOrDefault();
                if (!string.IsNullOrEmpty(identityIdHeader))
                {
                    return identityIdHeader ?? "";
                }
                var identityIdQuery = httpContext.Request.Query["IdentityId"].FirstOrDefault();
                if (!string.IsNullOrEmpty(identityIdQuery))
                {
                    return identityIdQuery ?? "";
                }
            }
            return "";
        }

        /// <summary>
        /// 链接
        /// </summary>
        /// <returns></returns> 
        public override async Task OnConnectedAsync()
        {
            identityId = GetIdentityId();
            if (string.IsNullOrEmpty(identityId))
            {
                // 未识别到用户身份：保持连接但不加入任何组，只能收到全员推送
                Console.WriteLine("未识别用户-链接MySignalRHub");
                await base.OnConnectedAsync();
                return;
            }
            // 连接注册交给 SignalR 分组：组名就是推送目标用的 identityId，
            // 由 Redis 背板维护归属并在连接失效时自动回收，不再自己往缓存里维护整张映射表
            await Groups.AddToGroupAsync(Context.ConnectionId, identityId);
            Console.WriteLine(identityId + "-链接MySignalRHub");
            await base.OnConnectedAsync();
        }
        /// <summary>
        /// 断开
        /// </summary>
        /// <param name="exception"></param>
        /// <returns></returns>
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            // 分组归属由 SignalR 自己回收（连接结束即退出所有组），这里不需要再做清理
            Console.WriteLine(identityId + "断开链接MySignalRHub");
            await base.OnDisconnectedAsync(exception);
        }
    }
}
