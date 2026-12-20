using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Server.Services;

public enum CallState { Ringing, Active }

public enum CallEnd { Cancel, Reject, Busy, Timeout, End, Disconnect }

/// <summary>Mot ket noi media (socket rieng) cua 1 nguoi trong cuoc goi.</summary>
public sealed class MediaConnection
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _closed;

    public MediaConnection(TcpClient tcp)
    {
        _tcp = tcp;
        _stream = tcp.GetStream();
    }

    public NetworkStream Stream => _stream;
    public bool IsClosed => Volatile.Read(ref _closed) == 1;

    /// <summary>
    /// Gui 1 frame. dropIfBusy (hinh anh): neu dang gui frame truoc thi BO frame nay de do tre khong tich lai.
    /// Am thanh luon cho den luot nhung toi da 2 giay (qua han coi nhu mat ket noi).
    /// </summary>
    public async Task<bool> SendAsync(Packet packet, bool dropIfBusy)
    {
        if (IsClosed) return false;

        bool locked = dropIfBusy
            ? await _writeLock.WaitAsync(0).ConfigureAwait(false)
            : await _writeLock.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        if (!locked) return false;

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            byte[] data = PacketHelper.Pack(packet);
            await _stream.WriteAsync(data, cts.Token).ConfigureAwait(false);
            await _stream.FlushAsync(cts.Token).ConfigureAwait(false);
            return true;
        }
        catch
        {
            Close();
            return false;
        }
        finally { _writeLock.Release(); }
    }

    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        try { _stream.Close(); } catch { }
        try { _tcp.Close(); } catch { }
    }
}

/// <summary>1 nguoi trong cuoc goi: duoc moi (Joined = false, dang do chuong) hoac da vao (Joined = true).</summary>
public sealed class CallParticipant
{
    public int UserId { get; init; }
    public string Name { get; init; } = "";
    public bool Joined { get; set; }
    public Guid Token { get; } = Guid.NewGuid();
    public MediaConnection? Media { get; set; }
}

/// <summary>
/// Cuoc goi 1-1 (DirectPeerId) hoac cuoc goi nhom (GroupId). Dang do chuong cho den khi co it nhat 2 nguoi trong cuoc goi,
/// sau do Active. Cuoc goi nhom tiep tuc cho den khi con duoi 2 nguoi.
/// </summary>
public sealed class CallSession
{
    public Guid Id { get; } = Guid.NewGuid();
    public int StarterId { get; init; }
    public string StarterName { get; init; } = "";
    public int DirectPeerId { get; init; }             // 1-1: nguoi nhan
    public string DirectPeerName { get; init; } = "";
    public int GroupId { get; init; }                  // > 0: cuoc goi nhom
    public string GroupName { get; init; } = "";
    public bool Video { get; init; }

    public CallState State { get; set; } = CallState.Ringing;
    public DateTime CreatedAt { get; } = DateTime.UtcNow;
    public DateTime? AnsweredAt { get; set; }          // thoi diem co du 2 nguoi
    public CancellationTokenSource? RingTimer { get; set; }

    public ConcurrentDictionary<int, CallParticipant> Participants { get; } = new();

    public bool IsGroup => GroupId > 0;
    public int JoinedCount => Participants.Values.Count(p => p.Joined);
    public CallParticipant? FindByToken(Guid token) => Participants.Values.FirstOrDefault(p => p.Token == token);
    public MediaConnection? MediaOf(int userId) => Participants.TryGetValue(userId, out var p) ? p.Media : null;
}

/// <summary>
/// Quan ly cac cuoc goi: tao / vao / roi / ket thuc, danh dau ban, bao hieu cho cac ben, don dep socket media,
/// ghi nhat ky vao khung chat khi ket thuc. Moi nguoi toi da 1 cuoc goi tai 1 thoi diem.
/// </summary>
public sealed class CallManager
{
    private const int RingSeconds = 40;

    private readonly TcpServerHost _host;
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<Guid, CallSession> _calls = new();
    private readonly ConcurrentDictionary<int, Guid> _byUser = new();

    public int MediaPort { get; set; }

    /// <summary>Ghi tin "Cuoc goi ..." vao khung chat khi ket thuc (gan trong Bootstrap).</summary>
    public CallLogService? CallLog { get; set; }

    /// <summary>Phat khi so cuoc goi thay doi (thread nen).</summary>
    public event Action? Changed;

    public CallManager(TcpServerHost host, int mediaPort)
    {
        _host = host;
        MediaPort = mediaPort;
    }

    public int ActiveCount => _calls.Values.Count(c => c.State == CallState.Active);
    public int RingingCount => _calls.Values.Count(c => c.State == CallState.Ringing);

    public CallSession? Get(Guid id) => _calls.TryGetValue(id, out var c) ? c : null;
    public CallSession? GetByUser(int userId) => _byUser.TryGetValue(userId, out var id) ? Get(id) : null;
    public CallSession? FindByGroup(int groupId) => _calls.Values.FirstOrDefault(c => c.GroupId == groupId);
    public bool IsBusy(int userId) => _byUser.ContainsKey(userId);

    // ================================================================= TAO
    /// <summary>Cuoc goi 1-1. null + error neu 1 trong hai ben dang ban.</summary>
    public CallSession? TryCreateDirect(int callerId, string callerName, int calleeId, string calleeName,
        bool video, out string? error)
    {
        lock (_gate)
        {
            if (_byUser.ContainsKey(callerId)) { error = "Bạn đang trong một cuộc gọi khác."; return null; }
            if (_byUser.ContainsKey(calleeId)) { error = "Máy bận."; return null; }

            var call = new CallSession
            {
                StarterId = callerId, StarterName = callerName,
                DirectPeerId = calleeId, DirectPeerName = calleeName, Video = video
            };
            call.Participants[callerId] = new CallParticipant { UserId = callerId, Name = callerName, Joined = true };
            call.Participants[calleeId] = new CallParticipant { UserId = calleeId, Name = calleeName };
            Register(call);
            error = null;
            return call;
        }
    }

    /// <summary>Cuoc goi nhom: nguoi khoi xuong vao ngay, cac thanh vien con lai trong 'invitees' dang do chuong.</summary>
    public CallSession? TryCreateGroup(int starterId, string starterName, int groupId, string groupName,
        IEnumerable<(int Id, string Name)> invitees, bool video, out string? error)
    {
        lock (_gate)
        {
            if (_byUser.ContainsKey(starterId)) { error = "Bạn đang trong một cuộc gọi khác."; return null; }

            var call = new CallSession
            {
                StarterId = starterId, StarterName = starterName, GroupId = groupId, GroupName = groupName, Video = video
            };
            call.Participants[starterId] = new CallParticipant { UserId = starterId, Name = starterName, Joined = true };
            foreach (var (id, name) in invitees)
            {
                if (_byUser.ContainsKey(id)) continue;                // dang ban cuoc khac: khong goi
                call.Participants[id] = new CallParticipant { UserId = id, Name = name };
            }

            if (call.Participants.Count < 2) { error = "Chưa có thành viên nào trực tuyến để gọi."; return null; }
            Register(call);
            error = null;
            return call;
        }
    }

    private void Register(CallSession call)
    {
        _calls[call.Id] = call;
        foreach (int uid in call.Participants.Keys) _byUser[uid] = call.Id;
        Raise();
    }

    /// <summary>Het RingSeconds ma chua du nguoi vao thi huy nhung loi moi con treo.</summary>
    public void StartRingTimeout(CallSession call)
    {
        var cts = new CancellationTokenSource();
        call.RingTimer = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(RingSeconds), cts.Token).ConfigureAwait(false);
                await TimeoutAsync(call).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
        });
    }

    // ================================================================== VAO
    /// <summary>
    /// Nguoi nhan bam Nghe / Tham gia (nguoi chua co trong danh sach moi, vd vao cuoc goi nhom dang dien ra, se duoc them vao).
    /// Khi vua du 2 nguoi: Ready cho TAT CA nguoi dang vao; sau do moi nguoi vao them: Ready cho nguoi do + "joined" cho nhung nguoi khac.
    /// </summary>
    public async Task<bool> JoinAsync(CallSession call, int userId, string name)
    {
        bool becameActive = false;
        lock (_gate)
        {
            if (!_calls.ContainsKey(call.Id)) return false;
            if (_byUser.TryGetValue(userId, out var other) && other != call.Id) return false;   // dang trong cuoc goi khac

            if (!call.IsGroup && userId != call.DirectPeerId && userId != call.StarterId) return false;

            var p = call.Participants.GetOrAdd(userId, _ => new CallParticipant { UserId = userId, Name = name });
            if (p.Joined) return false;

            p.Joined = true;
            _byUser[userId] = call.Id;

            if (call.State == CallState.Ringing && call.JoinedCount >= 2)
            {
                call.State = CallState.Active;
                call.AnsweredAt = DateTime.UtcNow;
                becameActive = true;
                if (!call.IsGroup) { try { call.RingTimer?.Cancel(); } catch { } }
            }
        }
        Raise();

        if (becameActive)
        {
            string title = call.IsGroup ? "nhóm " + call.GroupName : call.StarterName + " ↔ " + call.DirectPeerName;
            _host.Log.Info("Cuộc gọi " + title + " bắt đầu.");
            foreach (var p in call.Participants.Values.Where(x => x.Joined))
                await SendReadyAsync(call, p);
        }
        else
        {
            var joiner = call.Participants[userId];
            await SendReadyAsync(call, joiner);
            foreach (var other in call.Participants.Values.Where(x => x.Joined && x.UserId != userId))
                await SendAsync(other.UserId, Signal(call, CallActions.Joined, userId, name, "", userId, name));
        }
        return true;
    }

    // ==================================================== RAI / TU CHOI / HUY
    /// <summary>Nguoi dung roi cuoc goi (cup may), hoac nguoi chua nghe tu choi / mat ket noi.</summary>
    public async Task LeaveAsync(CallSession call, int userId, CallEnd reason)
    {
        if (!call.Participants.TryGetValue(userId, out var p)) return;

        if (!p.Joined)
        {
            await DeclineAsync(call, userId, reason);
            return;
        }

        if (!call.IsGroup)
        {
            await FinishDirectAsync(call, userId, reason);
            return;
        }

        // ---- Cuoc goi nhom: chi nguoi nay roi, cuoc goi tiep tuc neu con >= 2 nguoi ----
        RemoveParticipant(call, p);
        foreach (var other in call.Participants.Values.Where(x => x.Joined))
            await SendAsync(other.UserId, Signal(call, CallActions.Left, userId, p.Name, "", userId, p.Name));

        if (call.State == CallState.Ringing || call.JoinedCount < 2)
            await FinishGroupAsync(call);
        else
            Raise();
    }

    /// <summary>Nguoi duoc moi (chua vao) tu choi / dang ban / mat ket noi.</summary>
    public async Task DeclineAsync(CallSession call, int userId, CallEnd reason)
    {
        if (!call.Participants.TryGetValue(userId, out var p) || p.Joined) return;

        if (!call.IsGroup)
        {
            await FinishDirectAsync(call, userId, reason == CallEnd.Disconnect ? CallEnd.Disconnect : reason);
            return;
        }

        RemoveParticipant(call, p);
        bool anyoneStillRinging = call.Participants.Values.Any(x => !x.Joined);
        if (call.JoinedCount < 2 && !anyoneStillRinging) await FinishGroupAsync(call);
    }

    /// <summary>Het gio do chuong.</summary>
    public async Task TimeoutAsync(CallSession call)
    {
        if (!_calls.ContainsKey(call.Id)) return;

        if (!call.IsGroup)
        {
            if (call.State == CallState.Ringing) await FinishDirectAsync(call, 0, CallEnd.Timeout);
            return;
        }

        // Nhom: nhung nguoi con chua vao thi nho, cuoc goi dang dien ra van tiep tuc
        foreach (var p in call.Participants.Values.Where(x => !x.Joined).ToList())
        {
            RemoveParticipant(call, p);
            await SendAsync(p.UserId, Signal(call, CallActions.Cancel, call.StarterId, call.StarterName, ""));
        }
        if (call.JoinedCount < 2) await FinishGroupAsync(call);
    }

    /// <summary>Ket noi chinh cua nguoi dung dut: dua ho ra khoi cuoc goi.</summary>
    public Task OnUserDisconnectedAsync(int userId)
    {
        var call = GetByUser(userId);
        return call == null ? Task.CompletedTask : LeaveAsync(call, userId, CallEnd.Disconnect);
    }

    // ===================================================== MEDIA
    /// <summary>Socket media xuat trinh Hello hop le: gan vao dung nguoi (phai da Joined va cuoc goi Active).</summary>
    public bool TryAttachMedia(Guid callId, Guid token, MediaConnection conn, out CallSession? call, out int userId)
    {
        call = Get(callId);
        userId = 0;
        if (call == null || call.State != CallState.Active) return false;

        var p = call.FindByToken(token);
        if (p == null || !p.Joined) return false;

        p.Media?.Close();
        p.Media = conn;
        userId = p.UserId;
        return true;
    }

    /// <summary>Socket media cua 1 nguoi dong: neu van la ket noi hien tai thi dua nguoi do ra khoi cuoc goi.</summary>
    public Task OnMediaClosedAsync(CallSession call, int userId, MediaConnection conn)
    {
        if (!ReferenceEquals(call.MediaOf(userId), conn)) return Task.CompletedTask;
        return LeaveAsync(call, userId, CallEnd.Disconnect);
    }

    // ================================================== KET THUC CUOC GOI
    private async Task FinishDirectAsync(CallSession call, int byUserId, CallEnd reason)
    {
        if (!RemoveSession(call)) return;

        bool wasRinging = call.State == CallState.Ringing;
        int caller = call.StarterId, callee = call.DirectPeerId;
        string kind = call.Video ? "video" : "thoại";
        string result;

        if (wasRinging)
        {
            _host.Log.Info($"Cuộc gọi {kind} {call.StarterName} → {call.DirectPeerName} kết thúc khi chưa nghe máy ({reason}).");
            switch (reason)
            {
                case CallEnd.Cancel:      // nguoi goi huy -> nguoi nhan thay "cuoc goi nho"
                    result = CallLogResults.Cancelled;
                    await SendAsync(callee, Signal(call, CallActions.Cancel, caller, call.StarterName, ""));
                    break;
                case CallEnd.Reject:
                    result = CallLogResults.Declined;
                    await SendAsync(caller, Signal(call, CallActions.Reject, callee, call.DirectPeerName, "Người nhận đã từ chối."));
                    break;
                case CallEnd.Busy:
                    result = CallLogResults.Busy;
                    await SendAsync(caller, Signal(call, CallActions.Busy, callee, call.DirectPeerName, "Máy bận."));
                    break;
                case CallEnd.Timeout:
                    result = CallLogResults.NoAnswer;
                    await SendAsync(caller, Signal(call, CallActions.Timeout, callee, call.DirectPeerName, "Không ai trả lời."));
                    await SendAsync(callee, Signal(call, CallActions.Cancel, caller, call.StarterName, ""));
                    break;
                default:                  // mat ket noi
                    if (byUserId == caller)
                    {
                        result = CallLogResults.Cancelled;
                        await SendAsync(callee, Signal(call, CallActions.Cancel, caller, call.StarterName, ""));
                    }
                    else
                    {
                        result = CallLogResults.NoAnswer;
                        await SendAsync(caller, Signal(call, CallActions.End, callee, call.DirectPeerName, "Người nhận mất kết nối."));
                    }
                    break;
            }
            await WriteLogAsync(call, result, 0);
            return;
        }

        int seconds = call.AnsweredAt is DateTime t ? (int)(DateTime.UtcNow - t).TotalSeconds : 0;
        _host.Log.Info($"Cuộc gọi {kind} {call.StarterName} ↔ {call.DirectPeerName} kết thúc sau {CallLogFormatter.Duration(seconds)}"
                       + (reason == CallEnd.Disconnect ? " (mất kết nối)." : "."));

        foreach (int uid in new[] { caller, callee })
        {
            if (uid == byUserId) continue;
            int peer = uid == caller ? callee : caller;
            await SendAsync(uid, Signal(call, CallActions.End, peer, uid == caller ? call.DirectPeerName : call.StarterName,
                reason == CallEnd.Disconnect ? "Đối phương mất kết nối." : "Cuộc gọi đã kết thúc."));
        }
        await WriteLogAsync(call, CallLogResults.Ended, seconds);
    }

    /// <summary>Cuoc goi nhom ket thuc (con duoi 2 nguoi). Nguoi con lai: da vao -> End, con dang do chuong -> Cancel.</summary>
    private async Task FinishGroupAsync(CallSession call)
    {
        if (!RemoveSession(call)) return;

        bool answered = call.AnsweredAt != null;
        int seconds = call.AnsweredAt is DateTime t ? (int)(DateTime.UtcNow - t).TotalSeconds : 0;
        _host.Log.Info($"Cuộc gọi nhóm \"{call.GroupName}\" kết thúc"
                       + (answered ? $" sau {CallLogFormatter.Duration(seconds)}." : " (không ai tham gia)."));

        foreach (var p in call.Participants.Values.ToList())
        {
            if (p.Joined)
                await SendAsync(p.UserId, answered
                    ? Signal(call, CallActions.End, call.StarterId, call.StarterName, "Mọi người đã rời cuộc gọi.")
                    : Signal(call, CallActions.Timeout, call.StarterId, call.StarterName, "Không ai tham gia cuộc gọi."));
            else
                await SendAsync(p.UserId, Signal(call, CallActions.Cancel, call.StarterId, call.StarterName, ""));
        }
        await WriteLogAsync(call, answered ? CallLogResults.Ended : CallLogResults.Missed, seconds);
    }

    /// <summary>Go cuoc goi khoi he thong (idempotent): false neu da bi go truoc do.</summary>
    private bool RemoveSession(CallSession call)
    {
        if (!_calls.TryRemove(call.Id, out _)) return false;
        foreach (var p in call.Participants.Values)
        {
            _byUser.TryRemove(new KeyValuePair<int, Guid>(p.UserId, call.Id));
            p.Media?.Close();
        }
        try { call.RingTimer?.Cancel(); } catch { }
        Raise();
        return true;
    }

    private void RemoveParticipant(CallSession call, CallParticipant p)
    {
        call.Participants.TryRemove(p.UserId, out _);
        _byUser.TryRemove(new KeyValuePair<int, Guid>(p.UserId, call.Id));
        p.Media?.Close();
        Raise();
    }

    private Task WriteLogAsync(CallSession call, string result, int seconds)
        => CallLog?.WriteAsync(call, result, seconds) ?? Task.CompletedTask;

    // ================================================================ BAO HIEU
    /// <summary>
    /// Dung 1 thong diep gui cho nguoi nhan: PeerUserId/PeerName la nguoi "doi dien" (1-1) hoac nguoi khoi xuong (nhom).
    /// </summary>
    public static CallSignalDto Signal(CallSession call, string action, int peerId, string peerName, string message,
        int participantId = 0, string participantName = "")
        => new()
        {
            Action = action, CallId = call.Id.ToString("N"), PeerUserId = peerId, PeerName = peerName,
            Video = call.Video, Message = message, GroupId = call.GroupId, GroupName = call.GroupName,
            ParticipantId = participantId, ParticipantName = participantName
        };

    /// <summary>invite / cancel di bang Call_Request, con lai Call_Response.</summary>
    public Task SendAsync(int userId, CallSignalDto signal)
    {
        ushort command = signal.Action is CallActions.Invite or CallActions.Cancel
            ? CommandCodes.Call_Request : CommandCodes.Call_Response;
        return _host.Sessions.SendToUserAsync(userId, Packet.FromObject(command, signal));
    }

    private Task SendReadyAsync(CallSession call, CallParticipant p)
    {
        var dto = Signal(call, CallActions.Ready, call.StarterId, call.StarterName, "");
        if (!call.IsGroup)
        {
            int peer = p.UserId == call.StarterId ? call.DirectPeerId : call.StarterId;
            dto.PeerUserId = peer;
            dto.PeerName = peer == call.StarterId ? call.StarterName : call.DirectPeerName;
        }
        dto.MediaToken = p.Token.ToString("N");
        dto.MediaPort = MediaPort;
        dto.Participants = call.Participants.Values
            .Where(x => x.Joined && x.UserId != p.UserId)
            .Select(x => new CallParticipantDto { UserId = x.UserId, Name = x.Name }).ToList();

        return _host.Sessions.SendToUserAsync(p.UserId, Packet.FromObject(CommandCodes.Call_Response, dto));
    }

    private void Raise()
    {
        try { Changed?.Invoke(); } catch { }
    }
}
