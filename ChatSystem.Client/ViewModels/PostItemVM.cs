using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using ChatSystem.Client.Models;
using ChatSystem.Client.Services;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.ViewModels;

/// <summary>Nut tha 1 loai cam xuc duoi bai viet: bieu tuong + so luong, to dam khi chinh minh da chon.</summary>
public sealed class ReactionOption : ViewModelBase
{
    private int _count;
    private bool _isMine;

    public ReactionOption(ReactionInfo info, Action<int> toggle)
    {
        Info = info;
        Command = new RelayCommand(_ => toggle(info.Type));
    }

    public ReactionInfo Info { get; }
    public int Type => Info.Type;
    public string Name => Info.Name;
    public ICommand Command { get; }

    public int Count
    {
        get => _count;
        set
        {
            if (!SetProperty(ref _count, value)) return;
            OnPropertyChanged(nameof(Label));
        }
    }

    public bool IsMine { get => _isMine; set => SetProperty(ref _isMine, value); }

    /// <summary>"👍" khi chua ai tha, "👍 3" khi co 3 nguoi.</summary>
    public string Label => Count > 0 ? $"{Info.Glyph} {Count}" : Info.Glyph;
}

/// <summary>1 bai viet tren trang ca nhan: noi dung, anh (tai khi can), 6 nut cam xuc kem so luong, xoa (bai cua minh).</summary>
public sealed class PostItemVM : ViewModelBase
{
    private const double MaxImageWidth = 400, MaxImageHeight = 340;

    private readonly ChatService _chat;
    private readonly Action<PostItemVM> _onDelete;
    private BitmapSource? _image;
    private int _totalReactions;

    public PostItemVM(PostDto dto, ChatService chat, int myUserId, Action<PostItemVM> onDelete)
    {
        Dto = dto;
        _chat = chat;
        _onDelete = onDelete;
        IsOwn = dto.UserId == myUserId;
        Author = new UserModel { Id = dto.UserId, DisplayName = dto.AuthorName };

        foreach (var info in ReactionCatalog.All)
            Options.Add(new ReactionOption(info, type => _ = ToggleReactionAsync(type)));

        DeleteCommand = new RelayCommand(_ => _onDelete(this));
        OpenImageCommand = new RelayCommand(_ => OpenImage());
        Apply(dto);

        if (dto.HasImage) _ = LoadImageAsync();
    }

    public PostDto Dto { get; private set; }
    public long PostId => Dto.PostId;
    public bool IsOwn { get; }
    public UserModel Author { get; }
    public string Content => Dto.Content;
    public bool HasContent => !string.IsNullOrWhiteSpace(Dto.Content);
    public bool HasImage => Dto.HasImage;

    public string TimeText
    {
        get
        {
            var span = DateTime.UtcNow - Dto.CreatedAt;
            if (span.TotalMinutes < 1) return "Vừa xong";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} phút trước";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours} giờ trước";
            return Dto.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        }
    }

    /// <summary>"Công khai" / "Chỉ bạn bè".</summary>
    public string VisibilityText => Dto.Visibility == PostVisibility.Friends ? "Chỉ bạn bè" : "Công khai";

    public ObservableCollection<ReactionOption> Options { get; } = new();

    public int TotalReactions { get => _totalReactions; private set => SetProperty(ref _totalReactions, value); }

    public BitmapSource? Image { get => _image; private set => SetProperty(ref _image, value); }

    /// <summary>Khung giu cho anh dung ti le ngay ca khi anh chua tai xong.</summary>
    public double ImageDisplayWidth => DisplaySize().W;
    public double ImageDisplayHeight => DisplaySize().H;

    private (double W, double H) DisplaySize()
    {
        int w = Dto.ImageWidth, h = Dto.ImageHeight;
        if (w <= 0 || h <= 0) return (MaxImageWidth, 240);
        double scale = Math.Min(1.0, Math.Min(MaxImageWidth / w, MaxImageHeight / h));
        return (Math.Round(w * scale), Math.Round(h * scale));
    }

    public ICommand DeleteCommand { get; }
    public ICommand OpenImageCommand { get; }

    // ------------------------------------------------------------------ CAM XUC
    /// <summary>Cap nhat so luong cam xuc va cam xuc cua minh theo trang thai moi nhat tu Server.</summary>
    public void Apply(PostDto dto)
    {
        Dto = dto;
        foreach (var option in Options)
        {
            option.Count = dto.Reactions.FirstOrDefault(r => r.Type == option.Type)?.Count ?? 0;
            option.IsMine = dto.MyReaction == option.Type;
        }
        TotalReactions = dto.Reactions.Sum(r => r.Count);
        OnPropertyChanged(nameof(TimeText));
    }

    /// <summary>Bam cam xuc chua chon = tha / doi; bam lai dung cam xuc dang chon = go.</summary>
    private async Task ToggleReactionAsync(int type)
    {
        int next = Dto.MyReaction == type ? ReactionTypes.None : type;
        try
        {
            var res = await _chat.ReactPostAsync(PostId, next);
            if (res.Success && res.Post != null) Apply(res.Post);
        }
        catch
        {
            // mat ket noi: giu nguyen so luong cu
        }
    }

    // ----------------------------------------------------------------------- ANH
    private static string CachePath(long postId)
    {
        string dir = Path.Combine(ThumbnailService.CacheDir, "posts");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, postId + ".jpg");
    }

    /// <summary>Anh bai viet khong doi sau khi dang nen cache vinh vien theo PostId.</summary>
    private async Task LoadImageAsync()
    {
        try
        {
            string path = CachePath(PostId);
            if (!File.Exists(path))
            {
                var res = await _chat.GetPostImageAsync(PostId);
                if (!res.Success || res.Data == null) return;
                await File.WriteAllBytesAsync(path, res.Data);
            }
            Image = await Task.Run(() => ThumbnailService.LoadFile(path, 800));
        }
        catch
        {
            // khong tai duoc anh: giu khung trong
        }
    }

    private void OpenImage()
    {
        try
        {
            string path = CachePath(PostId);
            if (File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch { }
    }
}
