using System.Net;
using System.Net.Sockets;

namespace ChatSystem.Server.Core;

/// <summary>
/// Diem vao tang mang cua Server: mo TcpListener, accept loop, moi client
/// duoc boc thanh ClientSession va chay read loop doc lap (fire-and-forget Task).
/// </summary>
public sealed class TcpServerHost
{
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;

    public ServerLog Log { get; }
    public SessionManager Sessions { get; } = new();
    public BandwidthMonitor Bandwidth { get; } = new();
    public CommandRouter Router { get; }

    public bool IsRunning { get; private set; }
    public int MaxConnections { get; set; } = 1000;

    /// <summary>Hai event nay phat tren thread pool -> UI phai Dispatcher.Invoke.</summary>
    public event Action<ClientSession>? SessionConnected;
    public event Action<ClientSession>? SessionDisconnected;

    public TcpServerHost(ServerLog log)
    {
        Log = log;
        Router = new CommandRouter(log);
    }

    public void Start(int port, IPAddress? bindAddress = null)
    {
        if (IsRunning) throw new InvalidOperationException("Server đang chạy.");

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(bindAddress ?? IPAddress.Any, port);
        _listener.Start(backlog: 100);

        Bandwidth.Start();
        IsRunning = true;
        Log.SocketEvent($"Server lắng nghe tại {bindAddress ?? IPAddress.Any}:{port}");

        _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        IsRunning = false;

        _cts!.Cancel();
        _listener!.Stop();
        try { if (_acceptTask != null) await _acceptTask.ConfigureAwait(false); } catch { }

        foreach (var s in Sessions.Snapshot()) s.Close();
        Bandwidth.Stop();
        Log.SocketEvent("Server đã dừng.");
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await _listener!.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                if (ct.IsCancellationRequested) break;
                Log.Error($"Accept loi: {ex.Message}");
                await Task.Delay(100, CancellationToken.None).ConfigureAwait(false);
                continue;
            }

            if (Sessions.ConnectionCount >= MaxConnections)
            {
                Log.Warn("Vuot MaxConnections, tu choi ket noi moi.");
                tcp.Close();
                continue;
            }

            _ = HandleClientAsync(tcp); // khong await: accept tiep client ke
        }
    }

    private async Task HandleClientAsync(TcpClient tcp)
    {
        ClientSession? session = null;
        try
        {
            session = new ClientSession(tcp, Router, Bandwidth, Log);
            Sessions.Add(session);
            Log.SocketEvent($"Client kết nối: {session.ClientIp}:{session.ClientPort}");
            SessionConnected?.Invoke(session);

            await session.RunAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Error($"HandleClient loi: {ex}");
        }
        finally
        {
            if (session != null)
            {
                session.Close();
                Sessions.Remove(session);
                Log.SocketEvent($"Client ngắt kết nối: {session.Describe()}");
                try { SessionDisconnected?.Invoke(session); } catch { }
            }
            else
            {
                tcp.Close();
            }
        }
    }
}