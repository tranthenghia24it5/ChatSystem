using System.IO;
using System.Net;
using System.Net.Sockets;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Server.Core;

/// <summary>
/// 1 TcpClient = 1 ClientSession. Chay read loop rieng, moi packet nhan duoc
/// duoc chuyen cho CommandRouter. Moi thao tac gui di di qua SendAsync
/// (co writeLock nen nhieu luong gui cung luc khong bi tron frame).
/// </summary>
public sealed class ClientSession
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly CommandRouter _router;
    private readonly BandwidthMonitor _bandwidth;
    private readonly ServerLog _log;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private int _closed;

    // --- Thong tin hien thi tren DataGrid cua Admin ---
    public Guid SessionId { get; } = Guid.NewGuid();
    public string ClientIp { get; }
    public int ClientPort { get; }
    public DateTime ConnectedAt { get; } = DateTime.Now;

    public int? UserId { get; private set; }
    public string? Username { get; private set; }
    public bool IsAuthenticated => UserId.HasValue;
    public bool IsClosed => Volatile.Read(ref _closed) == 1;
    public string Status => IsClosed ? "Closed" : IsAuthenticated ? "Authenticated" : "Connected";

    public ClientSession(TcpClient client, CommandRouter router, BandwidthMonitor bandwidth, ServerLog log)
    {
        _client = client;
        _router = router;
        _bandwidth = bandwidth;
        _log = log;

        _client.NoDelay = true;                                   // tat Nagle: chat/call can do tre thap
        _client.LingerState = new LingerOption(true, 2);          // cho phep goi cuoi (ForceLogout) kip gui truoc khi dong
        _client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);

        _stream = client.GetStream();
        var ep = (IPEndPoint?)client.Client.RemoteEndPoint;
        ClientIp = ep?.Address.ToString() ?? "unknown";
        ClientPort = ep?.Port ?? 0;
    }

    /// <summary>Goi boi SessionManager.BindUser sau khi dang nhap thanh cong.</summary>
    internal void SetUser(int userId, string username)
    {
        UserId = userId;
        Username = username;
    }

    /// <summary>Read loop: chay den khi client ngat, loi giao thuc, hoac Close().</summary>
    public async Task RunAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                Packet? packet = await PacketHelper.ReadFromStreamAsync(_stream, _cts.Token).ConfigureAwait(false);
                if (packet == null) break; // client dong ket noi sach se

                _bandwidth.AddDownload(PacketHelper.HeaderSize + packet.Payload.Length);
                await _router.DispatchAsync(this, packet).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (EndOfStreamException) { _log.Warn($"[{Describe()}] Ket noi dut giua chung goi tin."); }
        catch (InvalidDataException ex) { _log.Warn($"[{Describe()}] Goi tin sai dinh dang: {ex.Message}"); }
        catch (IOException ex) { _log.Warn($"[{Describe()}] Loi IO/ngat ket noi: {ex.Message}"); }
        catch (Exception ex) { _log.Error($"[{Describe()}] Loi khong mong doi: {ex}"); }
        finally { Close(); }
    }

    /// <summary>Gui 1 packet. Tra ve false neu session da dong / gui that bai.</summary>
    public async Task<bool> SendAsync(Packet packet)
    {
        if (IsClosed) return false;
        try
        {
            await PacketHelper.SendAsync(_stream, packet, _writeLock, _cts.Token).ConfigureAwait(false);
            _bandwidth.AddUpload(PacketHelper.HeaderSize + packet.Payload.Length);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException
                                      or OperationCanceledException or SocketException)
        {
            _log.Warn($"[{Describe()}] Gui that bai: {ex.Message}");
            Close();
            return false;
        }
    }

    /// <summary>Admin Force Kick: gui CMD_FORCE_LOGOUT (0x9999) roi dong socket.</summary>
    public async Task KickAsync(string reason = "Bạn đã bị quản trị viên ngắt kết nối.")
    {
        await SendAsync(Packet.FromObject(CommandCodes.Admin_ForceLogout, new { reason })).ConfigureAwait(false);
        Close();
    }

    /// <summary>Dong ket noi (idempotent, thread-safe).</summary>
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        try { _cts.Cancel(); } catch { }
        try { _stream.Close(); } catch { }
        try { _client.Close(); } catch { }
    }

    public string Describe() => Username != null ? $"{Username}@{ClientIp}:{ClientPort}" : $"{ClientIp}:{ClientPort}";
}