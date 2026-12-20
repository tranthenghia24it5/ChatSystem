using ChatSystem.Client.Network;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Helpers;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Client.Services;

public sealed class AuthService
{
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(10);
    private readonly TcpChatClient _client;
    private readonly ClientConfig _config;

    public AuthService(TcpChatClient client, ClientConfig config)
    {
        _client = client;
        _config = config;
    }

    public Task<AuthResponse> LoginAsync(string username, string password)
        => CallAsync(CommandCodes.Auth_Login, new LoginRequest
        {
            Username = username,
            PasswordHash = PasswordHasher.Sha256Hex(password)
        });

    public Task<AuthResponse> RegisterAsync(string username, string password, string displayName)
        => CallAsync(CommandCodes.Auth_Register, new RegisterRequest
        {
            Username = username,
            PasswordHash = PasswordHasher.Sha256Hex(password),
            DisplayName = displayName
        });

    public async Task LogoutAsync()
    {
        if (!_client.IsConnected) return;
        try { await CallAsync(CommandCodes.Auth_Logout, new { }); }
        catch { /* mat ket noi luc dang xuat: bo qua */ }
        finally { _client.Disconnect(); }
    }

    private async Task<AuthResponse> CallAsync(ushort command, object request)
    {
        if (!_client.IsConnected)
            await _client.ConnectAsync(_config.Host, _config.Port);

        Packet reply = await _client.RequestAsync(Packet.FromObject(command, request), command, ReplyTimeout);
        return reply.GetObject<AuthResponse>()
               ?? new AuthResponse { Success = false, Message = "Phản hồi từ máy chủ không hợp lệ." };
    }
}