using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Client.Network;

/// <summary>
/// Socket TCP RIENG (khong phai socket chat) de gui / nhan am thanh va hinh anh cua 1 cuoc goi.
/// Cung dinh dang frame voi socket chinh: Packet(Call_Stream_Data, [1 byte loai][du lieu]).
/// Do tre thap: am thanh di qua hang doi ngan (day thi bo frame cu nhat), hinh anh chi giu frame MOI NHAT.
/// Chi 1 luong ghi nen cac frame khong bao gio tron lan.
/// </summary>
public sealed class MediaStreamClient : IDisposable
{
    private const int AudioQueueFrames = 25;       // ~1 giay am thanh

    private readonly Channel<byte[]> _audioQueue = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(AudioQueueFrames)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

    private readonly SemaphoreSlim _wake = new(0);
    private readonly CancellationTokenSource _cts = new();
    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private byte[]? _pendingVideo;
    private int _closed;

    /// <summary>(UserId nguoi gui, PCM 16-bit mono) - goi tren thread nen.</summary>
    public event Action<int, byte[]>? AudioReceived;

    /// <summary>(UserId nguoi gui, anh JPEG) - goi tren thread nen.</summary>
    public event Action<int, byte[]>? VideoReceived;

    /// <summary>Ket noi media dong (doi phuong ngat / mang loi).</summary>
    public event Action<string>? Closed;

    public async Task ConnectAsync(string host, int port, Guid callId, Guid token, CancellationToken ct = default)
    {
        _tcp = new TcpClient { NoDelay = true };
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            await _tcp.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
        }
        _stream = _tcp.GetStream();

        // Hello: [0][CallId 16B][Token 16B]
        var hello = new byte[1 + 16 + 16];
        hello[0] = MediaKinds.Hello;
        callId.ToByteArray().CopyTo(hello, 1);
        token.ToByteArray().CopyTo(hello, 17);
        await PacketHelper.SendAsync(_stream, new Packet(CommandCodes.Call_Stream_Data, hello), null, _cts.Token)
            .ConfigureAwait(false);

        _ = Task.Run(WriteLoopAsync);
        _ = Task.Run(ReadLoopAsync);
    }

    /// <summary>Dua 1 khung am thanh (PCM) vao hang doi gui.</summary>
    public void SendAudio(byte[] pcm)
    {
        if (_audioQueue.Writer.TryWrite(pcm)) _wake.Release();
    }

    /// <summary>Dua 1 anh JPEG vao o gui; neu anh truoc chua kip gui thi anh cu bi thay (khong tich tre).</summary>
    public void SendVideo(byte[] jpeg)
    {
        Interlocked.Exchange(ref _pendingVideo, jpeg);
        _wake.Release();
    }

    // -------------------------------------------------------------------- GHI
    private async Task WriteLoopAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                await _wake.WaitAsync(_cts.Token).ConfigureAwait(false);

                while (_audioQueue.Reader.TryRead(out var audio))           // am thanh truoc, quan trong hon hinh
                    await SendFrameAsync(MediaKinds.Audio, audio).ConfigureAwait(false);

                var video = Interlocked.Exchange(ref _pendingVideo, null);
                if (video != null)
                    await SendFrameAsync(MediaKinds.Video, video).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Fail("Mất kết nối media: " + ex.Message); }
    }

    private async Task SendFrameAsync(byte kind, byte[] data)
    {
        var payload = new byte[1 + data.Length];
        payload[0] = kind;
        Buffer.BlockCopy(data, 0, payload, 1, data.Length);
        await PacketHelper.SendAsync(_stream!, new Packet(CommandCodes.Call_Stream_Data, payload), null, _cts.Token)
            .ConfigureAwait(false);
    }

    // -------------------------------------------------------------------- DOC
    private async Task ReadLoopAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var packet = await PacketHelper.ReadFromStreamAsync(_stream!, _cts.Token).ConfigureAwait(false);
                if (packet == null) { Fail("Đối phương đã ngắt kết nối."); return; }
                // Server -> Client: [loai][UserId nguoi gui 4B big-endian][du lieu]
                var payload = packet.Payload;
                if (packet.Command != CommandCodes.Call_Stream_Data || payload.Length < 6) continue;

                int sender = (payload[1] << 24) | (payload[2] << 16) | (payload[3] << 8) | payload[4];
                var body = new byte[payload.Length - 5];
                Buffer.BlockCopy(payload, 5, body, 0, body.Length);

                switch (payload[0])
                {
                    case MediaKinds.Audio: AudioReceived?.Invoke(sender, body); break;
                    case MediaKinds.Video: VideoReceived?.Invoke(sender, body); break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidDataException)
        {
            Fail("Mất kết nối media.");
        }
    }

    private void Fail(string reason)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        try { Closed?.Invoke(reason); } catch { }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        try { _cts.Cancel(); } catch { }
        try { _stream?.Close(); } catch { }
        try { _tcp?.Close(); } catch { }
    }
}
