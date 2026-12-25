using Common.Json;
using Kevin.SignalR.Models;
using Kevin.SignalR.Service;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
namespace Kevin.SignalR
{
    public static class ServiceCollectionExtensions
    {
        public static void AddKevinSignalRRedis(this IServiceCollection services, Action<SignalrRdisSetting> action)
        {
            try
            {
                services.Configure(action);
                var signalrSetting = new SignalrRdisSetting();
                action.Invoke(signalrSetting);
                services.AddSignalR(options =>
                {
                    //客户端发保持连接请求到服务端最长间隔，默认30秒，改成4分钟，网页需跟着设置connection.keepAliveIntervalInMilliseconds = 12e4;即2分钟
                    options.ClientTimeoutInterval = TimeSpan.FromMinutes(4);
                    //服务端发保持连接请求到客户端间隔，默认15秒，改成2分钟，网页需跟着设置connection.serverTimeoutInMilliseconds = 24e4;即4分钟
                    options.KeepAliveInterval = TimeSpan.FromMinutes(2);
                }).AddJsonProtocol(options =>
                {
                    // SignalR 协议层统一把 long 序列化为字符串，避免雪花 Id 到浏览器精度丢失
                    options.PayloadSerializerOptions.Converters.Add(new LongConverter());
                }).AddStackExchangeRedis(op =>
                {
                    op.Configuration.ConfigurationChannel = signalrSetting.configurationChannel;
                    op.Configuration.DefaultDatabase = signalrSetting.defaultDatabase;
                    op.Configuration.AbortOnConnectFail = false;
                    op.Configuration.Password = signalrSetting.password;
                    op.Configuration.EndPoints.Add(signalrSetting.hostname, int.Parse(signalrSetting.port));
                    op.Configuration.ConnectRetry = 3;
                    op.Configuration.SyncTimeout = 3000;
                });
                services.TryAddScoped<ISignalRMsgService, SignalRMsgService>();
            }
            catch (Exception ex)
            {

                throw new ArgumentException("SignalR-Redis注入失败，请检查你的SignalrRdisSetting配置是否正确", ex);
            }
        }
    }
}
