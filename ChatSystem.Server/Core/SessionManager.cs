using System.Collections.Concurrent;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Server.Core;

/// <summary>Quan ly tat ca session dang ket noi va anh xa UserId -> session dang online.</summary>
public sealed class SessionManager
{
    private readonly ConcurrentDictionary<Guid, ClientSession> _all = new();
    private readonly ConcurrentDictionary<int, ClientSession> _byUser = new();

    public int ConnectionCount => _all.Count;
    public int OnlineUserCount => _byUser.Count;

    public void Add(ClientSession s) => _all[s.SessionId] = s;

    public void Remove(ClientSession s)
    {
        _all.TryRemove(s.SessionId, out _);
        // Chi go anh xa neu van tro dung session nay (tranh xoa nham session dang nhap moi hon)
        if (s.UserId is int uid)
            _byUser.TryRemove(new KeyValuePair<int, ClientSession>(uid, s));
    }

    /// <summary>
    /// Gan session cho user sau khi dang nhap. Neu user dang online o noi khac,
    /// session cu bi kick (moi tai khoan chi 1 phien). Tra ve true neu co kick phien cu.
    /// </summary>
    public bool BindUser(ClientSession s, int userId, string username)
    {
        s.SetUser(userId, username);
        bool replaced = false;
        if (_byUser.TryGetValue(userId, out var old) && !ReferenceEquals(old, s))
        {
            replaced = true;
            _ = old.KickAsync("Tài khoản được đăng nhập ở nơi khác.");
        }
        _byUser[userId] = s;
        return replaced;
    }

    public bool TryGetByUserId(int userId, out ClientSession? session)
    {
        bool ok = _byUser.TryGetValue(userId, out var s) && !s.IsClosed;
        session = ok ? s : null;
        return ok;
    }

    public bool IsOnline(int userId) => TryGetByUserId(userId, out _);

    public List<ClientSession> Snapshot() => _all.Values.ToList();

    public async Task<bool> SendToUserAsync(int userId, Packet packet)
        => TryGetByUserId(userId, out var s) && await s!.SendAsync(packet).ConfigureAwait(false);

    /// <summary>Gui cho tat ca session da dang nhap (dung cho System Broadcast).</summary>
    public Task BroadcastAsync(Packet packet, Func<ClientSession, bool>? filter = null)
    {
        var targets = _byUser.Values.Where(s => !s.IsClosed && (filter == null || filter(s)));
        return Task.WhenAll(targets.Select(s => s.SendAsync(packet)));
    }
}