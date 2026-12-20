using System;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;
using Newtonsoft.Json;

namespace ChatSystem.Server.Handlers;

/// <summary>Tim nguoi dung, gui/chap nhan loi moi ket ban, danh sach ban be.</summary>
public sealed class FriendHandler
{
    private const int MaxNicknameLength = 50;

    private readonly FriendRepository _friends;
    private readonly TcpServerHost _host;

    public FriendHandler(FriendRepository friends, TcpServerHost host)
    {
        _friends = friends;
        _host = host;
    }

    public void RegisterRoutes()
    {
        _host.Router.Register(CommandCodes.Friend_Search, HandleSearchAsync);
        _host.Router.Register(CommandCodes.Friend_Request, HandleRequestAsync);
        _host.Router.Register(CommandCodes.Friend_Respond, HandleRespondAsync);
        _host.Router.Register(CommandCodes.Friend_List, HandleListAsync);
        _host.Router.Register(CommandCodes.Friend_SetNickname, HandleNicknameAsync);
    }

    // ------------------------------------------------------------------ SEARCH
    private async Task HandleSearchAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<FriendSearchRequest>(p);
        string keyword = (req?.Keyword ?? "").Trim();

        if (keyword.Length == 0 || keyword.Length > 50)
        {
            await s.SendAsync(Packet.FromObject(p.Command,
                new FriendSearchResponse { Success = false, Message = "Nhập từ khóa tìm kiếm (tối đa 50 ký tự)." }));
            return;
        }

        var users = await _friends.SearchAsync(me, keyword);
        foreach (var u in users) u.IsOnline = _host.Sessions.IsOnline(u.UserId);

        await s.SendAsync(Packet.FromObject(p.Command,
            new FriendSearchResponse { Success = true, Users = users }));
    }

    // ----------------------------------------------------------------- REQUEST
    private async Task HandleRequestAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<FriendRequestRequest>(p);
        if (req == null) { await Reply(s, p.Command, false, "Dữ liệu không hợp lệ."); return; }

        int target = req.TargetUserId;
        if (target == me || !await _friends.UserActiveAsync(target))
        { await Reply(s, p.Command, false, "Người dùng không tồn tại."); return; }

        var (outgoing, incoming) = await _friends.GetRelationAsync(me, target);

        if (outgoing == 1) { await Reply(s, p.Command, false, "Hai bạn đã là bạn bè."); return; }
        if (outgoing == 0) { await Reply(s, p.Command, false, "Bạn đã gửi lời mời trước đó."); return; }
        if (outgoing == 2 || incoming == 2) { await Reply(s, p.Command, false, "Không thể gửi lời mời cho người này."); return; }

        if (incoming == 0)
        {
            // Ho da moi minh truoc -> tu dong chap nhan
            if (await _friends.AcceptAsync(me, target))
            {
                await Notify(target, "accepted", me);
                _host.Log.Info($"{s.Username} và user #{target} đã trở thành bạn bè.");
                await Reply(s, p.Command, true, "Hai bạn đã trở thành bạn bè.");
            }
            else await Reply(s, p.Command, false, "Không thể xử lý yêu cầu, hãy thử lại.");
            return;
        }

        await _friends.CreateRequestAsync(me, target);
        await Notify(target, "request", me);
        _host.Log.Info($"{s.Username} gửi lời mời kết bạn tới user #{target}.");
        await Reply(s, p.Command, true, "Đã gửi lời mời kết bạn.");
    }

    // ----------------------------------------------------------------- RESPOND
    private async Task HandleRespondAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<FriendRespondRequest>(p);
        if (req == null) { await Reply(s, p.Command, false, "Dữ liệu không hợp lệ."); return; }

        if (req.Accept)
        {
            if (await _friends.AcceptAsync(me, req.FromUserId))
            {
                await Notify(req.FromUserId, "accepted", me);
                _host.Log.Info($"{s.Username} chấp nhận lời mời của user #{req.FromUserId}.");
                await Reply(s, p.Command, true, "Hai bạn đã trở thành bạn bè.");
            }
            else await Reply(s, p.Command, false, "Lời mời không còn tồn tại.");
        }
        else
        {
            bool ok = await _friends.RejectAsync(me, req.FromUserId);
            await Reply(s, p.Command, ok, ok ? "Đã từ chối lời mời." : "Lời mời không còn tồn tại.");
        }
    }

    // -------------------------------------------------------------------- LIST
    private async Task HandleListAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var friends = await _friends.GetFriendsAsync(me);
        foreach (var f in friends) f.IsOnline = _host.Sessions.IsOnline(f.UserId);
        var pending = await _friends.GetPendingAsync(me);

        await s.SendAsync(Packet.FromObject(p.Command,
            new FriendListResponse { Success = true, Friends = friends, PendingRequests = pending }));
    }

    // ---------------------------------------------------------------- NICKNAME
    /// <summary>Dat / xoa biet danh cho 1 nguoi ban. Luu rieng cho nguoi dat nen chi minh thay.</summary>
    private async Task HandleNicknameAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<FriendNicknameRequest>(p);
        if (req == null) { await Reply(s, p.Command, false, "Dữ liệu không hợp lệ."); return; }

        string nickname = (req.Nickname ?? "").Trim();
        if (nickname.Length > MaxNicknameLength)
        { await Reply(s, p.Command, false, $"Biệt danh tối đa {MaxNicknameLength} ký tự."); return; }

        if (!await _friends.AreFriendsAsync(me, req.FriendUserId))
        { await Reply(s, p.Command, false, "Hai bạn chưa là bạn bè."); return; }

        await _friends.SetNicknameAsync(me, req.FriendUserId, nickname.Length == 0 ? null : nickname);
        await Reply(s, p.Command, true, nickname.Length == 0 ? "Đã xóa biệt danh." : "Đã lưu biệt danh.");
    }

    // ----------------------------------------------------------------- HELPERS
    private Task Notify(int toUserId, string kind, int aboutUserId)
        => _host.Sessions.SendToUserAsync(toUserId,
            Packet.FromObject(CommandCodes.Friend_Notify, new FriendNotifyDto { Kind = kind, UserId = aboutUserId }));

    private static Task Reply(ClientSession s, ushort command, bool success, string message)
        => s.SendAsync(Packet.FromObject(command, new SimpleResponse { Success = success, Message = message }));

    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }
}