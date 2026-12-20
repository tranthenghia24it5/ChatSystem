using System;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;

namespace ChatSystem.Client.Services;

/// <summary>Nap anh (khong khoa file tren dia), thu muc cache va ten file an toan cho tep tai ve.</summary>
public static class ThumbnailService
{
    private static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".gif", ".bmp" };

    /// <summary>%LOCALAPPDATA%\ChatSystem\cache: anh thu nho va anh goc da xem.</summary>
    public static string CacheDir { get; } = EnsureDir(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatSystem", "cache"));

    /// <summary>Tep thuong duoc luu vao Downloads\ChatSystem.</summary>
    public static string DownloadDir => EnsureDir(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "ChatSystem"));

    public static bool IsImageFile(string path)
        => ImageExts.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static string ThumbPath(long fileId) => Path.Combine(CacheDir, $"thumb_{fileId}.img");

    public static string OriginalPath(long fileId, string name)
        => Path.Combine(CacheDir, $"orig_{fileId}_{SafeName(name)}");

    /// <summary>Nap anh thu nho (decodeWidth px) -> da Freeze nen dung duoc tren moi thread. null neu loi.</summary>
    public static BitmapSource? LoadFile(string path, int decodeWidth)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;          // doc xong dong file ngay
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.DecodePixelWidth = decodeWidth;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    /// <summary>Kich thuoc that cua anh (de dung khung xem truoc dung ti le).</summary>
    public static (int Width, int Height) GetSize(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var f = BitmapFrame.Create(fs, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.None);
            return (f.PixelWidth, f.PixelHeight);
        }
        catch { return (0, 0); }
    }

    public static string SafeName(string name)
    {
        name = Path.GetFileName(name);
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "tep" : name;
    }

    /// <summary>Ten chua ton tai: "bao-cao.pdf" -> "bao-cao (1).pdf" ...</summary>
    public static string UniquePath(string dir, string name)
    {
        name = SafeName(name);
        string path = Path.Combine(dir, name);
        string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
        for (int i = 1; File.Exists(path); i++) path = Path.Combine(dir, $"{stem} ({i}){ext}");
        return path;
    }

    private static string EnsureDir(string dir)
    {
        Directory.CreateDirectory(dir);
        return dir;
    }
}
