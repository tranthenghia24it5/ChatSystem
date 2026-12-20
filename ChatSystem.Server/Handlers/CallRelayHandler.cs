using System;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;
using Newtonsoft.Json;

namespace ChatSystem.Server.Handlers;

/// <summary>
/// Bao hieu cuoc goi tren socket chinh.
///  Call_Request  (nguoi goi):  invite (goi 1-1 / goi nhom / tham gia cuoc goi nhom dang dien ra), cancel, end (roi cuoc goi).
///  Call_Response (nguoi nhan): accept (nghe / tham gia), reject (tu choi), busy (dang ban), end.
/// Khi du 2 nguoi Server gui "ready" kem MediaToken + MediaPort de moi nguoi mo socket media rieng.
/// </summary>
public sealed class CallRelayHandler
{
    private readonly CallManager _calls;
    private readonly FriendRepository _friends;
    private readonly GroupRepository _groups;   // ten hien thi + thanh vien nhom
    private readonly TcpServerHost _host;

    public CallRelayHandler(CallManager calls, FriendRepository friends, GroupRepository groups, TcpServerHost host)
    {
        _calls = calls;
        _friends = friends;
        _groups = groups;
        _host = host;
    }

    public void RegisterRoutes()
    {
        _host.Router.Register(CommandCodes.Call_Request, HandleRequestAsync);
        _host.Router.Register(CommandCodes.Call_Response, HandleResponseAsync);
    }

    // --------------------------------------------------------------- NGUOI GOI
    private async Task HandleRequestAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var sig = TryParse(p);
        if (sig == null) return;

        switch (sig.Action)
        {
            case CallActions.Invite:
                if (sig.GroupId > 0) await InviteGroupAsync(s, me, sig);
                else await InviteDirectAsync(s, me, sig);
                break;

            case CallActions.Cancel:
            case CallActions.End:
            {
                var call = FindCall(sig, me);
                if (call == null) return;
                bool joined = call.Participants.TryGetValue(me, out var part) && part.Joined;
                await _calls.LeaveAsync(call, me, joined ? CallEnd.End : CallEnd.Reject);
                break;
            }
        }
    }

    private async Task InviteDirectAsync(ClientSession s, int me, CallSignalDto sig)
    {
        int callee = sig.PeerUserId;

        if (callee == me || !await _friends.AreFriendsAsync(me, callee))
        { await ReplyAsync(s, CallActions.Error, sig, "Chỉ gọi được cho bạn bè của bạn."); return; }

        if (!_host.Sessions.IsOnline(callee))
        { await ReplyAsync(s, CallActions.Offline, sig, "Người này hiện không trực tuyến."); return; }

        string callerName = await _groups.GetDisplayNameAsync(me);
        string calleeName = await _groups.GetDisplayNameAsync(callee);

        var call = _calls.TryCreateDirect(me, callerName, callee, calleeName, sig.Video, out string? error);
        if (call == null)
        { await ReplyAsync(s, CallActions.Busy, sig, error ?? "Máy bận."); return; }

        _host.Log.Info($"Cuộc gọi {(sig.Video ? "video" : "thoại")}: {callerName} đang gọi {calleeName}.");

        await _calls.SendAsync(me, CallManager.Signal(call, CallActions.Ringing, callee, calleeName, ""));
        await _calls.SendAsync(callee, CallManager.Signal(call, CallActions.Invite, me, callerName, ""));
        _calls.StartRingTimeout(call);
    }

    /// <summary>Goi nhom: neu nhom DANG co cuoc goi thi tham gia, nguoc lai moi cac thanh vien dang online.</summary>
    private async Task InviteGroupAsync(ClientSession s, int me, CallSignalDto sig)
    {
        int groupId = sig.GroupId;
        if (!await _groups.IsMemberAsync(groupId, me))
        { await ReplyAsync(s, CallActions.Error, sig, "Bạn không ở trong nhóm này."); return; }

        string myName = await _groups.GetDisplayNameAsync(me);

        // ---- Tham gia cuoc goi nhom dang dien ra ----
        var existing = _calls.FindByGroup(groupId);
        if (existing != null)
        {
            if (!await _calls.JoinAsync(existing, me, myName))
                await ReplyAsync(s, CallActions.Busy, sig, "Bạn đang trong một cuộc gọi.");
            return;
        }

        // ---- Bat dau cuoc goi moi ----
        var group = await _groups.GetAsync(groupId);
        var members = await _groups.GetMembersAsync(groupId);
        var invitees = members
            .Where(m => m.UserId != me && _host.Sessions.IsOnline(m.UserId) && !_calls.IsBusy(m.UserId))
            .Select(m => (m.UserId, m.DisplayName)).ToList();

        var call = _calls.TryCreateGroup(me, myName, groupId, group?.Name ?? sig.GroupName, invitees, sig.Video, out string? error);
        if (call == null)
        { await ReplyAsync(s, CallActions.Offline, sig, error ?? "Không thể bắt đầu cuộc gọi nhóm."); return; }

        _host.Log.Info($"Cuộc gọi nhóm {(sig.Video ? "video" : "thoại")}: {myName} gọi nhóm \"{call.GroupName}\" ({call.Participants.Count - 1} người được mời).");

        await _calls.SendAsync(me, CallManager.Signal(call, CallActions.Ringing, me, myName, ""));
        foreach (var p in call.Participants.Values.Where(x => x.UserId != me))
            await _calls.SendAsync(p.UserId, CallManager.Signal(call, CallActions.Invite, me, myName, ""));
        _calls.StartRingTimeout(call);
    }

    // -------------------------------------------------------------- NGUOI NHAN
    private async Task HandleResponseAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var sig = TryParse(p);
        if (sig == null) return;

        var call = FindCall(sig, me);
        if (call == null) return;

        switch (sig.Action)
        {
            case CallActions.Accept:
                await _calls.JoinAsync(call, me, call.Participants.TryGetValue(me, out var pt) ? pt.Name : "");
                break;

            case CallActions.Reject:
                await _calls.DeclineAsync(call, me, CallEnd.Reject);
                break;

            case CallActions.Busy:
                await _calls.DeclineAsync(call, me, CallEnd.Busy);
                break;

            case CallActions.End:
            {
                bool joined = call.Participants.TryGetValue(me, out var part) && part.Joined;
                await _calls.LeaveAsync(call, me, joined ? CallEnd.End : CallEnd.Reject);
                break;
            }
        }
    }

    // ----------------------------------------------------------------- HELPERS
    /// <summary>Cuoc goi theo CallId, va 'me' phai la 1 trong nhung nguoi tham gia / duoc moi.</summary>
    private CallSession? FindCall(CallSignalDto sig, int me)
    {
        if (!Guid.TryParseExact(sig.CallId, "N", out var id)) return null;
        var call = _calls.Get(id);
        return call != null && call.Participants.ContainsKey(me) ? call : null;
    }

    private static Task ReplyAsync(ClientSession s, string action, CallSignalDto req, string message)
        => s.SendAsync(Packet.FromObject(CommandCodes.Call_Response, new CallSignalDto
        {
            Action = action, CallId = req.CallId, PeerUserId = req.PeerUserId, GroupId = req.GroupId,
            Video = req.Video, Message = message
        }));

    private static CallSignalDto? TryParse(Packet p)
    {
        try { return p.GetObject<CallSignalDto>(); }
        catch (JsonException) { return null; }
    }
}
