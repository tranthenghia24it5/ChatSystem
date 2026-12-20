using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Server.Core;

/// <summary>
/// Bo chuyen tiep am thanh / hinh anh cua cuoc goi tren MOT CONG TCP RIENG (khong di qua socket chat).
/// Moi ben mo 1 ket noi, gui Hello [0][CallId 16B][Token 16B] (token do Server cap luc "ready" nen khong the gia mao),
/// sau do moi frame Call_Stream_Data nhan tu ben nay duoc chuyen NGUYEN VAN cho ben kia (cung dinh dang Packet).
/// Hinh anh bi bo bot khi ben nhan cham (do tre thap), am thanh thi giu.
/// </summary>
public sealed class MediaRelayServer
{
    private static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(10);

    private readonly TcpServerHost _host;
    private readonly CallManager _calls;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public bool IsRunning { get; private set; }

    public MediaRelayServer(TcpServerHost host, CallManager calls)
    {
        _host = host;
        _calls = calls;
    }

    public void Start(int port)
    {
        if (IsRunning) return;
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start(backlog: 50);
        _calls.MediaPort = port;
        IsRunning = true;
        _host.Log.SocketEvent($"Media relay lắng nghe tại cổng {port}");

        var ct = _cts.Token;
        _ = Task.Run(() => AcceptLoopAsync(ct));
    }

    public void Stop()
    {
        if (!IsRunning) return;
        IsRunning = false;
        try { _cts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        _host.Log.SocketEvent("Media relay đã dừng.");
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcp;
            try { tcp = await _listener!.AcceptTcpClientAsync(ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { if (ct.IsCancellationRequested) break; continue; }

            _ = HandleAsync(tcp, ct);
        }
    }

    private async Task HandleAsync(TcpClient tcp, CancellationToken ct)
    {
        tcp.NoDelay = true;                         // frame nho, can do tre thap
        var conn = new MediaConnection(tcp);
        CallSession? call = null;
        int userId = 0;

        try
        {
            // ---- Hello: bat buoc trong 10 giay ----
            using (var helloCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                helloCts.CancelAfter(HelloTimeout);
                var hello = await PacketHelper.ReadFromStreamAsync(conn.Stream, helloCts.Token).ConfigureAwait(false);

                if (hello == null || hello.Command != CommandCodes.Call_Stream_Data
                    || hello.Payload.Length != 1 + 16 + 16 || hello.Payload[0] != MediaKinds.Hello)
                    return;

                var callId = new Guid(hello.Payload.AsSpan(1, 16));
                var token = new Guid(hello.Payload.AsSpan(17, 16));
                if (!_calls.TryAttachMedia(callId, token, conn, out call, out userId)) return;
            }

            var session = call!;
            string who = session.Participants.TryGetValue(userId, out var me) ? me.Name : "#" + userId;
            string title = session.IsGroup ? "nhóm " + session.GroupName : session.StarterName + " ↔ " + session.DirectPeerName;
            _host.Log.SocketEvent("Media: " + who + " đã kết nối vào cuộc gọi " + title);

            // ---- Chuyen tiep ----
            while (!ct.IsCancellationRequested)
            {
                var packet = await PacketHelper.ReadFromStreamAsync(conn.Stream, ct).ConfigureAwait(false);
                if (packet == null) break;

                int size = PacketHelper.HeaderSize + packet.Payload.Length;
                _host.Bandwidth.AddDownload(size);

                if (packet.Command != CommandCodes.Call_Stream_Data || packet.Payload.Length < 2) continue;
                byte kind = packet.Payload[0];
                if (kind != MediaKinds.Audio && kind != MediaKinds.Video) continue;

                // Chuyen cho MOI nguoi khac trong cuoc goi, kem UserId nguoi gui: [loai][UserId 4B big-endian][du lieu]
                var forward = new byte[packet.Payload.Length + 4];
                forward[0] = kind;
                forward[1] = (byte)(userId >> 24); forward[2] = (byte)(userId >> 16);
                forward[3] = (byte)(userId >> 8); forward[4] = (byte)userId;
                Buffer.BlockCopy(packet.Payload, 1, forward, 5, packet.Payload.Length - 1);
                var outPacket = new Packet(CommandCodes.Call_Stream_Data, forward);

                foreach (var other in session.Participants.Values)
                {
                    if (other.UserId == userId || other.Media == null) continue;
                    if (await other.Media.SendAsync(outPacket, dropIfBusy: kind == MediaKinds.Video).ConfigureAwait(false))
                        _host.Bandwidth.AddUpload(PacketHelper.HeaderSize + forward.Length);
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException
                                      or InvalidDataException or SocketException)
        {
            // ngat ket noi / frame sai: ket thuc ben nay
        }
        finally
        {
            conn.Close();
            if (call != null) await _calls.OnMediaClosedAsync(call, userId, conn).ConfigureAwait(false);
        }
    }
}
