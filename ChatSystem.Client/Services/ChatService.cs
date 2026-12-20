using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ChatSystem.Client.Network;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Client.Services;

/// <summary>
/// Lop trung gian giua giao dien va TcpChatClient: goi yeu cau (ban be, tim kiem, lich su...)
/// va phat cac su kien tu Server (tin den, online/offline, da xem...) LEN UI THREAD.
/// Moi MainWindow tao 1 ChatService va Dispose khi dong.
/// </summary>
public sealed class ChatService : IDisposable
{
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(10);

    private readonly TcpChatClient _client;
    // TcpChatClient chi cho 1 yeu cau cung ma lenh dang cho -> xep hang cac yeu cau
    private readonly SemaphoreSlim _requestGate = new(1, 1);

    /// <summary>Gui / tai tep va anh.</summary>
    public FileTransferService Files { get; }

    public event Action<ChatMessageDto>? MessageReceived;
    public event Action<ChatStatusDto>? StatusChanged;
    public event Action<PresenceDto>? PresenceChanged;
    public event Action<FriendNotifyDto>? FriendNotified;
    public event Action<ChatTypingDto>? TypingReceived;
    public event Action<ChatRecallNotifyDto>? MessageRecalled;
    public event Action<ChatReactionDto>? ReactionChanged;
    public event Action<ChatMessageDto>? GroupMessageReceived;
    public event Action<GroupNotifyDto>? GroupNotified;
    public event Action<GroupTypingDto>? GroupTyping;
    public event Action<CallSignalDto>? CallSignalReceived;
    public event Action<ProfileChangedDto>? ProfileChanged;
    public event Action<string>? ForcedLogout;
    public event Action<string>? BroadcastReceived;
    public event Action<string>? ConnectionLost;

    public ChatService(TcpChatClient client)
    {
        _client = client;
        Files = new FileTransferService(client, this);
        _client.PacketReceived += OnPacket;
        _client.Disconnected += OnDisconnected;
    }

    public void Dispose()
    {
        _client.PacketReceived -= OnPacket;
        _client.Disconnected -= OnDisconnected;
    }

    // ---------------------------------------------------------------- REQUESTS
    public Task<FriendListResponse> GetFriendsAsync()
        => RequestAsync<FriendListResponse>(CommandCodes.Friend_List, new { });

    public Task<FriendSearchResponse> SearchUsersAsync(string keyword)
        => RequestAsync<FriendSearchResponse>(CommandCodes.Friend_Search,
            new FriendSearchRequest { Keyword = keyword });

    public Task<SimpleResponse> SendFriendRequestAsync(int targetUserId)
        => RequestAsync<SimpleResponse>(CommandCodes.Friend_Request,
            new FriendRequestRequest { TargetUserId = targetUserId });

    public Task<SimpleResponse> RespondFriendRequestAsync(int fromUserId, bool accept)
        => RequestAsync<SimpleResponse>(CommandCodes.Friend_Respond,
            new FriendRespondRequest { FromUserId = fromUserId, Accept = accept });

    public Task<ChatHistoryResponse> GetHistoryAsync(int peerUserId, long? beforeMessageId = null, int limit = 50)
        => RequestAsync<ChatHistoryResponse>(CommandCodes.Chat_History,
            new ChatHistoryRequest { PeerUserId = peerUserId, BeforeMessageId = beforeMessageId, Limit = limit });

    public Task<ChatHistoryResponse> SearchMessagesAsync(int peerUserId, string keyword, int limit = 50)
        => RequestAsync<ChatHistoryResponse>(CommandCodes.Chat_SearchMessages,
            new MessageSearchRequest { PeerUserId = peerUserId, Keyword = keyword, Limit = limit });

    public Task<ChatHistoryResponse> SearchGroupMessagesAsync(int groupId, string keyword, int limit = 50)
        => RequestAsync<ChatHistoryResponse>(CommandCodes.Group_SearchMessages,
            new MessageSearchRequest { GroupId = groupId, Keyword = keyword, Limit = limit });

    public Task<MessageForwardResponse> ForwardMessageAsync(long messageId, int toUserId, int groupId)
        => RequestAsync<MessageForwardResponse>(CommandCodes.Chat_ForwardMessage,
            new MessageForwardRequest { MessageId = messageId, ToUserId = toUserId, GroupId = groupId });

    // group = true: tin trong nhom chat (dung bo lenh Group_*)
    public Task<SimpleResponse> RecallMessageAsync(long messageId, bool group = false)
        => RequestAsync<SimpleResponse>(group ? CommandCodes.Group_Recall : CommandCodes.Chat_RecallMessage,
            new ChatRecallRequest { MessageId = messageId });

    public Task<SimpleResponse> DeleteMessageForMeAsync(long messageId, bool group = false)
        => RequestAsync<SimpleResponse>(group ? CommandCodes.Group_Delete : CommandCodes.Chat_DeleteMessage,
            new ChatDeleteRequest { MessageId = messageId });

    /// <summary>type 1..6 de tha / doi cam xuc, 0 de go. Tra ve danh sach cam xuc day du cua tin.</summary>
    public Task<ChatReactionDto> ReactAsync(long messageId, int type, bool group = false)
        => RequestAsync<ChatReactionDto>(group ? CommandCodes.Group_React : CommandCodes.Chat_Reaction,
            new ChatReactRequest { MessageId = messageId, Type = type });

    // ------------------------------------------------------------------ NHOM
    public Task<GroupResponse> CreateGroupAsync(string name, System.Collections.Generic.IEnumerable<int> memberIds)
        => RequestAsync<GroupResponse>(CommandCodes.Group_Create,
            new GroupCreateRequest { Name = name, MemberIds = System.Linq.Enumerable.ToList(memberIds) });

    public Task<GroupListResponse> GetGroupsAsync()
        => RequestAsync<GroupListResponse>(CommandCodes.Group_List, new { });

    public Task<ChatHistoryResponse> GetGroupHistoryAsync(int groupId, long? beforeMessageId = null, int limit = 50)
        => RequestAsync<ChatHistoryResponse>(CommandCodes.Group_History,
            new GroupHistoryRequest { GroupId = groupId, BeforeMessageId = beforeMessageId, Limit = limit });

    public Task<GroupMembersResponse> GetGroupMembersAsync(int groupId)
        => RequestAsync<GroupMembersResponse>(CommandCodes.Group_Members, new GroupIdRequest { GroupId = groupId });

    public Task<GroupResponse> LeaveGroupAsync(int groupId)
        => RequestAsync<GroupResponse>(CommandCodes.Group_Leave, new GroupIdRequest { GroupId = groupId });

    public Task<GroupResponse> AddGroupMembersAsync(int groupId, System.Collections.Generic.IEnumerable<int> memberIds)
        => RequestAsync<GroupResponse>(CommandCodes.Group_AddMembers,
            new GroupAddMembersRequest { GroupId = groupId, MemberIds = System.Linq.Enumerable.ToList(memberIds) });

    public Task<SimpleResponse> RemoveGroupMemberAsync(int groupId, int userId)
        => RequestAsync<SimpleResponse>(CommandCodes.Group_RemoveMember, new GroupRemoveMemberRequest { GroupId = groupId, UserId = userId });

    public Task<GroupResponse> RenameGroupAsync(int groupId, string name)
        => RequestAsync<GroupResponse>(CommandCodes.Group_Rename, new GroupRenameRequest { GroupId = groupId, Name = name });

    public Task<GroupResponse> SetGroupRoleAsync(int groupId, int userId, bool isAdmin)
        => RequestAsync<GroupResponse>(CommandCodes.Group_SetRole,
            new GroupRoleRequest { GroupId = groupId, UserId = userId, IsAdmin = isAdmin });

    public Task<GroupResponse> SetGroupApprovalAsync(int groupId, bool enabled)
        => RequestAsync<GroupResponse>(CommandCodes.Group_SetApproval,
            new GroupApprovalRequest { GroupId = groupId, Enabled = enabled });

    public Task<GroupRequestsResponse> GetGroupRequestsAsync(int groupId)
        => RequestAsync<GroupRequestsResponse>(CommandCodes.Group_Requests, new GroupIdRequest { GroupId = groupId });

    public Task<GroupResponse> RespondGroupRequestAsync(int groupId, int requestId, bool approve)
        => RequestAsync<GroupResponse>(CommandCodes.Group_Respond,
            new GroupRespondRequest { GroupId = groupId, RequestId = requestId, Approve = approve });

    // ---------------------------------------------------------- TRANG CA NHAN
    public Task<ProfileResponse> GetProfileAsync(int userId)
        => RequestAsync<ProfileResponse>(CommandCodes.Profile_Get, new ProfileRequest { UserId = userId });

    public Task<ProfileResponse> UpdateProfileAsync(ProfileUpdateRequest request)
        => RequestAsync<ProfileResponse>(CommandCodes.Profile_Update, request);

    /// <summary>groupId > 0: doi anh NHOM (truong nhom / quan tri vien); 0 = anh cua chinh minh.</summary>
    public Task<ProfileResponse> SetAvatarAsync(byte[] jpeg, int groupId = 0)
        => RequestAsync<ProfileResponse>(CommandCodes.Profile_SetAvatar, new AvatarUploadRequest { Data = jpeg, GroupId = groupId });

    public Task<ProfileResponse> RemoveAvatarAsync(int groupId = 0)
        => RequestAsync<ProfileResponse>(CommandCodes.Profile_RemoveAvatar, new RemoveAvatarRequest { GroupId = groupId });

    // ------------------------------------------------------------------ BAI DANG
    public Task<PostResponse> CreatePostAsync(string content, int visibility, byte[]? imageJpeg)
        => RequestAsync<PostResponse>(CommandCodes.Post_Create,
            new PostCreateRequest { Content = content, Visibility = visibility, ImageData = imageJpeg });

    public Task<PostListResponse> GetPostsAsync(int userId, long? beforePostId = null)
        => RequestAsync<PostListResponse>(CommandCodes.Post_List,
            new PostListRequest { UserId = userId, BeforePostId = beforePostId, Limit = PostLimits.PageSize });

    public Task<PostResponse> DeletePostAsync(long postId)
        => RequestAsync<PostResponse>(CommandCodes.Post_Delete, new PostIdRequest { PostId = postId });

    /// <summary>type 1..6 de tha / doi cam xuc, 0 de go. Tra ve bai viet voi so luong cam xuc moi nhat.</summary>
    public Task<PostResponse> ReactPostAsync(long postId, int type)
        => RequestAsync<PostResponse>(CommandCodes.Post_React, new PostReactRequest { PostId = postId, Type = type });

    public Task<PostImageResponse> GetPostImageAsync(long postId)
        => RequestAsync<PostImageResponse>(CommandCodes.Post_Image, new PostIdRequest { PostId = postId });

    public Task<ProfileResponse> ChangePasswordAsync(string oldPassword, string newPassword)
        => RequestAsync<ProfileResponse>(CommandCodes.Profile_ChangePassword, new ChangePasswordRequest
        {
            OldPasswordHash = ChatSystem.Shared.Helpers.PasswordHasher.Sha256Hex(oldPassword),
            NewPasswordHash = ChatSystem.Shared.Helpers.PasswordHasher.Sha256Hex(newPassword)
        });

    /// <summary>Lay anh dai dien theo lo; moi muc kem phien ban Client dang co de Server khong gui lai anh khong doi.</summary>
    public Task<AvatarsResponse> GetAvatarsAsync(System.Collections.Generic.List<AvatarQueryItem> items)
        => RequestAsync<AvatarsResponse>(CommandCodes.Profile_Avatars, new AvatarsRequest { Items = items });

    // ------------------------------------------------------- CUOC GOI (bao hieu)
    /// <summary>Nguoi goi: invite / cancel / end.</summary>
    public Task SendCallRequestAsync(CallSignalDto signal)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Call_Request, signal));

    /// <summary>Nguoi nhan: accept / reject / busy (hoac end).</summary>
    public Task SendCallResponseAsync(CallSignalDto signal)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Call_Response, signal));

    public Task SendGroupTypingAsync(int groupId, bool isTyping)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Group_Typing,
            new GroupTypingDto { GroupId = groupId, IsTyping = isTyping }));

    /// <summary>Bao Server toi da doc nhom toi tin moi nhat (luu so chua doc vao DB).</summary>
    public Task MarkGroupReadAsync(int groupId)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Group_MarkRead, new GroupIdRequest { GroupId = groupId }));

    public Task SendGroupAsync(int groupId, string text, string tempId, int type, long? replyToMessageId = null)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Group_Send,
            new GroupSendDto { GroupId = groupId, Text = text, TempId = tempId, Type = type, ReplyToMessageId = replyToMessageId }));

    /// <summary>Server dich tin nhan nhan duoc sang targetLang (vd "vi").</summary>
    public Task<TranslateResponse> TranslateAsync(long messageId, string targetLang)
        => RequestAsync<TranslateResponse>(CommandCodes.Chat_Translate,
            new TranslateRequest { MessageId = messageId, TargetLang = targetLang });

    /// <summary>nickname rong / null = xoa biet danh.</summary>
    public Task<SimpleResponse> SetNicknameAsync(int friendUserId, string? nickname)
        => RequestAsync<SimpleResponse>(CommandCodes.Friend_SetNickname,
            new FriendNicknameRequest { FriendUserId = friendUserId, Nickname = nickname });

    // -------------------------------------------------- GUI KHONG CHO PHAN HOI
    public Task SendStickerAsync(int toUserId, string stickerCode, string tempId, long? replyToMessageId = null)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Chat_Text,
            new ChatSendDto { ToUserId = toUserId, Text = stickerCode, TempId = tempId, Type = ChatMessageTypes.Sticker, ReplyToMessageId = replyToMessageId }));

    public Task SendTextAsync(int toUserId, string text, string tempId, long? replyToMessageId = null)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Chat_Text,
            new ChatSendDto { ToUserId = toUserId, Text = text, TempId = tempId, ReplyToMessageId = replyToMessageId }));

    public Task MarkSeenAsync(int peerUserId)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Chat_MarkSeen,
            new ChatSeenRequest { PeerUserId = peerUserId }));

    public Task SendTypingAsync(int toUserId, bool isTyping)
        => _client.SendAsync(Packet.FromObject(CommandCodes.Chat_Typing,
            new ChatTypingDto { UserId = toUserId, IsTyping = isTyping }));

    // ------------------------------------------------------------------ NOI BO
    internal async Task<T> RequestAsync<T>(ushort command, object payload) where T : class, new()
    {
        await _requestGate.WaitAsync().ConfigureAwait(false);
        try
        {
            Packet reply = await _client.RequestAsync(Packet.FromObject(command, payload), command, ReplyTimeout)
                .ConfigureAwait(false);
            return reply.GetObject<T>() ?? new T();
        }
        finally
        {
            _requestGate.Release();
        }
    }

    /// <summary>Chay tren thread nen cua TcpChatClient -> chuyen len UI thread roi moi phat su kien.</summary>
    private void OnPacket(Packet p)
    {
        try
        {
            switch (p.Command)
            {
                case CommandCodes.File_Download_Chunk:
                    Files.OnDownloadChunk(p.Payload);   // nhi phan, xu ly ngay tren thread nen
                    break;
                case CommandCodes.Group_Message:
                {
                    var dto = p.GetObject<ChatMessageDto>();
                    if (dto != null) Post(() => GroupMessageReceived?.Invoke(dto));
                    break;
                }
                case CommandCodes.Profile_Changed:
                {
                    var dto = p.GetObject<ProfileChangedDto>();
                    if (dto != null) Post(() => ProfileChanged?.Invoke(dto));
                    break;
                }
                case CommandCodes.Call_Request:           // Server day invite / cancel
                case CommandCodes.Call_Response:          // ringing / ready / reject / busy / end...
                {
                    var dto = p.GetObject<CallSignalDto>();
                    if (dto != null) Post(() => CallSignalReceived?.Invoke(dto));
                    break;
                }
                case CommandCodes.Group_RecallNotify:     // cung dinh dang voi tin 1-1 (PeerUserId = -GroupId)
                {
                    var dto = p.GetObject<ChatRecallNotifyDto>();
                    if (dto != null) Post(() => MessageRecalled?.Invoke(dto));
                    break;
                }
                case CommandCodes.Group_ReactionNotify:
                {
                    var dto = p.GetObject<ChatReactionDto>();
                    if (dto != null) Post(() => ReactionChanged?.Invoke(dto));
                    break;
                }
                case CommandCodes.Group_Typing:
                {
                    var dto = p.GetObject<GroupTypingDto>();
                    if (dto != null) Post(() => GroupTyping?.Invoke(dto));
                    break;
                }
                case CommandCodes.Group_Notify:
                {
                    var dto = p.GetObject<GroupNotifyDto>();
                    if (dto != null) Post(() => GroupNotified?.Invoke(dto));
                    break;
                }
                case CommandCodes.Chat_Text:
                {
                    var dto = p.GetObject<ChatMessageDto>();
                    if (dto != null) Post(() => MessageReceived?.Invoke(dto));
                    break;
                }
                case CommandCodes.Chat_Status:
                {
                    var dto = p.GetObject<ChatStatusDto>();
                    if (dto != null) Post(() => StatusChanged?.Invoke(dto));
                    break;
                }
                case CommandCodes.Presence_Update:
                {
                    var dto = p.GetObject<PresenceDto>();
                    if (dto != null) Post(() => PresenceChanged?.Invoke(dto));
                    break;
                }
                case CommandCodes.Friend_Notify:
                {
                    var dto = p.GetObject<FriendNotifyDto>();
                    if (dto != null) Post(() => FriendNotified?.Invoke(dto));
                    break;
                }
                case CommandCodes.Chat_Typing:
                {
                    var dto = p.GetObject<ChatTypingDto>();
                    if (dto != null) Post(() => TypingReceived?.Invoke(dto));
                    break;
                }
                case CommandCodes.Chat_RecallNotify:
                {
                    var dto = p.GetObject<ChatRecallNotifyDto>();
                    if (dto != null) Post(() => MessageRecalled?.Invoke(dto));
                    break;
                }
                case CommandCodes.Chat_ReactionNotify:
                {
                    var dto = p.GetObject<ChatReactionDto>();
                    if (dto != null) Post(() => ReactionChanged?.Invoke(dto));
                    break;
                }
                case CommandCodes.Admin_BroadcastNotification:
                {
                    var dto = p.GetObject<BroadcastDto>();
                    if (dto != null && !string.IsNullOrWhiteSpace(dto.Message))
                        Post(() => BroadcastReceived?.Invoke(dto.Message));
                    break;
                }
                case CommandCodes.Admin_ForceLogout:
                {
                    var dto = p.GetObject<ForceLogoutDto>();
                    string reason = string.IsNullOrWhiteSpace(dto?.Reason)
                        ? "Bạn đã bị ngắt kết nối bởi máy chủ."
                        : dto!.Reason;
                    Post(() => ForcedLogout?.Invoke(reason));
                    break;
                }
            }
        }
        catch
        {
            // goi tin loi dinh dang: bo qua, khong lam sap read loop
        }
    }

    private void OnDisconnected(string reason) => Post(() => ConnectionLost?.Invoke(reason));

    private static void Post(Action action) => Application.Current?.Dispatcher.InvokeAsync(action);
}
