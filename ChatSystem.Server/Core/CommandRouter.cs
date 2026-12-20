using ChatSystem.Shared.Protocol;

namespace ChatSystem.Server.Core;

public delegate Task CommandHandler(ClientSession session, Packet packet);

/// <summary>
/// Bang dinh tuyen: Command Code -> handler. Dang ky TOAN BO handler truoc khi
/// Start server (sau do chi doc nen Dictionary an toan da luong).
/// Loi trong handler duoc bat, khong lam chet session/server.
/// </summary>
public sealed class CommandRouter
{
    private sealed record Route(CommandHandler Handler, bool RequireAuth);

    private readonly Dictionary<ushort, Route> _routes = new();
    private readonly ServerLog _log;

    public CommandRouter(ServerLog log) => _log = log;

    /// <param name="requireAuth">false cho Auth_Register / Auth_Login; con lai nen de true.</param>
    public void Register(ushort command, CommandHandler handler, bool requireAuth = true)
        => _routes[command] = new Route(handler, requireAuth);

    public async Task DispatchAsync(ClientSession session, Packet packet)
    {
        if (!_routes.TryGetValue(packet.Command, out var route))
        {
            _log.Warn($"[{session.Describe()}] Lenh khong ho tro: 0x{packet.Command:X4}");
            await SendError(session, "UNKNOWN_COMMAND", $"Lệnh 0x{packet.Command:X4} không được hỗ trợ.");
            return;
        }

        if (route.RequireAuth && !session.IsAuthenticated)
        {
            _log.Warn($"[{session.Describe()}] Gui lenh 0x{packet.Command:X4} khi chua dang nhap.");
            await SendError(session, "UNAUTHORIZED", "Bạn cần đăng nhập trước.");
            return;
        }

        try
        {
            await route.Handler(session, packet).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.Error($"[{session.Describe()}] Handler 0x{packet.Command:X4} loi: {ex}");
            await SendError(session, "SERVER_ERROR", "Lỗi xử lý phía máy chủ.");
        }
    }

    private static Task SendError(ClientSession s, string code, string message)
        => s.SendAsync(Packet.FromObject(CommandCodes.Error, new { code, message }));
}