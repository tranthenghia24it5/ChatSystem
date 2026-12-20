using System;
using System.Collections.Concurrent;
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
/// Bai dang tren trang ca nhan: dang (chu + anh tuy chon), xem (cong khai hoac chi ban be), xoa bai cua minh,
/// tha cam xuc (Like / Heart / Haha / Wow / Sad / Angry, moi nguoi 1 cam xuc / bai), lay anh bai viet.
/// Quyen xem: chu bai luon xem duoc; ban be xem ca bai "chi ban be"; nguoi la chi xem bai cong khai.
/// </summary>
public sealed class PostHandler
{
    private static readonly TimeSpan MinPostInterval = TimeSpan.FromSeconds(3);

    private readonly PostRepository _posts;
    private readonly FriendRepository _friends;
    private readonly WordFilterService _filter;
    private readonly FileStorageService _storage;
    private readonly TcpServerHost _host;
    private readonly ConcurrentDictionary<int, DateTime> _lastPost = new();

    public PostHandler(PostRepository posts, FriendRepository friends, WordFilterService filter,
        FileStorageService storage, TcpServerHost host)
    {
        _posts = posts;
        _friends = friends;
        _filter = filter;
        _storage = storage;
        _host = host;
    }

    public void RegisterRoutes()
    {
        _host.Router.Register(CommandCodes.Post_Create, HandleCreateAsync);
        _host.Router.Register(CommandCodes.Post_List, HandleListAsync);
        _host.Router.Register(CommandCodes.Post_Delete, HandleDeleteAsync);
        _host.Router.Register(CommandCodes.Post_React, HandleReactAsync);
        _host.Router.Register(CommandCodes.Post_Image, HandleImageAsync);
    }

    private string PostDir => Path.Combine(_storage.Root, "posts");

    // ------------------------------------------------------------------ CREATE
    private async Task HandleCreateAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<PostCreateRequest>(p);
        if (req == null) { await Fail(s, p.Command, "Dữ liệu không hợp lệ."); return; }

        string content = (req.Content ?? "").Trim();
        bool hasImage = req.ImageData is { Length: > 0 };
        if (content.Length == 0 && !hasImage) { await Fail(s, p.Command, "Bài viết cần có chữ hoặc ảnh."); return; }
        if (content.Length > PostLimits.MaxContent)
        { await Fail(s, p.Command, $"Bài viết tối đa {PostLimits.MaxContent} ký tự."); return; }
        if (req.Visibility != PostVisibility.Public && req.Visibility != PostVisibility.Friends)
        { await Fail(s, p.Command, "Quyền xem không hợp lệ."); return; }
        if (_filter.Filter(content) != content)
        { await Fail(s, p.Command, "Nội dung chứa từ không phù hợp."); return; }

        // Chong spam: toi da 1 bai / 3 giay
        var now = DateTime.UtcNow;
        if (_lastPost.TryGetValue(me, out var last) && now - last < MinPostInterval)
        { await Fail(s, p.Command, "Bạn đăng bài hơi nhanh, hãy đợi vài giây."); return; }
        _lastPost[me] = now;

        string? relative = null;
        int w = 0, h = 0;
        if (hasImage)
        {
            var image = PostImageProcessor.Normalize(req.ImageData);
            if (image == null) { await Fail(s, p.Command, "Ảnh không hợp lệ hoặc quá lớn (tối đa 3 MB)."); return; }

            Directory.CreateDirectory(Path.Combine(PostDir, me.ToString()));
            relative = $"posts/{me}/{Guid.NewGuid():N}.jpg";
            await File.WriteAllBytesAsync(Resolve(relative), image.Jpeg);
            (w, h) = (image.Width, image.Height);
        }

        long id = await _posts.InsertAsync(me, content, relative, w, h, req.Visibility);
        _host.Log.Info($"{s.Username} đăng bài #{id}{(hasImage ? " (có ảnh)" : "")}.");

        await s.SendAsync(Packet.FromObject(p.Command,
            new PostResponse { Success = true, Post = await _posts.GetDtoAsync(id, me) }));
    }

    // -------------------------------------------------------------------- LIST
    private async Task HandleListAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<PostListRequest>(p);
        if (req == null)
        {
            await s.SendAsync(Packet.FromObject(p.Command, new PostListResponse { Success = false, Message = "Dữ liệu không hợp lệ." }));
            return;
        }

        int owner = req.UserId <= 0 ? me : req.UserId;
        bool canSeeFriends = owner == me || await _friends.AreFriendsAsync(me, owner);
        int limit = Math.Clamp(req.Limit, 1, 30);

        var (posts, hasMore) = await _posts.ListAsync(owner, me, canSeeFriends, req.BeforePostId, limit);
        await s.SendAsync(Packet.FromObject(p.Command, new PostListResponse { Success = true, Posts = posts, HasMore = hasMore }));
    }

    // ------------------------------------------------------------------ DELETE
    private async Task HandleDeleteAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<PostIdRequest>(p);
        var row = req == null ? null : await _posts.GetRowAsync(req.PostId);

        if (row == null || row.IsDeleted != 0 || row.UserId != me)
        { await Fail(s, p.Command, "Bạn chỉ xóa được bài viết của chính mình."); return; }

        await _posts.SoftDeleteAsync(row.Id);
        if (!string.IsNullOrEmpty(row.ImagePath)) try { File.Delete(Resolve(row.ImagePath)); } catch { }

        await s.SendAsync(Packet.FromObject(p.Command, new PostResponse { Success = true, Message = "Đã xóa bài viết." }));
    }

    // ---------------------------------------------------------------- REACTION
    private async Task HandleReactAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<PostReactRequest>(p);
        if (req == null || !ReactionTypes.IsValidOrNone(req.Type))
        { await Fail(s, p.Command, "Cảm xúc không hợp lệ."); return; }

        var row = await _posts.GetRowAsync(req.PostId);
        if (row == null || row.IsDeleted != 0 || !await CanViewAsync(me, row))
        { await Fail(s, p.Command, "Bài viết không tồn tại hoặc bạn không có quyền xem."); return; }

        await _posts.SetReactionAsync(row.Id, me, req.Type);
        await s.SendAsync(Packet.FromObject(p.Command,
            new PostResponse { Success = true, Post = await _posts.GetDtoAsync(row.Id, me) }));
    }

    // ------------------------------------------------------------------- IMAGE
    private async Task HandleImageAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<PostIdRequest>(p);
        var row = req == null ? null : await _posts.GetRowAsync(req.PostId);

        if (row == null || row.IsDeleted != 0 || string.IsNullOrEmpty(row.ImagePath) || !await CanViewAsync(me, row))
        {
            await s.SendAsync(Packet.FromObject(p.Command, new PostImageResponse { Success = false, Message = "Không có ảnh." }));
            return;
        }

        try
        {
            byte[] data = await File.ReadAllBytesAsync(Resolve(row.ImagePath));
            await s.SendAsync(Packet.FromObject(p.Command, new PostImageResponse { Success = true, Data = data }));
        }
        catch (Exception)
        {
            await s.SendAsync(Packet.FromObject(p.Command, new PostImageResponse { Success = false, Message = "Ảnh không còn trên máy chủ." }));
        }
    }

    // ----------------------------------------------------------------- HELPERS
    private async Task<bool> CanViewAsync(int viewerId, PostRow row)
        => row.UserId == viewerId
           || row.Visibility == PostVisibility.Public
           || await _friends.AreFriendsAsync(viewerId, row.UserId);

    private string Resolve(string relative)
    {
        string full = Path.GetFullPath(Path.Combine(_storage.Root, relative));
        if (!full.StartsWith(Path.GetFullPath(PostDir), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Duong dan anh khong hop le.");
        return full;
    }

    private static Task Fail(ClientSession s, ushort command, string message)
        => s.SendAsync(Packet.FromObject(command, new PostResponse { Success = false, Message = message }));

    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }
}
