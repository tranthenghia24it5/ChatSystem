using System;
using System.IO;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;
using Newtonsoft.Json;

namespace ChatSystem.Server.Handlers;

/// <summary>
/// Gui / nhan tep va anh:
///  Upload:   Start (xin phep, nhan UploadId) -> nhieu Chunk -> du byte thi Server tao tin nhan, ack bang Chat_Status
///            va day tin cho nguoi nhan (Chat_Text, Type = Image / File).
///  Download: Client gui File_Download (kem TransferId tu sinh) -> Server tra FileDownloadStart roi
///            day cac File_Download_Chunk trong nen (khong chan read loop cua phien).
/// </summary>
public sealed class FileHandler
{
    private const int IdSize = 16;

    private readonly FileStorageService _storage;
    private readonly FileRepository _files;
    private readonly MessageRepository _messages;
    private readonly FriendRepository _friends;
    private readonly GroupRepository _groups;
    private readonly TcpServerHost _host;

    public FileHandler(FileStorageService storage, FileRepository files, MessageRepository messages,
        FriendRepository friends, GroupRepository groups, TcpServerHost host)
    {
        _groups = groups;
        _storage = storage;
        _files = files;
        _messages = messages;
        _friends = friends;
        _host = host;
    }

    public void RegisterRoutes()
    {
        _host.Router.Register(CommandCodes.File_Transfer_Start, HandleStartAsync);
        _host.Router.Register(CommandCodes.File_Transfer_Chunk, HandleChunkAsync);
        _host.Router.Register(CommandCodes.File_Download, HandleDownloadAsync);
    }

    // ------------------------------------------------------------------ UPLOAD
    private async Task HandleStartAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<FileStartRequest>(p);
        if (req == null) { await Fail(s, p.Command, "Dữ liệu không hợp lệ."); return; }

        if (req.FileSize <= 0)
        { await Fail(s, p.Command, "Tệp rỗng."); return; }
        if (req.FileSize > FileLimits.MaxFileSizeBytes)
        { await Fail(s, p.Command, $"Tệp vượt quá giới hạn {FileLimits.MaxFileSizeBytes / 1024 / 1024} MB."); return; }
        if (req.GroupId > 0)
        {
            if (!await _groups.IsMemberAsync(req.GroupId, me))
            { await Fail(s, p.Command, "Bạn không còn trong nhóm này (hoặc nhóm đã bị giải tán)."); return; }
        }
        else if (req.ToUserId == me || !await _friends.AreFriendsAsync(me, req.ToUserId))
        { await Fail(s, p.Command, "Hai bạn chưa là bạn bè."); return; }

        if (!FileStorageService.IsSupportedFileName(req.FileName))
        { await Fail(s, p.Command, "Loại tệp này chưa được hỗ trợ."); return; }

        MessageReplyContext? reply = null;
        if (req.ReplyToMessageId is long replyId)
        {
            reply = req.GroupId > 0
                ? await _groups.GetReplyContextAsync(replyId, req.GroupId, me)
                : await _messages.GetReplyContextAsync(replyId, me, req.ToUserId);
            if (reply == null)
            { await Fail(s, p.Command, "Tin nhắn được trả lời không thuộc đoạn chat này."); return; }
        }

        var state = _storage.Begin(me, req.ToUserId, req.GroupId, req.TempId ?? "", req.FileName ?? "", req.FileSize,
            req.ReplyToMessageId);
        if (state == null)
        { await Fail(s, p.Command, "Bạn đang gửi quá nhiều tệp cùng lúc, hãy đợi một lát."); return; }

        await s.SendAsync(Packet.FromObject(p.Command, new FileStartResponse
        {
            Success = true,
            UploadId = state.Id.ToString("N"),
            ChunkSize = FileLimits.ChunkSize
        }));
    }

    /// <summary>Payload: [16 byte UploadId][du lieu]. TCP giu thu tu nen ghi noi tiep vao file tam.</summary>
    private async Task HandleChunkAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        if (p.Payload.Length <= IdSize) return;

        var id = new Guid(p.Payload.AsSpan(0, IdSize));
        var state = _storage.Get(id, me);
        if (state == null) return;                       // upload da huy / het han

        long incoming = p.Payload.Length - IdSize;
        if (state.Written + incoming > state.Size)
        {
            _storage.Abort(state);
            await Ack(s, state, 0, -1, "Dữ liệu tệp vượt quá kích thước đã khai báo.");
            return;
        }

        await _storage.AppendAsync(state, p.Payload.AsMemory(IdSize));
        if (state.Written == state.Size)
            await CompleteAsync(s, state);
    }

    private async Task CompleteAsync(ClientSession s, UploadState state)
    {
        int me = state.UserId;
        StoredFile? stored = null;
        try
        {
            MessageReplyContext? reply = null;
            if (state.ReplyToMessageId is long replyId)
            {
                reply = state.GroupId > 0
                    ? await _groups.GetReplyContextAsync(replyId, state.GroupId, me)
                    : await _messages.GetReplyContextAsync(replyId, me, state.ToUserId);
                if (reply == null) throw new InvalidDataException("Tin nhắn được trả lời không còn khả dụng.");
            }

            stored = await _storage.FinishAsync(state);

            var attach = new FileAttachmentDto
            {
                Name = state.FileName, Size = state.Size, Mime = stored.Mime,
                IsImage = stored.IsImage, Width = stored.Width, Height = stored.Height
            };

            long fileId = await _files.InsertAsync(new ChatFileRow
            {
                SenderId = me, ReceiverId = state.GroupId > 0 ? 0 : state.ToUserId, GroupId = state.GroupId,
                FileName = state.FileName,
                StoredPath = stored.StoredPath, ThumbPath = stored.ThumbPath, MimeType = stored.Mime,
                FileSize = state.Size, IsImage = stored.IsImage ? 1 : 0, Width = stored.Width, Height = stored.Height
            });
            attach.FileId = fileId;

            int type = stored.IsImage ? ChatMessageTypes.Image
                : string.Equals(stored.Mime, "audio/wav", StringComparison.OrdinalIgnoreCase)
                    ? ChatMessageTypes.VoiceMessage
                    : ChatMessageTypes.File;
            string content = JsonConvert.SerializeObject(attach);
            DateTime now = DateTime.UtcNow;

            if (state.GroupId > 0)
            {
                // ---- Tep trong nhom: luu tin nhom, ack, day Group_Message cho cac thanh vien khac ----
                long gid = await _groups.InsertMessageAsync(state.GroupId, me, content, type, now, state.ReplyToMessageId);
                await _files.SetMessageIdAsync(fileId, gid);
                await Ack(s, state, gid, 0, null);

                var packet = Packet.FromObject(CommandCodes.Group_Message, new ChatMessageDto
                {
                    MessageId = gid, FromUserId = me, ToUserId = 0, GroupId = state.GroupId,
                    SenderName = await _groups.GetDisplayNameAsync(me),
                    Text = content, Type = type, SentAt = now, Status = 0,
                    ReplyToMessageId = reply?.MessageId, ReplyToText = reply?.Text ?? "",
                    ReplyToSenderName = reply?.SenderName ?? ""
                });
                foreach (int uid in await _groups.GetMemberIdsAsync(state.GroupId))
                    if (uid != me) await _host.Sessions.SendToUserAsync(uid, packet);

                string groupMessageKind = stored.IsImage ? "ảnh"
                    : type == ChatMessageTypes.VoiceMessage ? "tin nhắn thoại" : "tệp";
                _host.Log.Info($"{s.Username} gửi {groupMessageKind} \"{state.FileName}\" vào nhóm #{state.GroupId}.");
                return;
            }

            bool online = _host.Sessions.IsOnline(state.ToUserId);
            int status = online ? 1 : 0;

            long messageId = await _messages.InsertAsync(me, state.ToUserId, content, status, now, type,
                replyToMessageId: state.ReplyToMessageId);
            await _files.SetMessageIdAsync(fileId, messageId);

            await Ack(s, state, messageId, status, null);

            if (online)
            {
                await _host.Sessions.SendToUserAsync(state.ToUserId, Packet.FromObject(CommandCodes.Chat_Text,
                    new ChatMessageDto
                    {
                        MessageId = messageId, FromUserId = me, ToUserId = state.ToUserId,
                        Text = content, Type = type, SentAt = now, Status = status,
                        ReplyToMessageId = reply?.MessageId, ReplyToText = reply?.Text ?? "",
                        ReplyToSenderName = reply?.SenderName ?? ""
                    }));
            }

            string messageKind = stored.IsImage ? "ảnh"
                : type == ChatMessageTypes.VoiceMessage ? "tin nhắn thoại" : "tệp";
            _host.Log.Info($"{s.Username} gửi {messageKind} \"{state.FileName}\" ({state.Size:N0} byte).");
        }
        catch (Exception ex)
        {
            if (stored != null) _storage.DeleteStored(stored);
            _host.Log.Error($"Lưu tệp \"{state.FileName}\" thất bại: {ex.Message}");
            await Ack(s, state, 0, -1, ex is InvalidDataException
                ? ex.Message : "Máy chủ không lưu được tệp, vui lòng thử lại.");
        }
    }

    // ---------------------------------------------------------------- DOWNLOAD
    private async Task HandleDownloadAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<FileDownloadRequest>(p);
        if (req == null || !Guid.TryParseExact(req.TransferId, "N", out var transferId))
        { await FailDownload(s, p.Command, "Dữ liệu không hợp lệ."); return; }

        var row = await _files.GetAsync(req.FileId);
        bool allowed = row != null && row.MessageId != null
            && (row.GroupId > 0
                ? await _groups.IsMemberAsync(row.GroupId, me)          // tep nhom: moi thanh vien deu tai duoc
                : row.SenderId == me || row.ReceiverId == me);
        if (row == null || !allowed)
        { await FailDownload(s, p.Command, "Không tìm thấy tệp."); return; }
        if (row.MsgRecalled == 1)
        { await FailDownload(s, p.Command, "Tin nhắn chứa tệp đã bị thu hồi."); return; }

        string rel = req.Thumbnail && row.ThumbPath != null ? row.ThumbPath : row.StoredPath;
        string full;
        try { full = _storage.Resolve(rel); }
        catch { await FailDownload(s, p.Command, "Đường dẫn tệp không hợp lệ."); return; }

        if (!File.Exists(full))
        { await FailDownload(s, p.Command, "Tệp không còn trên máy chủ."); return; }

        long size = new FileInfo(full).Length;
        await s.SendAsync(Packet.FromObject(p.Command, new FileDownloadStart
        {
            Success = true, FileId = row.Id, FileName = row.FileName, Size = size
        }));

        // Day du lieu trong nen de khong chan read loop (nguoi dung van chat binh thuong khi dang tai)
        _ = Task.Run(() => StreamAsync(s, transferId, full));
    }

    private static async Task StreamAsync(ClientSession s, Guid transferId, string path)
    {
        try
        {
            byte[] idBytes = transferId.ToByteArray();
            await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
            var buffer = new byte[FileLimits.ChunkSize];
            int n;
            while ((n = await fs.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
            {
                var payload = new byte[IdSize + n];
                Buffer.BlockCopy(idBytes, 0, payload, 0, IdSize);
                Buffer.BlockCopy(buffer, 0, payload, IdSize, n);
                if (!await s.SendAsync(new Packet(CommandCodes.File_Download_Chunk, payload))) return;
            }
        }
        catch (IOException) { /* nguoi dung ngat giua chung: bo */ }
    }

    // ----------------------------------------------------------------- HELPERS
    private static Task Ack(ClientSession s, UploadState st, long messageId, int status, string? error)
        => s.SendAsync(Packet.FromObject(CommandCodes.Chat_Status, new ChatStatusDto
        {
            TempId = st.TempId, MessageId = messageId, PeerUserId = st.GroupId > 0 ? -st.GroupId : st.ToUserId,
            Status = status, Error = error
        }));

    private static Task Fail(ClientSession s, ushort command, string message)
        => s.SendAsync(Packet.FromObject(command, new FileStartResponse { Success = false, Message = message }));

    private static Task FailDownload(ClientSession s, ushort command, string message)
        => s.SendAsync(Packet.FromObject(command, new FileDownloadStart { Success = false, Message = message }));

    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }
}
