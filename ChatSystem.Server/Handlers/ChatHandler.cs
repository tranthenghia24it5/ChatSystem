using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;
using Newtonsoft.Json;

namespace ChatSystem.Server.Handlers;

/// <summary>
/// Chat 1-1: gui tin (chu / sticker), lich su, da xem, dang go,
/// thu hoi (hai phia), xoa phia minh, reaction.
/// </summary>
public sealed class ChatHandler
{
    private const int MaxTextLength = 4000;
    private static readonly Regex StickerCodeRegex = new("^[a-z0-9_]{1,32}$", RegexOptions.Compiled);

    private readonly MessageRepository _messages;
    private readonly FriendRepository _friends;
    private readonly GroupRepository _groups;
    private readonly FileRepository _files;
    private readonly WordFilterService _filter;
    private readonly TcpServerHost _host;

    public ChatHandler(MessageRepository messages, FriendRepository friends, GroupRepository groups, FileRepository files,
        WordFilterService filter, TcpServerHost host)
    {
        _messages = messages;
        _friends = friends;
        _groups = groups;
        _files = files;
        _filter = filter;
        _host = host;
    }

    public void RegisterRoutes()
    {
        _host.Router.Register(CommandCodes.Chat_Text, HandleTextAsync);
        _host.Router.Register(CommandCodes.Chat_History, HandleHistoryAsync);
        _host.Router.Register(CommandCodes.Chat_MarkSeen, HandleSeenAsync);
        _host.Router.Register(CommandCodes.Chat_Typing, HandleTypingAsync);
        _host.Router.Register(CommandCodes.Chat_RecallMessage, HandleRecallAsync);
        _host.Router.Register(CommandCodes.Chat_DeleteMessage, HandleDeleteAsync);
        _host.Router.Register(CommandCodes.Chat_Reaction, HandleReactionAsync);
        _host.Router.Register(CommandCodes.Chat_SearchMessages, HandleSearchMessagesAsync);
        _host.Router.Register(CommandCodes.Chat_ForwardMessage, HandleForwardMessageAsync);
    }

    // -------------------------------------------------------------------- TEXT
    private async Task HandleTextAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatSendDto>(p);
        if (req == null) return;

        int type = req.Type == ChatMessageTypes.Sticker ? ChatMessageTypes.Sticker : ChatMessageTypes.Text;
        string text = (req.Text ?? "").Trim();

        if (type == ChatMessageTypes.Sticker)
        {
            if (!StickerCodeRegex.IsMatch(text))
            { await Ack(s, req.TempId, 0, req.ToUserId, -1, "Sticker không hợp lệ."); return; }
        }
        else if (text.Length == 0 || text.Length > MaxTextLength)
        { await Ack(s, req.TempId, 0, req.ToUserId, -1, "Tin nhắn trống hoặc quá dài."); return; }

        if (req.ToUserId == me || !await _friends.AreFriendsAsync(me, req.ToUserId))
        { await Ack(s, req.TempId, 0, req.ToUserId, -1, "Hai bạn chưa là bạn bè."); return; }

        if (type == ChatMessageTypes.Text)
            text = _filter.Filter(text);   // thay tu cam bang ***

        MessageReplyContext? reply = null;
        if (req.ReplyToMessageId is long replyId)
        {
            reply = await _messages.GetReplyContextAsync(replyId, me, req.ToUserId);
            if (reply == null)
            { await Ack(s, req.TempId, 0, req.ToUserId, -1, "Tin nhắn được trả lời không thuộc đoạn chat này."); return; }
        }

        bool receiverOnline = _host.Sessions.IsOnline(req.ToUserId);
        int status = receiverOnline ? 1 : 0;
        DateTime now = DateTime.UtcNow;

        long id = await _messages.InsertAsync(me, req.ToUserId, text, status, now, type, req.ReplyToMessageId);

        await Ack(s, req.TempId, id, req.ToUserId, status, null);

        if (receiverOnline)
        {
            await _host.Sessions.SendToUserAsync(req.ToUserId, Packet.FromObject(CommandCodes.Chat_Text,
                new ChatMessageDto
                {
                    MessageId = id,
                    FromUserId = me,
                    ToUserId = req.ToUserId,
                    Text = text,
                    Type = type,
                    SentAt = now,
                    Status = status,
                    ReplyToMessageId = reply?.MessageId,
                    ReplyToText = reply?.Text ?? "",
                    ReplyToSenderName = reply?.SenderName ?? ""
                }));
        }
    }

    // ----------------------------------------------------------------- HISTORY
    private async Task HandleHistoryAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatHistoryRequest>(p);

        if (req == null || !await _friends.AreFriendsAsync(me, req.PeerUserId))
        {
            await s.SendAsync(Packet.FromObject(p.Command,
                new ChatHistoryResponse { Success = false, Message = "Không có quyền xem hội thoại này." }));
            return;
        }

        int limit = Math.Clamp(req.Limit, 1, 100);
        var list = await _messages.GetHistoryAsync(me, req.PeerUserId, req.BeforeMessageId, limit);
        await s.SendAsync(Packet.FromObject(p.Command,
            new ChatHistoryResponse { Success = true, Messages = list }));
    }

    private async Task HandleSearchMessagesAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<MessageSearchRequest>(p);
        string keyword = (req?.Keyword ?? "").Trim();
        if (req == null || req.GroupId != 0 || keyword.Length is < 2 or > 100
            || !await _friends.AreFriendsAsync(me, req.PeerUserId))
        {
            await s.SendAsync(Packet.FromObject(p.Command,
                new ChatHistoryResponse { Success = false, Message = "Từ khóa cần 2-100 ký tự và bạn phải có quyền xem đoạn chat." }));
            return;
        }

        var results = await _messages.SearchAsync(me, req.PeerUserId, keyword, Math.Clamp(req.Limit, 1, 100));
        await s.SendAsync(Packet.FromObject(p.Command,
            new ChatHistoryResponse { Success = true, Messages = results }));
    }

    private async Task HandleForwardMessageAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<MessageForwardRequest>(p);
        if (req == null || req.MessageId <= 0 || (req.GroupId > 0) == (req.ToUserId > 0))
        { await ReplyForward(s, p.Command, false, "Đích chuyển tiếp không hợp lệ."); return; }

        MessageInfo? direct = await _messages.GetInfoAsync(req.MessageId);
        GroupMessageInfo? group = direct == null ? await _groups.GetMessageAsync(req.MessageId) : null;
        string content;
        int type;
        int sourceSenderId;
        bool sourceAllowed;
        if (direct != null)
        {
            content = direct.Content ?? "";
            type = direct.MessageType;
            sourceSenderId = direct.SenderId;
            sourceAllowed = (direct.SenderId == me || direct.ReceiverId == me)
                && await _friends.AreFriendsAsync(me, direct.SenderId == me ? direct.ReceiverId : direct.SenderId)
                && !await _messages.IsDeletedForUserAsync(direct.Id, me)
                && direct.IsRecalled == 0;
        }
        else if (group != null)
        {
            content = group.Content ?? "";
            type = group.MessageType;
            sourceSenderId = group.SenderId;
            sourceAllowed = await _groups.IsMemberAsync(group.GroupId, me)
                && !await _groups.IsDeletedForUserAsync(group.Id, me)
                && group.IsRecalled == 0;
        }
        else
        {
            await ReplyForward(s, p.Command, false, "Không tìm thấy tin nhắn để chuyển tiếp.");
            return;
        }

        if (!sourceAllowed)
        { await ReplyForward(s, p.Command, false, "Bạn không có quyền chuyển tiếp tin nhắn này."); return; }
        if (type == ChatMessageTypes.CallLog)
        { await ReplyForward(s, p.Command, false, "Không thể chuyển tiếp nhật ký cuộc gọi."); return; }

        if (req.GroupId > 0)
        {
            if (!await _groups.IsMemberAsync(req.GroupId, me))
            { await ReplyForward(s, p.Command, false, "Bạn không còn là thành viên của nhóm nhận."); return; }
        }
        else if (req.ToUserId == me || !await _friends.AreFriendsAsync(me, req.ToUserId))
        { await ReplyForward(s, p.Command, false, "Hai bạn chưa là bạn bè."); return; }

        string sourceSenderName = await _groups.GetDisplayNameAsync(sourceSenderId);
        long? clonedFileId = null;
        if (type is ChatMessageTypes.Image or ChatMessageTypes.File)
        {
            FileAttachmentDto? attachment;
            try { attachment = JsonConvert.DeserializeObject<FileAttachmentDto>(content); }
            catch (JsonException) { attachment = null; }
            if (attachment == null || attachment.FileId <= 0)
            { await ReplyForward(s, p.Command, false, "Tệp đính kèm không hợp lệ."); return; }

            clonedFileId = await _files.CloneForForwardAsync(attachment.FileId, req.MessageId, me,
                req.GroupId > 0 ? 0 : req.ToUserId, req.GroupId);
            if (clonedFileId <= 0)
            { await ReplyForward(s, p.Command, false, "Không thể chuyển tiếp tệp đính kèm."); return; }
            attachment.FileId = clonedFileId.Value;
            content = JsonConvert.SerializeObject(attachment);
        }

        try
        {
            DateTime now = DateTime.UtcNow;
            int status = req.GroupId > 0 || !_host.Sessions.IsOnline(req.ToUserId) ? 0 : 1;
            long newId = req.GroupId > 0
                ? await _groups.InsertMessageAsync(req.GroupId, me, content, type, now,
                    forwardedFromMessageId: req.MessageId)
                : await _messages.InsertAsync(me, req.ToUserId, content, status, now, type,
                    forwardedFromMessageId: req.MessageId);
            if (clonedFileId.HasValue) await _files.SetMessageIdAsync(clonedFileId.Value, newId);

            var message = new ChatMessageDto
            {
                MessageId = newId, FromUserId = me, ToUserId = req.GroupId > 0 ? 0 : req.ToUserId,
                GroupId = req.GroupId, SenderName = await _groups.GetDisplayNameAsync(me),
                Text = content, Type = type, SentAt = now, Status = status, IsForwarded = true,
                ForwardedFromSenderName = sourceSenderName
            };
            if (req.GroupId > 0)
            {
                var packet = Packet.FromObject(CommandCodes.Group_Message, message);
                foreach (int uid in await _groups.GetMemberIdsAsync(req.GroupId))
                    if (uid != me) await _host.Sessions.SendToUserAsync(uid, packet);
            }
            else if (status == 1)
                await _host.Sessions.SendToUserAsync(req.ToUserId, Packet.FromObject(CommandCodes.Chat_Text, message));

            await ReplyForward(s, p.Command, true, "Đã chuyển tiếp tin nhắn.", message);
        }
        catch
        {
            if (clonedFileId.HasValue) await _files.DeleteAsync(clonedFileId.Value);
            throw;
        }
    }

    // -------------------------------------------------------------------- SEEN
    private async Task HandleSeenAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatSeenRequest>(p);
        if (req == null) return;

        var (updated, maxId) = await _messages.MarkSeenAsync(me, req.PeerUserId);
        if (updated > 0)
        {
            await _host.Sessions.SendToUserAsync(req.PeerUserId, Packet.FromObject(CommandCodes.Chat_Status,
                new ChatStatusDto { MessageId = maxId, PeerUserId = me, Status = 2 }));
        }
    }

    // ------------------------------------------------------------------ TYPING
    private async Task HandleTypingAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatTypingDto>(p);
        if (req == null || req.UserId == me) return;
        if (!_host.Sessions.IsOnline(req.UserId)) return;
        if (!await _friends.AreFriendsAsync(me, req.UserId)) return;

        await _host.Sessions.SendToUserAsync(req.UserId, Packet.FromObject(CommandCodes.Chat_Typing,
            new ChatTypingDto { UserId = me, IsTyping = req.IsTyping }));
    }

    // ------------------------------------------------------------------ RECALL
    /// <summary>
    /// Thu hoi tin: chi nguoi gui. Tra loi nguoi gui (SimpleResponse) va day Chat_RecallNotify
    /// cho nguoi nhan neu dang online (neu offline, lich su se tra ve tin dang o trang thai thu hoi).
    /// </summary>
    private async Task HandleRecallAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatRecallRequest>(p);
        if (req == null) { await Reply(s, p.Command, false, "Dữ liệu không hợp lệ."); return; }

        var info = await _messages.GetInfoAsync(req.MessageId);
        if (info == null || info.SenderId != me)
        { await Reply(s, p.Command, false, "Bạn chỉ có thể thu hồi tin nhắn do chính mình gửi."); return; }

        if (info.IsRecalled == 0)
        {
            await _messages.RecallAsync(info.Id, me);
            _host.Log.Info($"{s.Username} thu hồi tin nhắn #{info.Id}.");
        }

        await Reply(s, p.Command, true, "Đã thu hồi tin nhắn.");

        await _host.Sessions.SendToUserAsync(info.ReceiverId, Packet.FromObject(CommandCodes.Chat_RecallNotify,
            new ChatRecallNotifyDto { MessageId = info.Id, PeerUserId = me }));
    }

    // ------------------------------------------------------------------ DELETE
    /// <summary>Xoa tin phia minh: ghi MessageDeletions, KHONG bao cho nguoi kia.</summary>
    private async Task HandleDeleteAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatDeleteRequest>(p);
        if (req == null) { await Reply(s, p.Command, false, "Dữ liệu không hợp lệ."); return; }

        var info = await _messages.GetInfoAsync(req.MessageId);
        if (info == null || (info.SenderId != me && info.ReceiverId != me))
        { await Reply(s, p.Command, false, "Tin nhắn không tồn tại."); return; }

        await _messages.DeleteForUserAsync(info.Id, me);
        await Reply(s, p.Command, true, "Đã xóa tin nhắn ở phía bạn.");
    }

    // ---------------------------------------------------------------- REACTION
    /// <summary>
    /// Tha / doi / go cam xuc. Hai ben deu nhan danh sach cam xuc DAY DU cua tin
    /// (nguoi tha qua phan hoi, nguoi kia qua Chat_ReactionNotify) nen khong bao gio lech so dem.
    /// </summary>
    private async Task HandleReactionAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatReactRequest>(p);
        if (req == null || !ReactionTypes.IsValidOrNone(req.Type))
        { await ReplyReaction(s, p.Command, false, "Cảm xúc không hợp lệ."); return; }

        var info = await _messages.GetInfoAsync(req.MessageId);
        if (info == null || (info.SenderId != me && info.ReceiverId != me))
        { await ReplyReaction(s, p.Command, false, "Tin nhắn không tồn tại."); return; }
        if (info.IsRecalled != 0)
        { await ReplyReaction(s, p.Command, false, "Tin nhắn đã bị thu hồi."); return; }

        await _messages.SetReactionAsync(info.Id, me, req.Type);
        var reactions = await _messages.GetReactionsAsync(info.Id);
        int other = info.SenderId == me ? info.ReceiverId : info.SenderId;

        await s.SendAsync(Packet.FromObject(p.Command, new ChatReactionDto
        {
            Success = true, MessageId = info.Id, PeerUserId = other, Reactions = reactions
        }));

        await _host.Sessions.SendToUserAsync(other, Packet.FromObject(CommandCodes.Chat_ReactionNotify,
            new ChatReactionDto { Success = true, MessageId = info.Id, PeerUserId = me, Reactions = reactions }));
    }

    // ----------------------------------------------------------------- HELPERS
    private static Task Ack(ClientSession s, string tempId, long messageId, int peerId, int status, string? error)
        => s.SendAsync(Packet.FromObject(CommandCodes.Chat_Status, new ChatStatusDto
        {
            TempId = tempId,
            MessageId = messageId,
            PeerUserId = peerId,
            Status = status,
            Error = error
        }));

    private static Task Reply(ClientSession s, ushort command, bool success, string message)
        => s.SendAsync(Packet.FromObject(command, new SimpleResponse { Success = success, Message = message }));

    private static Task ReplyReaction(ClientSession s, ushort command, bool success, string message)
        => s.SendAsync(Packet.FromObject(command, new ChatReactionDto { Success = success, Message = message }));

    private static Task ReplyForward(ClientSession s, ushort command, bool success, string message, ChatMessageDto? forwarded = null)
        => s.SendAsync(Packet.FromObject(command,
            new MessageForwardResponse { Success = success, Message = message, ForwardedMessage = forwarded }));

    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }
}
