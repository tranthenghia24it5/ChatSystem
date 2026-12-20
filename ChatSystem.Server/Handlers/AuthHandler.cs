using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Helpers;
using ChatSystem.Shared.Protocol;
using MySqlConnector;
using Newtonsoft.Json;

namespace ChatSystem.Server.Handlers;

/// <summary>Dang ky / Dang nhap / Dang xuat. Response dung CUNG ma lenh voi request.</summary>
public sealed class AuthHandler
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LoginLockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly Regex UsernameRegex = new("^[a-zA-Z0-9_]{3,30}$", RegexOptions.Compiled);

    private readonly UserRepository _users;
    private readonly TcpServerHost _host;
    private readonly PresenceService _presence;
    private readonly ConcurrentDictionary<string, FailedLoginState> _failedLogins = new(StringComparer.Ordinal);

    private sealed record FailedLoginState(int Attempts, DateTime? LockedUntilUtc, DateTime LastAttemptUtc);

    public AuthHandler(UserRepository users, TcpServerHost host, PresenceService presence)
    {
        _users = users;
        _host = host;
        _presence = presence;
    }

    public void RegisterRoutes()
    {
        _host.Router.Register(CommandCodes.Auth_Register, HandleRegisterAsync, requireAuth: false);
        _host.Router.Register(CommandCodes.Auth_Login, HandleLoginAsync, requireAuth: false);
        _host.Router.Register(CommandCodes.Auth_Logout, HandleLogoutAsync, requireAuth: true);
        _host.SessionDisconnected += OnSessionDisconnected;
    }

    // ---------------------------------------------------------------- REGISTER
    private async Task HandleRegisterAsync(ClientSession s, Packet p)
    {
        var req = TryParse<RegisterRequest>(p);
        if (req == null) { await Reply(s, p.Command, Fail("Dữ liệu không hợp lệ.")); return; }

        string username = (req.Username ?? "").Trim();
        string displayName = (req.DisplayName ?? "").Trim();

        if (!UsernameRegex.IsMatch(username))
        { await Reply(s, p.Command, Fail("Tên đăng nhập gồm 3-30 ký tự: chữ, số hoặc dấu gạch dưới.")); return; }
        if (!PasswordHasher.IsValidHash(req.PasswordHash))
        { await Reply(s, p.Command, Fail("Mật khẩu không hợp lệ.")); return; }
        if (displayName.Length == 0) displayName = username;
        if (displayName.Length > 50)
        { await Reply(s, p.Command, Fail("Tên hiển thị tối đa 50 ký tự.")); return; }

        try
        {
            int id = await _users.CreateAsync(username, PasswordHasher.Hash(req.PasswordHash.ToLowerInvariant()), displayName);
            _host.Log.Info($"Đăng ký tài khoản mới: {username} (Id={id}) từ {s.ClientIp}");
            await Reply(s, p.Command, new AuthResponse
            {
                Success = true, Message = "Đăng ký thành công.",
                UserId = id, Username = username, DisplayName = displayName
            });
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            await Reply(s, p.Command, Fail("Tên đăng nhập đã tồn tại."));
        }
    }

    // ------------------------------------------------------------------- LOGIN
    private async Task HandleLoginAsync(ClientSession s, Packet p)
    {
        if (s.IsAuthenticated) { await Reply(s, p.Command, Fail("Bạn đã đăng nhập rồi.")); return; }

        var req = TryParse<LoginRequest>(p);
        if (req == null || !PasswordHasher.IsValidHash(req.PasswordHash))
        { await Reply(s, p.Command, Fail("Dữ liệu không hợp lệ.")); return; }

        string username = (req.Username ?? "").Trim();
        string failureKey = $"{s.ClientIp}|{username.ToLowerInvariant()}";
        RemoveExpiredLockouts();
        if (_failedLogins.TryGetValue(failureKey, out var failure)
            && failure.LockedUntilUtc is DateTime lockedUntil && lockedUntil > DateTime.UtcNow)
        {
            await Reply(s, p.Command, Fail($"Đăng nhập tạm khóa. Hãy thử lại sau {Math.Ceiling((lockedUntil - DateTime.UtcNow).TotalMinutes)} phút."));
            return;
        }

        var user = await _users.GetByUsernameAsync(username);

        // Cung 1 thong bao cho "khong ton tai" va "sai mat khau" (chong do user)
        if (user == null || !PasswordHasher.Verify(user.PasswordHash, req.PasswordHash.ToLowerInvariant()))
        {
            DateTime attemptedAt = DateTime.UtcNow;
            int fails = _failedLogins.AddOrUpdate(failureKey, new FailedLoginState(1, null, attemptedAt), (_, old) =>
            {
                int attempts = attemptedAt - old.LastAttemptUtc > LoginLockoutDuration
                    || old.LockedUntilUtc is DateTime until && until <= attemptedAt
                    ? 1
                    : old.Attempts + 1;
                return attempts >= MaxFailedLogins
                    ? new FailedLoginState(attempts, attemptedAt.Add(LoginLockoutDuration), attemptedAt)
                    : new FailedLoginState(attempts, null, attemptedAt);
            }).Attempts;
            _host.Log.Warn($"Đăng nhập thất bại '{username}' từ {s.ClientIp} (lần {fails}).");
            await Reply(s, p.Command, Fail(fails >= MaxFailedLogins
                ? $"Sai thông tin quá {MaxFailedLogins} lần. Hãy thử lại sau 15 phút."
                : "Sai tên đăng nhập hoặc mật khẩu."));
            return;
        }

        if (PasswordHasher.NeedsRehash(user.PasswordHash))
            await _users.SetPasswordHashAsync(user.Id, PasswordHasher.Hash(req.PasswordHash.ToLowerInvariant()));

        if (user.IsBanned != 0)
        {
            _host.Log.Warn($"Tài khoản bị khóa cố đăng nhập: {user.Username}");
            await Reply(s, p.Command, Fail("Tài khoản của bạn đã bị khóa."));
            return;
        }

        _failedLogins.TryRemove(failureKey, out _);
        bool replaced = _host.Sessions.BindUser(s, user.Id, user.Username); // kick phien cu neu co
        await _users.SetOnlineAsync(user.Id, true);
        _ = BroadcastPresenceAsync(user.Id, true);

        _host.Log.Info($"{user.Username} đăng nhập từ {s.ClientIp}" + (replaced ? " (đã ngắt phiên cũ)" : ""));
        await Reply(s, p.Command, new AuthResponse
        {
            Success = true, Message = "Đăng nhập thành công.",
            UserId = user.Id, Username = user.Username,
            DisplayName = user.DisplayName, Role = user.Role
        });
    }

    // ------------------------------------------------------------------ LOGOUT
    private async Task HandleLogoutAsync(ClientSession s, Packet p)
    {
        _host.Log.Info($"{s.Username} đăng xuất.");
        await Reply(s, p.Command, new AuthResponse { Success = true, Message = "Đã đăng xuất." });
        s.Close(); // OnSessionDisconnected se cap nhat Offline
    }

    // ------------------------------------------------- MAT KET NOI -> OFFLINE
    private void OnSessionDisconnected(ClientSession s)
    {
        if (s.UserId is not int uid) return;

        // User vua dang nhap o noi khac (phien cu bi kick) -> van dang online
        if (_host.Sessions.IsOnline(uid)) return;

        _ = Task.Run(async () =>
        {
            try
            {
                await _users.SetOnlineAsync(uid, false);
                _host.Log.Info($"{s.Username} đã offline.");
                await _presence.BroadcastAsync(uid, false);
            }
            catch (Exception ex) { _host.Log.Error($"SetOnline(false) lỗi: {ex.Message}"); }
        });
    }

    private async Task BroadcastPresenceAsync(int userId, bool online)
    {
        try { await _presence.BroadcastAsync(userId, online); }
        catch (Exception ex) { _host.Log.Error($"Broadcast presence loi: {ex.Message}"); }
    }

    // ----------------------------------------------------------------- HELPERS
    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }

    private void RemoveExpiredLockouts()
    {
        DateTime now = DateTime.UtcNow;
        foreach (var item in _failedLogins)
            if (now - item.Value.LastAttemptUtc > TimeSpan.FromHours(1))
                _failedLogins.TryRemove(item.Key, out _);
    }

    private static AuthResponse Fail(string message) => new() { Success = false, Message = message };

    private static Task Reply(ClientSession s, ushort command, AuthResponse r)
        => s.SendAsync(Packet.FromObject(command, r));
}