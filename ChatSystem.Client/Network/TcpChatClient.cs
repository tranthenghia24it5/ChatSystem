using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Client.Network;

public sealed class ServerErrorException : Exception
{
    public string Code { get; }
    public ServerErrorException(string code, string message) : base(message) => Code = code;
}

/// <summary>
/// Ket noi TCP chinh toi Server: read loop nen, gui co khoa, va co che
/// request/response (RequestAsync cho cho goi phan hoi cung ma lenh).
/// Cac event duoc phat tren THREAD NEN -> ViewModel phai tu marshal len UI thread.
/// </summary>
public sealed class TcpChatClient : IDisposable
{
    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<ushort, TaskCompletionSource<Packet>> _pending = new();

    public bool IsConnected => _stream != null && _tcp?.Connected == true;

    /// <summary>Goi tin KHONG phai phan hoi cua RequestAsync (tin nhan den, ForceLogout 0x9999...).</summary>
    public event Action<Packet>? PacketReceived;

    /// <summary>Phat khi mat ket noi ngoai y muon (khong phat khi tu goi Disconnect()).</summary>
    public event Action<string>? Disconnected;

    public async Task ConnectAsync(string host, int port, CancellationToken ct = default)
    {
        Disconnect();
        var tcp = new TcpClient { NoDelay = true };
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await tcp.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }

        var stream = tcp.GetStream();
        var cts = new CancellationTokenSource();
        _tcp = tcp; _stream = stream; _cts = cts;
        _ = Task.Run(() => ReadLoopAsync(stream, cts.Token));
    }

    public async Task SendAsync(Packet packet)
    {
        var stream = _stream ?? throw new InvalidOperationException("Chưa kết nối tới máy chủ.");
        await PacketHelper.SendAsync(stream, packet, _writeLock).ConfigureAwait(false);
    }

    /// <summary>Gui request va cho goi phan hoi co ma lenh = responseCommand.</summary>
    public async Task<Packet> RequestAsync(Packet request, ushort responseCommand, TimeSpan timeout)
    {
        var tcs = new TaskCompletionSource<Packet>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_pending.TryAdd(responseCommand, tcs))
            throw new InvalidOperationException("Đang có một yêu cầu cùng loại chưa hoàn tất.");

        try
        {
            await SendAsync(request).ConfigureAwait(false);
            using var cts = new CancellationTokenSource(timeout);
            using var reg = cts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException("Máy chủ không phản hồi.")));
            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            _pending.TryRemove(new KeyValuePair<ushort, TaskCompletionSource<Packet>>(responseCommand, tcs));
        }
    }

    public void Disconnect()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        var stream = _stream;
        var tcp = _tcp;
        _stream = null;
        _tcp = null;

        try { cts?.Cancel(); } catch { }
        try { stream?.Close(); } catch { }
        try { tcp?.Close(); } catch { }
        FailPending(new IOException("Đã ngắt kết nối."));
    }

    private async Task ReadLoopAsync(NetworkStream stream, CancellationToken ct)
    {
        string reason = "Mất kết nối tới máy chủ.";
        try
        {
            while (!ct.IsCancellationRequested)
            {
                Packet? p = await PacketHelper.ReadFromStreamAsync(stream, ct).ConfigureAwait(false);
                if (p == null) break;
                Dispatch(p);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException
                                      or ObjectDisposedException or EndOfStreamException
                                      or InvalidDataException)
        {
        }
        finally
        {
            // Chi bao "mat ket noi" neu day van la ket noi hien tai (khong phai do ta tu ngat)
            if (ReferenceEquals(_stream, stream))
            {
                Disconnect();
                try { Disconnected?.Invoke(reason); } catch { }
            }
        }
    }

    private void Dispatch(Packet p)
    {
        if (p.Command == CommandCodes.Error)
        {
            ErrorDto? err = null;
            try { err = p.GetObject<ErrorDto>(); } catch { }
            if (_pending.IsEmpty)
            {
                try { PacketReceived?.Invoke(p); } catch { }
            }
            else
            {
                FailPending(new ServerErrorException(err?.Code ?? "ERROR", err?.Message ?? "Lỗi từ máy chủ."));
            }
            return;
        }

        if (_pending.TryRemove(p.Command, out var tcs))
            tcs.TrySetResult(p);
        else
        {
            try { PacketReceived?.Invoke(p); } catch { }
        }
    }

    private void FailPending(Exception ex)
    {
        foreach (var key in _pending.Keys)
            if (_pending.TryRemove(key, out var tcs))
                tcs.TrySetException(ex);
    }

    public void Dispose() => Disconnect();
}