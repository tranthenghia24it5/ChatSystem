using System;
using System.Collections.Generic;
using System.Linq;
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
/// Chat nhom: tao nhom, gui tin (chu / sticker; tep qua FileHandler), lich su, thu hoi / xoa phia minh /
/// reaction, dang go, so chua doc (luu DB), thanh vien, vai tro quan tri vien, phe duyet thanh vien moi.
/// Vai tro: truong nhom (2) > quan tri vien (1) > thanh vien (0).
///  - Quan tri vien: them ban truc tiep, bo nhiem quan tri vien khac, bat / tat phe duyet, duyet yeu cau, thu hoi tin cua nguoi khac.
///  - Truong nhom: nhu quan tri vien + go quyen quan tri vien. Truong nhom roi nhom thi quyen chuyen cho nguoi ke nhiem.
///  - Thanh vien: them ban (neu nhom BAT phe duyet thi tao yeu cau cho quan tri vien duyet).
/// Giai tan nhom do Admin Server lam (AdminService.DisbandGroupAsync).
/// </summary>
public sealed class GroupHandler
{
    private const int MaxTextLength = 4000;
    private static readonly Regex StickerCodeRegex = new("^[a-z0-9_]{1,32}$", RegexOptions.Compiled);

    private readonly GroupRepository _groups;
    private readonly MessageRepository _messages;
    private readonly FriendRepository _friends;
    private readonly WordFilterService _filter;
    private readonly TcpServerHost _host;

    public GroupHandler(GroupRepository groups, MessageRepository messages, FriendRepository friends,
        WordFilterService filter, TcpServerHost host)
    {
        _groups = groups;
        _messages = messages;
        _friends = friends;
        _filter = filter;
        _host = host;
    }

    public void RegisterRoutes()
    {
        var r = _host.Router;
        r.Register(CommandCodes.Group_Create, HandleCreateAsync);
        r.Register(CommandCodes.Group_List, HandleListAsync);
        r.Register(CommandCodes.Group_Send, HandleSendAsync);
        r.Register(CommandCodes.Group_History, HandleHistoryAsync);
        r.Register(CommandCodes.Group_Members, HandleMembersAsync);
        r.Register(CommandCodes.Group_Leave, HandleLeaveAsync);
        r.Register(CommandCodes.Group_AddMembers, HandleAddMembersAsync);
        r.Register(CommandCodes.Group_Recall, HandleRecallAsync);
        r.Register(CommandCodes.Group_Delete, HandleDeleteAsync);
        r.Register(CommandCodes.Group_React, HandleReactAsync);
        r.Register(CommandCodes.Group_Typing, HandleTypingAsync);
        r.Register(CommandCodes.Group_MarkRead, HandleMarkReadAsync);
        r.Register(CommandCodes.Group_SetRole, HandleSetRoleAsync);
        r.Register(CommandCodes.Group_SetApproval, HandleSetApprovalAsync);
        r.Register(CommandCodes.Group_Requests, HandleRequestsAsync);
        r.Register(CommandCodes.Group_Respond, HandleRespondAsync);
        r.Register(CommandCodes.Group_Rename, HandleRenameAsync);
        r.Register(CommandCodes.Group_RemoveMember, HandleRemoveMemberAsync);
        r.Register(CommandCodes.Group_SearchMessages, HandleSearchMessagesAsync);
    }

    // ------------------------------------------------------------------ CREATE
    private async Task HandleCreateAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupCreateRequest>(p);
        string name = (req?.Name ?? "").Trim();

        if (req == null || name.Length == 0 || name.Length > GroupLimits.MaxNameLength)
        { await Reply(s, p.Command, false, $"Tên nhóm phải từ 1 đến {GroupLimits.MaxNameLength} ký tự."); return; }

        var members = req.MemberIds.Where(id => id != me).Distinct().ToList();
        if (members.Count == 0)
        { await Reply(s, p.Command, false, "Hãy chọn ít nhất một người bạn để tạo nhóm."); return; }
        if (members.Count + 1 > GroupLimits.MaxMembers)
        { await Reply(s, p.Command, false, $"Nhóm tối đa {GroupLimits.MaxMembers} thành viên."); return; }

        foreach (int id in members)
            if (!await _friends.AreFriendsAsync(me, id))
            { await Reply(s, p.Command, false, "Chỉ có thể thêm bạn bè vào nhóm."); return; }

        name = _filter.Filter(name);   // ten nhom cung duoc che tu cam
        int groupId = await _groups.CreateAsync(me, name, members);

        _host.Log.Info($"{s.Username} tạo nhóm \"{name}\" ({members.Count + 1} thành viên).");
        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupResponse { Success = true, Group = await _groups.GetDtoAsync(groupId, me) }));

        await NotifyAsync(groupId, "created", $"{s.Username} đã thêm bạn vào nhóm \"{name}\".", members);
    }

    // -------------------------------------------------------------------- LIST
    private async Task HandleListAsync(ClientSession s, Packet p)
    {
        var list = await _groups.GetForUserAsync(s.UserId!.Value);
        await s.SendAsync(Packet.FromObject(p.Command, new GroupListResponse { Success = true, Groups = list }));
    }

    // -------------------------------------------------------------------- SEND
    private async Task HandleSendAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupSendDto>(p);
        if (req == null) return;

        int type = req.Type == ChatMessageTypes.Sticker ? ChatMessageTypes.Sticker : ChatMessageTypes.Text;
        string text = (req.Text ?? "").Trim();

        if (type == ChatMessageTypes.Sticker)
        {
            if (!StickerCodeRegex.IsMatch(text)) { await Ack(s, req, 0, -1, "Sticker không hợp lệ."); return; }
        }
        else if (text.Length == 0 || text.Length > MaxTextLength)
        { await Ack(s, req, 0, -1, "Tin nhắn trống hoặc quá dài."); return; }

        if (!await _groups.IsMemberAsync(req.GroupId, me))
        { await Ack(s, req, 0, -1, "Bạn không còn trong nhóm này (hoặc nhóm đã bị giải tán)."); return; }

        MessageReplyContext? reply = null;
        if (req.ReplyToMessageId is long replyId)
        {
            reply = await _groups.GetReplyContextAsync(replyId, req.GroupId, me);
            if (reply == null)
            { await Ack(s, req, 0, -1, "Tin nhắn được trả lời không thuộc nhóm này."); return; }
        }

        if (type == ChatMessageTypes.Text) text = _filter.Filter(text);

        DateTime now = DateTime.UtcNow;
        long id = await _groups.InsertMessageAsync(req.GroupId, me, text, type, now, req.ReplyToMessageId);
        await Ack(s, req, id, 0, null);

        var packet = Packet.FromObject(CommandCodes.Group_Message, new ChatMessageDto
        {
            MessageId = id, FromUserId = me, ToUserId = 0, GroupId = req.GroupId,
            SenderName = await _groups.GetDisplayNameAsync(me),
            Text = text, Type = type, SentAt = now, Status = 0,
            ReplyToMessageId = reply?.MessageId,
            ReplyToText = reply?.Text ?? "",
            ReplyToSenderName = reply?.SenderName ?? ""
        });

        foreach (int uid in await _groups.GetMemberIdsAsync(req.GroupId))
            if (uid != me) await _host.Sessions.SendToUserAsync(uid, packet);
    }

    // ----------------------------------------------------------------- HISTORY
    private async Task HandleHistoryAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupHistoryRequest>(p);
        if (req == null || !await _groups.IsMemberAsync(req.GroupId, me))
        {
            await s.SendAsync(Packet.FromObject(p.Command,
                new ChatHistoryResponse { Success = false, Message = "Bạn không có quyền xem nhóm này." }));
            return;
        }

        var list = await _groups.GetHistoryAsync(req.GroupId, me, req.BeforeMessageId, Math.Clamp(req.Limit, 1, 100));
        foreach (var msg in list.Where(x => !x.IsRecalled))
            msg.Reactions = await _messages.GetReactionsAsync(msg.MessageId);

        await s.SendAsync(Packet.FromObject(p.Command, new ChatHistoryResponse { Success = true, Messages = list }));
    }

    // ----------------------------------------------------------------- MEMBERS
    private async Task HandleMembersAsync(ClientSession s, Packet p)
    {
        var req = TryParse<GroupIdRequest>(p);
        if (req == null || !await _groups.IsMemberAsync(req.GroupId, s.UserId!.Value))
        {
            await s.SendAsync(Packet.FromObject(p.Command,
                new GroupMembersResponse { Success = false, Message = "Bạn không có quyền xem nhóm này." }));
            return;
        }

        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupMembersResponse { Success = true, Members = await _groups.GetMembersAsync(req.GroupId) }));
    }

    private async Task HandleSearchMessagesAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<MessageSearchRequest>(p);
        string keyword = (req?.Keyword ?? "").Trim();
        if (req == null || req.GroupId <= 0 || keyword.Length is < 2 or > 100
            || !await _groups.IsMemberAsync(req.GroupId, me))
        {
            await s.SendAsync(Packet.FromObject(p.Command,
                new ChatHistoryResponse { Success = false, Message = "Từ khóa cần 2-100 ký tự và bạn phải là thành viên nhóm." }));
            return;
        }

        var results = await _groups.SearchAsync(req.GroupId, me, keyword, Math.Clamp(req.Limit, 1, 100));
        foreach (var msg in results)
            msg.Reactions = await _messages.GetReactionsAsync(msg.MessageId);
        await s.SendAsync(Packet.FromObject(p.Command,
            new ChatHistoryResponse { Success = true, Messages = results }));
    }

    private async Task HandleRemoveMemberAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupRemoveMemberRequest>(p);
        int myRole = req == null ? -1 : await _groups.GetRoleAsync(req.GroupId, me);
        int targetRole = req == null ? -1 : await _groups.GetRoleAsync(req.GroupId, req.UserId);
        if (req == null || myRole < GroupRoles.Admin)
        { await Reply(s, p.Command, false, "Chỉ quản trị viên mới có thể xóa thành viên."); return; }
        if (targetRole < 0)
        { await Reply(s, p.Command, false, "Người này không còn trong nhóm."); return; }
        if (req.UserId == me)
        { await Reply(s, p.Command, false, "Hãy dùng chức năng rời nhóm để xóa chính mình."); return; }
        if (targetRole == GroupRoles.Owner)
        { await Reply(s, p.Command, false, "Không thể xóa trưởng nhóm."); return; }
        if (targetRole == GroupRoles.Admin && myRole < GroupRoles.Owner)
        { await Reply(s, p.Command, false, "Chỉ trưởng nhóm mới có thể xóa quản trị viên khác."); return; }

        var group = await _groups.GetAsync(req.GroupId);
        await _groups.RemoveMemberAsync(req.GroupId, req.UserId);
        await Reply(s, p.Command, true, "Đã xóa thành viên khỏi nhóm.");

        await _host.Sessions.SendToUserAsync(req.UserId, Packet.FromObject(CommandCodes.Group_Notify,
            new GroupNotifyDto
            {
                Kind = "removed", GroupId = req.GroupId,
                Message = $"Bạn đã bị xóa khỏi nhóm \"{group?.Name}\"."
            }));
        await NotifyAsync(req.GroupId, "updated", "", await _groups.GetMemberIdsAsync(req.GroupId));
        _host.Log.Info($"{s.Username} đã xóa user #{req.UserId} khỏi nhóm #{req.GroupId}.");
    }

    private async Task HandleRenameAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupRenameRequest>(p);
        string name = (req?.Name ?? "").Trim();
        if (req == null || name.Length == 0 || name.Length > GroupLimits.MaxNameLength)
        { await Reply(s, p.Command, false, $"Tên nhóm phải từ 1 đến {GroupLimits.MaxNameLength} ký tự."); return; }
        if (await _groups.GetRoleAsync(req.GroupId, me) < GroupRoles.Admin)
        { await Reply(s, p.Command, false, "Chỉ trưởng nhóm hoặc quản trị viên mới đổi được tên nhóm."); return; }

        name = _filter.Filter(name);
        await _groups.RenameAsync(req.GroupId, name);
        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupResponse { Success = true, Message = "Đã đổi tên nhóm.", Group = await _groups.GetDtoAsync(req.GroupId, me) }));
        await NotifyAsync(req.GroupId, "updated", "", await _groups.GetMemberIdsAsync(req.GroupId));
        _host.Log.Info($"{s.Username} đổi tên nhóm #{req.GroupId} thành \"{name}\".");
    }

    // -------------------------------------------------------------------- LEAVE
    /// <summary>Ai cung roi duoc. Truong nhom roi thi quyen chuyen cho quan tri vien (hoac thanh vien cu nhat); het nguoi thi nhom giai tan.</summary>
    private async Task HandleLeaveAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupIdRequest>(p);
        int role = req == null ? -1 : await _groups.GetRoleAsync(req.GroupId, me);
        if (req == null || role < 0)
        { await Reply(s, p.Command, false, "Bạn không ở trong nhóm này."); return; }

        var group = await _groups.GetAsync(req.GroupId);
        await _groups.RemoveMemberAsync(req.GroupId, me);

        string message = "Đã rời nhóm.";
        if (role == GroupRoles.Owner)
        {
            int? next = await _groups.PickNextOwnerAsync(req.GroupId, me);
            if (next == null)
            {
                await _groups.DisbandAsync(req.GroupId);        // khong con ai: giai tan
                _host.Log.Info($"{s.Username} rời nhóm #{req.GroupId} (nhóm trống nên đã giải tán).");
                await Reply(s, p.Command, true, message);
                return;
            }

            await _groups.SetOwnerAsync(req.GroupId, next.Value);
            await _groups.SetRoleAsync(req.GroupId, next.Value, false);
            _host.Log.Info($"{s.Username} rời nhóm #{req.GroupId}, trưởng nhóm mới: user #{next}.");
            await NotifyAsync(req.GroupId, "updated", $"Bạn đã trở thành trưởng nhóm \"{group?.Name}\".", new[] { next.Value });
        }

        await Reply(s, p.Command, true, message);
        await NotifyAsync(req.GroupId, "updated", "", await _groups.GetMemberIdsAsync(req.GroupId));
    }

    // ------------------------------------------------------------ ADD MEMBERS
    /// <summary>
    /// Thanh vien nao cung duoc de xuat ban cua minh. Quan tri vien (hoac nhom khong bat phe duyet) -> them ngay;
    /// thanh vien thuong trong nhom BAT phe duyet -> tao yeu cau cho quan tri vien duyet.
    /// </summary>
    private async Task HandleAddMembersAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupAddMembersRequest>(p);
        var group = req == null ? null : await _groups.GetAsync(req.GroupId);
        int role = req == null ? -1 : await _groups.GetRoleAsync(req.GroupId, me);

        if (req == null || group == null || group.IsDisbanded != 0 || role < 0)
        { await Reply(s, p.Command, false, "Nhóm không tồn tại hoặc bạn không ở trong nhóm."); return; }

        var existing = await _groups.GetMemberIdsAsync(req.GroupId);
        var pending = (await _groups.GetPendingAsync(req.GroupId)).Select(r => r.UserId).ToHashSet();
        var added = req.MemberIds.Distinct()
            .Where(id => id != me && !existing.Contains(id) && !pending.Contains(id)).ToList();

        if (added.Count == 0)
        { await Reply(s, p.Command, false, "Những người này đã ở trong nhóm hoặc đang chờ duyệt."); return; }
        if (existing.Count + added.Count > GroupLimits.MaxMembers)
        { await Reply(s, p.Command, false, $"Nhóm tối đa {GroupLimits.MaxMembers} thành viên."); return; }

        foreach (int id in added)
            if (!await _friends.AreFriendsAsync(me, id))
            { await Reply(s, p.Command, false, "Chỉ có thể thêm bạn bè của bạn vào nhóm."); return; }

        // ---- Cho duyet ----
        if (role < GroupRoles.Admin && group.RequireApproval != 0)
        {
            foreach (int id in added) await _groups.AddRequestAsync(req.GroupId, id, me);

            await s.SendAsync(Packet.FromObject(p.Command, new GroupResponse
            {
                Success = true,
                Message = "Đã gửi yêu cầu, chờ quản trị viên phê duyệt.",
                Group = await _groups.GetDtoAsync(req.GroupId, me)
            }));
            // Quan tri vien thay ngay so yeu cau cho duyet
            await NotifyAsync(req.GroupId, "updated", "", await _groups.GetAdminIdsAsync(req.GroupId));
            return;
        }

        // ---- Them ngay ----
        await _groups.AddMembersAsync(req.GroupId, added);
        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupResponse { Success = true, Group = await _groups.GetDtoAsync(req.GroupId, me) }));

        await NotifyAsync(req.GroupId, "created", $"{s.Username} đã thêm bạn vào nhóm \"{group.Name}\".", added);
        await NotifyAsync(req.GroupId, "updated", "", existing.Where(id => id != me));
    }

    // ------------------------------------------------------------- RECALL / DELETE
    /// <summary>Thu hoi tin nhom: nguoi gui, hoac quan tri vien (go tin cua nguoi khac).</summary>
    private async Task HandleRecallAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatRecallRequest>(p);
        var m = req == null ? null : await _groups.GetMessageAsync(req.MessageId);
        int role = m == null ? -1 : await _groups.GetRoleAsync(m.GroupId, me);

        if (m == null || role < 0)
        { await ReplySimple(s, p.Command, false, "Tin nhắn không tồn tại."); return; }
        if (m.SenderId != me && role < GroupRoles.Admin)
        { await ReplySimple(s, p.Command, false, "Bạn chỉ có thể thu hồi tin nhắn của chính mình."); return; }

        if (m.IsRecalled == 0) await _groups.RecallAsync(m.Id);
        await ReplySimple(s, p.Command, true, "Đã thu hồi tin nhắn.");

        await PushToMembersAsync(m.GroupId, me, Packet.FromObject(CommandCodes.Group_RecallNotify,
            new ChatRecallNotifyDto { MessageId = m.Id, PeerUserId = -m.GroupId }));
    }

    /// <summary>Xoa phia minh: chi an tren may nay.</summary>
    private async Task HandleDeleteAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatDeleteRequest>(p);
        var m = req == null ? null : await _groups.GetMessageAsync(req.MessageId);

        if (m == null || !await _groups.IsMemberAsync(m.GroupId, me))
        { await ReplySimple(s, p.Command, false, "Tin nhắn không tồn tại."); return; }

        await _messages.DeleteForUserAsync(m.Id, me);
        await ReplySimple(s, p.Command, true, "Đã xóa tin nhắn ở phía bạn.");
    }

    // ---------------------------------------------------------------- REACTION
    private async Task HandleReactAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChatReactRequest>(p);
        if (req == null || !ReactionTypes.IsValidOrNone(req.Type))
        { await ReplyReaction(s, p.Command, false, "Cảm xúc không hợp lệ."); return; }

        var m = await _groups.GetMessageAsync(req.MessageId);
        if (m == null || !await _groups.IsMemberAsync(m.GroupId, me))
        { await ReplyReaction(s, p.Command, false, "Tin nhắn không tồn tại."); return; }
        if (m.IsRecalled != 0)
        { await ReplyReaction(s, p.Command, false, "Tin nhắn đã bị thu hồi."); return; }

        await _messages.SetReactionAsync(m.Id, me, req.Type);
        var reactions = await _messages.GetReactionsAsync(m.Id);

        await s.SendAsync(Packet.FromObject(p.Command, new ChatReactionDto
        {
            Success = true, MessageId = m.Id, PeerUserId = -m.GroupId, Reactions = reactions
        }));
        await PushToMembersAsync(m.GroupId, me, Packet.FromObject(CommandCodes.Group_ReactionNotify,
            new ChatReactionDto { Success = true, MessageId = m.Id, PeerUserId = -m.GroupId, Reactions = reactions }));
    }

    // ------------------------------------------------------- TYPING / DA DOC
    private async Task HandleTypingAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupTypingDto>(p);
        if (req == null || !await _groups.IsMemberAsync(req.GroupId, me)) return;

        await PushToMembersAsync(req.GroupId, me, Packet.FromObject(CommandCodes.Group_Typing, new GroupTypingDto
        {
            GroupId = req.GroupId, UserId = me, UserName = await _groups.GetDisplayNameAsync(me), IsTyping = req.IsTyping
        }));
    }

    private async Task HandleMarkReadAsync(ClientSession s, Packet p)
    {
        var req = TryParse<GroupIdRequest>(p);
        if (req != null) await _groups.MarkReadAsync(req.GroupId, s.UserId!.Value);
    }

    // ------------------------------------------------------- VAI TRO / PHE DUYET
    private async Task HandleSetRoleAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupRoleRequest>(p);
        int myRole = req == null ? -1 : await _groups.GetRoleAsync(req.GroupId, me);
        int target = req == null ? -1 : await _groups.GetRoleAsync(req.GroupId, req.UserId);

        if (req == null || myRole < GroupRoles.Admin)
        { await Reply(s, p.Command, false, "Chỉ quản trị viên mới có quyền này."); return; }
        if (target < 0)
        { await Reply(s, p.Command, false, "Người này không còn trong nhóm."); return; }
        if (target == GroupRoles.Owner)
        { await Reply(s, p.Command, false, "Không thể thay đổi quyền của trưởng nhóm."); return; }
        if (!req.IsAdmin && myRole < GroupRoles.Owner)
        { await Reply(s, p.Command, false, "Chỉ trưởng nhóm mới được gỡ quyền quản trị viên."); return; }

        await _groups.SetRoleAsync(req.GroupId, req.UserId, req.IsAdmin);
        var group = await _groups.GetAsync(req.GroupId);

        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupResponse { Success = true, Group = await _groups.GetDtoAsync(req.GroupId, me) }));

        string msg = req.IsAdmin
            ? $"Bạn đã được bổ nhiệm làm quản trị viên nhóm \"{group?.Name}\"."
            : $"Bạn không còn là quản trị viên nhóm \"{group?.Name}\".";
        await NotifyAsync(req.GroupId, "updated", msg, new[] { req.UserId });
        await NotifyAsync(req.GroupId, "updated", "",
            (await _groups.GetMemberIdsAsync(req.GroupId)).Where(id => id != req.UserId));
    }

    private async Task HandleSetApprovalAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupApprovalRequest>(p);
        if (req == null || await _groups.GetRoleAsync(req.GroupId, me) < GroupRoles.Admin)
        { await Reply(s, p.Command, false, "Chỉ quản trị viên mới có quyền này."); return; }

        await _groups.SetApprovalAsync(req.GroupId, req.Enabled);
        _host.Log.Info($"{s.Username} {(req.Enabled ? "bật" : "tắt")} phê duyệt thành viên mới của nhóm #{req.GroupId}.");

        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupResponse { Success = true, Group = await _groups.GetDtoAsync(req.GroupId, me) }));
        await NotifyAsync(req.GroupId, "updated", "",
            (await _groups.GetMemberIdsAsync(req.GroupId)).Where(id => id != me));
    }

    private async Task HandleRequestsAsync(ClientSession s, Packet p)
    {
        var req = TryParse<GroupIdRequest>(p);
        if (req == null || await _groups.GetRoleAsync(req.GroupId, s.UserId!.Value) < GroupRoles.Admin)
        {
            await s.SendAsync(Packet.FromObject(p.Command,
                new GroupRequestsResponse { Success = false, Message = "Chỉ quản trị viên mới xem được yêu cầu." }));
            return;
        }

        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupRequestsResponse { Success = true, Requests = await _groups.GetPendingAsync(req.GroupId) }));
    }

    private async Task HandleRespondAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<GroupRespondRequest>(p);
        if (req == null || await _groups.GetRoleAsync(req.GroupId, me) < GroupRoles.Admin)
        { await Reply(s, p.Command, false, "Chỉ quản trị viên mới có quyền này."); return; }

        var r = await _groups.GetRequestAsync(req.RequestId);
        if (r == null || r.GroupId != req.GroupId || r.Status != 0)
        { await Reply(s, p.Command, false, "Yêu cầu không còn hiệu lực."); return; }

        var group = await _groups.GetAsync(req.GroupId);
        var existing = await _groups.GetMemberIdsAsync(req.GroupId);

        if (req.Approve)
        {
            if (existing.Count + 1 > GroupLimits.MaxMembers)
            { await Reply(s, p.Command, false, $"Nhóm tối đa {GroupLimits.MaxMembers} thành viên."); return; }
            await _groups.AddMembersAsync(req.GroupId, new[] { r.UserId });
        }
        await _groups.ResolveRequestAsync(req.RequestId, req.Approve ? 1 : 2);

        await s.SendAsync(Packet.FromObject(p.Command,
            new GroupResponse { Success = true, Group = await _groups.GetDtoAsync(req.GroupId, me) }));

        if (req.Approve)
            await NotifyAsync(req.GroupId, "created", $"Bạn đã được thêm vào nhóm \"{group?.Name}\".", new[] { r.UserId });
        await NotifyAsync(req.GroupId, "updated", "", existing.Where(id => id != me));
    }

    // ----------------------------------------------------------------- HELPERS
    /// <summary>Gui thong bao nhom cho tung nguoi, MOI NGUOI nhan 1 GroupDto rieng (vai tro, chua doc cua ho).</summary>
    private async Task NotifyAsync(int groupId, string kind, string message, IEnumerable<int> userIds)
    {
        foreach (int uid in userIds.Distinct().ToList())
        {
            if (!_host.Sessions.IsOnline(uid)) continue;
            var dto = await _groups.GetDtoAsync(groupId, uid);
            if (dto == null) continue;
            await _host.Sessions.SendToUserAsync(uid, Packet.FromObject(CommandCodes.Group_Notify,
                new GroupNotifyDto { Kind = kind, GroupId = groupId, Group = dto, Message = message }));
        }
    }

    private async Task PushToMembersAsync(int groupId, int exceptUserId, Packet packet)
    {
        foreach (int uid in await _groups.GetMemberIdsAsync(groupId))
            if (uid != exceptUserId) await _host.Sessions.SendToUserAsync(uid, packet);
    }

    private static Task Ack(ClientSession s, GroupSendDto req, long messageId, int status, string? error)
        => s.SendAsync(Packet.FromObject(CommandCodes.Chat_Status, new ChatStatusDto
        {
            TempId = req.TempId, MessageId = messageId, PeerUserId = -req.GroupId, Status = status, Error = error
        }));

    private static Task Reply(ClientSession s, ushort command, bool success, string message)
        => s.SendAsync(Packet.FromObject(command, new GroupResponse { Success = success, Message = message }));

    private static Task ReplySimple(ClientSession s, ushort command, bool success, string message)
        => s.SendAsync(Packet.FromObject(command, new SimpleResponse { Success = success, Message = message }));

    private static Task ReplyReaction(ClientSession s, ushort command, bool success, string message)
        => s.SendAsync(Packet.FromObject(command, new ChatReactionDto { Success = success, Message = message }));

    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }
}
