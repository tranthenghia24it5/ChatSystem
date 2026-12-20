using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ChatSystem.Client.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Client.Network;

/// <summary>
/// Gui / nhan tep qua ket noi TCP chinh.
///  Upload:   Start (request/response) -> day tung chunk 64 KB; Server ack bang Chat_Status khi luu xong.
///  Download: tu sinh TransferId, dang ky nhan chunk, gui File_Download, ghi chunk vao file tam roi doi ten.
/// progress: so byte da gui / da nhan (tao Progress tren UI thread de cap nhat thang len giao dien).
/// </summary>
public sealed class FileTransferService
{
    private const int IdSize = 16;
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(20);

    private sealed class Download
    {
        public FileStream Stream = null!;
        public string TempPath = "";
        public long Expected = -1;            // chua biet cho den khi Server tra loi
        public long Received;
        public DateTime LastActivity = DateTime.UtcNow;
        public IProgress<long>? Progress;
        public readonly TaskCompletionSource Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly object Gate = new();
    }

    private readonly TcpChatClient _client;
    private readonly ChatService _chat;
    private readonly ConcurrentDictionary<Guid, Download> _downloads = new();

    public FileTransferService(TcpChatClient client, ChatService chat)
    {
        _client = client;
        _chat = chat;
    }

    // ------------------------------------------------------------------ UPLOAD
    /// <summary>Gui tep cho toUserId (chat 1-1) hoac vao nhom groupId (> 0). Hoan tat = da day het byte; ket qua cuoi (Da gui / loi) den qua Chat_Status.</summary>
    public async Task UploadAsync(string path, int toUserId, int groupId, string tempId, IProgress<long>? progress,
        CancellationToken ct = default, long? replyToMessageId = null)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException("Không tìm thấy tệp.", path);
        if (info.Length == 0) throw new IOException("Tệp rỗng.");
        if (info.Length > FileLimits.MaxFileSizeBytes)
            throw new IOException($"Tệp vượt quá giới hạn {FileLimits.MaxFileSizeBytes / 1024 / 1024} MB.");

        var start = await _chat.RequestAsync<FileStartResponse>(CommandCodes.File_Transfer_Start,
            new FileStartRequest
            {
                ToUserId = toUserId, GroupId = groupId, FileName = info.Name, FileSize = info.Length,
                TempId = tempId, ReplyToMessageId = replyToMessageId
            })
            .ConfigureAwait(false);
        if (!start.Success) throw new IOException(start.Message);

        byte[] id = Guid.ParseExact(start.UploadId, "N").ToByteArray();
        int chunk = Math.Clamp(start.ChunkSize, 4 * 1024, FileLimits.ChunkSize);

        await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, true);
        var buffer = new byte[chunk];
        long sent = 0;
        int n;
        while ((n = await fs.ReadAsync(buffer.AsMemory(0, chunk), ct).ConfigureAwait(false)) > 0)
        {
            var payload = new byte[IdSize + n];
            Buffer.BlockCopy(id, 0, payload, 0, IdSize);
            Buffer.BlockCopy(buffer, 0, payload, IdSize, n);
            await _client.SendAsync(new Packet(CommandCodes.File_Transfer_Chunk, payload)).ConfigureAwait(false);

            sent += n;
            progress?.Report(sent);
        }
    }

    // ---------------------------------------------------------------- DOWNLOAD
    /// <summary>Tai tep (hoac anh thu nho) ve destPath. Ghi vao file .part roi doi ten khi du byte.</summary>
    public async Task DownloadAsync(long fileId, bool thumbnail, string destPath, IProgress<long>? progress,
        CancellationToken ct = default)
    {
        var id = Guid.NewGuid();
        var dl = new Download
        {
            TempPath = destPath + "." + id.ToString("N")[..8] + ".part",
            Progress = progress
        };
        dl.Stream = new FileStream(dl.TempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, false);
        _downloads[id] = dl;           // dang ky TRUOC khi gui, phong chunk den truoc phan hoi

        try
        {
            var res = await _chat.RequestAsync<FileDownloadStart>(CommandCodes.File_Download,
                new FileDownloadRequest { FileId = fileId, Thumbnail = thumbnail, TransferId = id.ToString("N") })
                .ConfigureAwait(false);
            if (!res.Success) throw new IOException(res.Message);

            lock (dl.Gate)
            {
                dl.Expected = res.Size;
                CompleteIfDone(dl);
            }

            while (!dl.Done.Task.IsCompleted)
            {
                var finished = await Task.WhenAny(dl.Done.Task, Task.Delay(1000, ct)).ConfigureAwait(false);
                if (finished == dl.Done.Task) break;
                ct.ThrowIfCancellationRequested();
                if (DateTime.UtcNow - dl.LastActivity > StallTimeout)
                    throw new TimeoutException("Quá trình tải bị gián đoạn.");
            }
            await dl.Done.Task.ConfigureAwait(false);

            dl.Stream.Dispose();
            File.Move(dl.TempPath, destPath, overwrite: true);
        }
        catch
        {
            try { dl.Stream.Dispose(); } catch { }
            try { File.Delete(dl.TempPath); } catch { }
            throw;
        }
        finally
        {
            _downloads.TryRemove(id, out _);
        }
    }

    /// <summary>Goi tren thread nen cua TcpChatClient: payload = [16B TransferId][du lieu].</summary>
    internal void OnDownloadChunk(byte[] payload)
    {
        if (payload.Length <= IdSize) return;
        var id = new Guid(payload.AsSpan(0, IdSize));
        if (!_downloads.TryGetValue(id, out var dl)) return;

        lock (dl.Gate)
        {
            if (dl.Done.Task.IsCompleted) return;
            try
            {
                dl.Stream.Write(payload, IdSize, payload.Length - IdSize);
                dl.Received += payload.Length - IdSize;
                dl.LastActivity = DateTime.UtcNow;
                dl.Progress?.Report(dl.Received);
                CompleteIfDone(dl);
            }
            catch (Exception ex) { dl.Done.TrySetException(ex); }
        }
    }

    private static void CompleteIfDone(Download dl)
    {
        if (dl.Expected >= 0 && dl.Received >= dl.Expected) dl.Done.TrySetResult();
    }
}
