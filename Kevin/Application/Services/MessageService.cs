using kevin.Domain.Share.Dtos.Msg;
using kevin.Domain.Share.Enums;
using Kevin.SignalR.Service;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace kevin.Application.Services
{
    public class MessageService : BaseService, IMessageService
    {
        public IMessageRp messageRp { get; set; }

        public IMessageReadRp messageReadRp { get; set; }

        public IUserRp userRp { get; set; }

        public IFileService fileService { get; set; }

        public ISignalRMsgService signalRMsgService { get; set; }
        public MessageService(IHttpContextAccessor _httpContextAccessor, IMessageRp _messageRp, IMessageReadRp messageReadRp, IFileService fileService, IUserRp _userRp, ISignalRMsgService signalRMsgService) : base(_httpContextAccessor)
        {
            messageRp = _messageRp;
            this.messageReadRp = messageReadRp;
            this.fileService = fileService;
            userRp = _userRp;
            this.signalRMsgService = signalRMsgService;
        }
        /// <summary>
        /// 获取我的未读消息数量
        /// </summary>
        /// <returns></returns>
        public async Task<int> GetMyNoReadCount(MessageType messageType = MessageType.All)
        {
            var data = messageRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            data = data = data.Where(t => t.SendUserId == CurrentUser.UserId.ToString()
            || t.RecipientUserId == CurrentUser.UserId.ToString()
            || t.SysMsgType == MessageType.System
             || t.SysMsgType == MessageType.Announcement
            );
            if (messageType != MessageType.All)
            {
                data = data.Where(t => t.SysMsgType == messageType);
            }
            var toData = await data.AsNoTracking().ToListAsync();
            if (toData.Count > 0)
            {
                var readData = messageReadRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId
                                             && t.CreateUserId == CurrentUser.UserId).ToList();
                toData = toData.Where(t => !readData.Any(x => x.MessageId == t.Id)).ToList();
            }
            return toData.Count();
        }

        public async Task<dtoPageData<MessageDto>> GetPageData(dtoPagePar<MsgGetPageDataParDto> par)
        {
            var dataPage = new dtoPageData<MessageDto>();
            int skip = par.GetSkip();
            var data = messageRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId);
            if (!string.IsNullOrEmpty(par.searchKey))
            {
                data = data.Where(t => (t.Title ?? "").Contains(par.searchKey) || (t.MessageContent ?? "").Contains(par.searchKey));
            }
            if (par.Parameter != default)
            {
                if (!string.IsNullOrEmpty(par.Parameter.AssociatedId))
                {
                    data = data.Where(t => t.AssociatedId == par.Parameter.AssociatedId);
                }
                if (!string.IsNullOrEmpty(par.Parameter.UserId))
                {
                    data = data.Where(t => (t.SendUserId == par.Parameter.UserId || t.RecipientUserId == par.Parameter.UserId));
                }
                if (par.Parameter.SysMsgType != MessageType.All)
                {
                    data = data.Where(t => t.SysMsgType == par.Parameter.SysMsgType);
                }
            }
            if (par.StartTime != null)
            {
                var start = par.StartTime.Value;
                data = data.Where(t => t.CreateTime >= start);
            }
            if (par.EndTime != null)
            {
                var end = par.EndTime.Value;
                var endExclusive = end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(1) : end.AddTicks(1);
                data = data.Where(t => t.CreateTime < endExclusive);
            }
            if (par is dtoMessageQuery query && !string.IsNullOrWhiteSpace(query.CreateUser))
            {
                var createUser = query.CreateUser;
                data = data.Where(t => t.CreateUser != null && (t.CreateUser.Name ?? "").Contains(createUser));
            }

            dataPage.total = await data.CountAsync();
            var dbdata = await data.OrderByDescending(x => x.CreateTime).Skip(skip).Take(par.pageSize).Include(t => t.CreateUser).ToListAsync();
            dataPage.data = dbdata.MapToList<TMessage, MessageDto>();
            var ids = dataPage.data.Select(m => m.Id).ToList();
            if (dataPage.total > 0)
            {
                var readData = messageReadRp.Query().Where(t => t.IsDelete == false && t.TenantId == CurrentUser.TenantId
                                              && t.CreateUserId == CurrentUser.UserId && ids.Contains(t.MessageId)).ToList();

                var files = await fileService.GetFileDtos(ids.Select(t => t.ToString()).ToList(), "t_message");
                dataPage.data.ForEach(t =>
                {
                    t.IsRead = readData.Any(x => x.MessageId == t.Id);
                    t.Files = files.Where(f => f.TableId == t.Id.ToString()).ToList();
                    t.CreateUser = dbdata.FirstOrDefault(d => d.Id == t.Id)?.CreateUser?.Name;
                });
            }
            return dataPage;
        }

        public async Task<bool> Read(long id)
        {
            var addread = new TMessageRead();
            addread.MessageId = id;
            addread.CreateUserId = CurrentUser.UserId;
            addread.CreateTime = DateTime.Now;
            addread.IsDelete = false;
            addread.TenantId = CurrentUser.TenantId;
            messageReadRp.Add(addread);
            await messageReadRp.SaveChangesAsync();
            return true;
        }

        public async Task<bool> AddEdit(MessageDto message)
        {
            var isAdd = message.Id == default;
            if (!isAdd)
            {
                var msg = messageRp.Query().Where(t => t.IsDelete == false && t.Id == message.Id).FirstOrDefault();
                if (msg == default)
                {
                    isAdd = true;
                }
            }
            TMessage add = default;
            if (isAdd)
            {
                add = message.MapTo<TMessage>();
                add.Id = message.Id == default ? SnowflakeIdService.GetNextId() : message.Id;
                add.IsDelete = false;
                add.CreateTime = DateTime.Now;
                add.CreateUserId = CurrentUser.UserId;
                add.TenantId = CurrentUser.TenantId;
                messageRp.Add(add);
            }
            else
            {
                var msg = messageRp.Query().Where(t => t.IsDelete == false && t.Id == message.Id).FirstOrDefault();
                if (msg != default)
                {
                    msg.UpdateTime = DateTime.Now;
                    msg.UpdateUserId = CurrentUser.UserId;
                    msg.Title = message.Title;
                    msg.MessageContent = message.MessageContent;
                    msg.SendUserId = message.SendUserId;
                    msg.SendUserName = message.SendUserName;
                    msg.RecipientUserId = message.RecipientUserId;
                    msg.RecipientUserName = message.RecipientUserName;
                    msg.AssociatedId = message.AssociatedId;
                    msg.AssociatedTable = message.AssociatedTable;
                    msg.TenantId = CurrentUser.TenantId;
                }
                else
                {
                    throw new UserFriendlyException("数据不存在或已删除");
                }

            }
            await messageRp.SaveChangesAsync();

            // 新增消息落库后按类型推送通知（编辑不重复推送）
            if (isAdd)
            {
                message.Id = add.Id;
                message.CreateTime = add.CreateTime;
                message.CreateUserId = add.CreateUserId;
                await NotifyNewMessageAsync(message);
            }

            return true;
        }

        public async Task<bool> AddAIMessage(MessageDto message)
        {
            var add = message.MapTo<TMessage>();
            add.Id = message.Id == default ? SnowflakeIdService.GetNextId() : message.Id;
            add.IsDelete = false;
            add.CreateTime = DateTime.Now;
            add.CreateUserId = message.SendUserId.ToTryInt64();
            add.TenantId = userRp.FirstOrDefault(u => u.Id == message.SendUserId.ToTryInt64()).TenantId;
            messageRp.Add(add);
            await messageRp.SaveChangesAsync();

            // AI 消息落库后一对一推送给接收人
            message.Id = add.Id;
            message.CreateTime = add.CreateTime;
            message.CreateUserId = add.CreateUserId;
            await NotifyNewMessageAsync(message);

            return true;
        }

        /// <summary>
        /// 按消息类型推送 SignalR 通知：AI/私人私信/系统私信一对一推给接收人，系统消息/公司公告推给所有在线连接。
        /// 分组只覆盖在线连接，离线用户上线后自行通过未读数量与列表接口拉取。
        /// </summary>
        private async Task NotifyNewMessageAsync(MessageDto message)
        {
            var json = JsonSerializer.Serialize(message, NotifyJsonOptions);
            if (message.SysMsgType == MessageType.System || message.SysMsgType == MessageType.Announcement)
            {
                await signalRMsgService.SendPublicMsg("msgNotify", json);
                return;
            }
            var target = string.IsNullOrEmpty(message.RecipientUserId) ? message.SendUserId : message.RecipientUserId;
            await signalRMsgService.SendIdentityIdMsg("msgNotify", target, json);
        }

        /// <summary>
        /// 推送载荷序列化选项：与全局 JSON 约定一致（驼峰、long 转字符串）
        /// </summary>
        private static readonly JsonSerializerOptions NotifyJsonOptions = CreateNotifyJsonOptions();

        private static JsonSerializerOptions CreateNotifyJsonOptions()
        {
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            };
            options.Converters.Add(new Common.Json.DateTimeConverter());
            options.Converters.Add(new Common.Json.DateTimeNullConverter());
            options.Converters.Add(new Common.Json.LongConverter());
            return options;
        }

        public async Task<bool> Delete(long id)
        {
            var like = await messageRp.Query().Where(t => t.IsDelete == false && t.Id == id).FirstOrDefaultAsync();

            if (like != null)
            {
                like.IsDelete = true;
                like.DeleteTime = DateTime.Now;
                messageRp.SaveChangesWithSaveLog();
            }
            else
            {
                throw new UserFriendlyException("数据不存在或已删除");
            }
            return true;
        }
    }
}
