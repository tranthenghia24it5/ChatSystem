using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Services;

/// <summary>
/// Anh dai dien cua moi nguoi dung trong app. AvatarView hoi theo UserId:
///  - nap tu dia (%LOCALAPPDATA%\ChatSystem\cache\avatars\{id}_{phien ban}.jpg) de hien NGAY khi mo app,
///  - gom nhieu yeu cau thanh 1 lo (toi da 40 nguoi) hoi Server kem phien ban dang co: anh khong doi thi Server chi tra "NotModified".
/// Khi ban be doi anh, Server day Profile_Changed -> Invalidate -> tai lai.
/// </summary>
public sealed class AvatarService
{
    private const int MaxBatch = 40;

    private sealed record Entry(int Version, BitmapSource? Image);

    private static readonly string Dir = Path.Combine(ThumbnailService.CacheDir, "avatars");

    private readonly ChatService _chat;
    private readonly Dispatcher _ui = Application.Current.Dispatcher;
    private readonly object _lock = new();
    private readonly Dictionary<int, Entry> _cache = new();
    private readonly HashSet<int> _requested = new();
    private readonly HashSet<int> _queue = new();
    private bool _flushScheduled;

    public static AvatarService? Instance { get; private set; }

    public static void Initialize(ChatService chat)
    {
        Directory.CreateDirectory(Dir);
        Instance = new AvatarService(chat);
    }

    public static void Shutdown() => Instance = null;

    private AvatarService(ChatService chat) => _chat = chat;

    /// <summary>Phat (tren UI thread) khi anh cua 1 nguoi vua doi / vua tai xong.</summary>
    public event Action<int>? Updated;

    public BitmapSource? Get(int userId)
    {
        lock (_lock) return _cache.TryGetValue(userId, out var e) ? e.Image : null;
    }

    /// <summary>Yeu cau anh cua 1 nguoi (moi nguoi chi hoi Server 1 lan moi phien, tru khi force).</summary>
    public void Request(int userId, bool force = false)
    {
        if (userId == 0) return;                                   // Id am = anh dai dien cua NHOM

        bool loadedFromDisk = false;
        bool schedule = false;
        lock (_lock)
        {
            if (!_requested.Add(userId) && !force) return;
            if (!_cache.ContainsKey(userId)) loadedFromDisk = LoadFromDisk(userId);
            _queue.Add(userId);
            if (!_flushScheduled) { _flushScheduled = true; schedule = true; }
        }

        if (loadedFromDisk) RaiseUpdated(userId);                 // hien ngay anh trong cache dia, truoc khi mang tra loi
        if (schedule) _ = Task.Delay(60).ContinueWith(_ => FlushAsync());
    }

    /// <summary>Anh cua nguoi nay vua doi (Profile_Changed hoac chinh minh vua doi): tai lai.</summary>
    public void Invalidate(int userId) => Request(userId, force: true);

    // ------------------------------------------------------------------ LO
    private async Task FlushAsync()
    {
        try
        {
            while (true)
            {
                List<AvatarQueryItem> batch;
                lock (_lock)
                {
                    batch = _queue.Take(MaxBatch).Select(id => new AvatarQueryItem
                    {
                        UserId = id,
                        KnownVersion = _cache.TryGetValue(id, out var e) ? e.Version : -1
                    }).ToList();
                    foreach (var item in batch) _queue.Remove(item.UserId);
                    if (batch.Count == 0) { _flushScheduled = false; return; }
                }

                try
                {
                    var res = await _chat.GetAvatarsAsync(batch);
                    if (res.Success) foreach (var item in res.Items) Apply(item);
                }
                catch
                {
                    lock (_lock) foreach (var q in batch) _requested.Remove(q.UserId);   // mat mang: lan sau hoi lai
                }
            }
        }
        catch
        {
            lock (_lock) _flushScheduled = false;
        }
    }

    private void Apply(AvatarItemDto item)
    {
        if (item.NotModified) return;

        BitmapSource? image = null;
        if (item.HasAvatar && item.Data is { Length: > 0 })
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllBytes(Path.Combine(Dir, $"{Prefix(item.UserId)}_{item.Version}.jpg"), item.Data);
                image = Decode(item.Data);
            }
            catch { }
        }
        DeleteOlderFiles(item.UserId, keepVersion: image == null ? -1 : item.Version);

        lock (_lock) _cache[item.UserId] = new Entry(item.Version, image);
        RaiseUpdated(item.UserId);
    }

    // ---------------------------------------------------------------- DIA
    /// <summary>Nap file moi nhat cua nguoi nay tu thu muc cache (nam trong lock cua Request).</summary>
    private bool LoadFromDisk(int userId)
    {
        try
        {
            if (!Directory.Exists(Dir)) return false;
            var best = Directory.GetFiles(Dir, $"{Prefix(userId)}_*.jpg")
                .Select(f => (File: f, Version: ParseVersion(f)))
                .Where(x => x.Version >= 0)
                .OrderByDescending(x => x.Version)
                .FirstOrDefault();
            if (best.File == null) return false;

            var image = Decode(File.ReadAllBytes(best.File));
            if (image == null) return false;
            _cache[userId] = new Entry(best.Version, image);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Tien to ten file: nguoi dung "12", nhom (Id am) "g5" -> khong bao gio trung nhau.</summary>
    private static string Prefix(int key) => key < 0 ? "g" + (-key) : key.ToString();

    private static int ParseVersion(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        int i = name.LastIndexOf('_');
        return i >= 0 && int.TryParse(name[(i + 1)..], out int v) ? v : -1;
    }

    private static void DeleteOlderFiles(int userId, int keepVersion)
    {
        try
        {
            foreach (var f in Directory.GetFiles(Dir, $"{Prefix(userId)}_*.jpg"))
                if (ParseVersion(f) != keepVersion) File.Delete(f);
        }
        catch { }
    }

    private static BitmapSource? Decode(byte[] jpeg)
    {
        try
        {
            using var ms = new MemoryStream(jpeg);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private void RaiseUpdated(int userId)
        => _ui.BeginInvoke(new Action(() => Updated?.Invoke(userId)));

    /// <summary>Cat vung vuong 'rect' cua anh goc (nguoi dung chon bang cong cu keo / phong to), thu ve 256x256, nen JPEG.</summary>
    public static byte[]? EncodeCrop(BitmapSource source, Int32Rect rect)
    {
        try
        {
            BitmapSource result = new CroppedBitmap(source, rect);
            double scale = (double)ProfileLimits.AvatarSize / rect.Width;
            if (scale < 1.0) result = new TransformedBitmap(result, new System.Windows.Media.ScaleTransform(scale, scale));
            result = new FormatConvertedBitmap(result, System.Windows.Media.PixelFormats.Bgr32, null, 0);

            var encoder = new JpegBitmapEncoder { QualityLevel = 88 };
            encoder.Frames.Add(BitmapFrame.Create(result));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            return ms.ToArray();
        }
        catch { return null; }
    }

    // ------------------------------------------------------- CHUAN BI ANH TAI LEN
    /// <summary>
    /// Doc anh nguoi dung chon, cat vuong o giua, thu ve toi da 256x256 va nen JPEG (~20-60 KB) de tai len.
    /// null neu khong doc duoc anh. (Server van giai ma lai va chuan hoa mot lan nua.)
    /// </summary>
    public static byte[]? PrepareForUpload(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();

            int w = bmp.PixelWidth, h = bmp.PixelHeight;
            if (w < 16 || h < 16) return null;

            int side = Math.Min(w, h);
            BitmapSource result = new CroppedBitmap(bmp, new Int32Rect((w - side) / 2, (h - side) / 2, side, side));
            double scale = (double)ProfileLimits.AvatarSize / side;
            if (scale < 1.0) result = new TransformedBitmap(result, new System.Windows.Media.ScaleTransform(scale, scale));
            result = new FormatConvertedBitmap(result, System.Windows.Media.PixelFormats.Bgr32, null, 0);

            var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
            encoder.Frames.Add(BitmapFrame.Create(result));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            return ms.ToArray();
        }
        catch { return null; }
    }
}
