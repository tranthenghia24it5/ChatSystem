using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO.Compression;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChatSystem.Server.Core;

namespace ChatSystem.Server.Services;

/// <summary>1 luot upload dang do (file tam trong Storage/tmp cho den khi du dung so byte).</summary>
public sealed class UploadState
{
    public Guid Id { get; init; }
    public int UserId { get; init; }
    public int ToUserId { get; init; }
    public int GroupId { get; init; }          // > 0: gui vao nhom
    public string TempId { get; init; } = "";
    public long? ReplyToMessageId { get; init; }
    public string FileName { get; init; } = "";
    public long Size { get; init; }
    public string TempPath { get; init; } = "";
    public FileStream Stream { get; init; } = null!;
    public long Written { get; set; }
    public DateTime LastActivity { get; set; } = DateTime.UtcNow;
}

public sealed record StoredFile(string StoredPath, string? ThumbPath, string Mime, bool IsImage, int Width, int Height);

/// <summary>
/// Luu tep len dia: Storage/tmp (dang upload) -> Storage/yyyyMM/{guid}{.ext} (hoan tat).
/// Ten that cua nguoi dung chi luu trong DB, ten tren dia la GUID nen khong the ghi de / di chuyen thu muc.
/// Anh: tao anh thu nho 360px (dung WPF imaging) de Client xem truoc nhanh trong khung chat.
/// </summary>
public sealed class FileStorageService
{
    private const int MaxActivePerUser = 3;
    private const long MaxImageDecodeBytes = 25L * 1024 * 1024;   // anh to hon nay coi nhu tep thuong
    private const int ThumbSize = 360;
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(10);

    private static readonly Dictionary<string, string> MimeByExt = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".gif"] = "image/gif",
        [".bmp"] = "image/bmp", [".webp"] = "image/webp", [".pdf"] = "application/pdf",
        [".txt"] = "text/plain", [".zip"] = "application/zip", [".rar"] = "application/vnd.rar",
        [".7z"] = "application/x-7z-compressed", [".mp3"] = "audio/mpeg", [".wav"] = "audio/wav",
        [".mp4"] = "video/mp4",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    };

    private readonly ConcurrentDictionary<Guid, UploadState> _uploads = new();
    private readonly ServerLog _log;

    public string Root { get; }
    private string TempDir => Path.Combine(Root, "tmp");

    public int ActiveUploads => _uploads.Count;

    public FileStorageService(ServerConfig config, ServerLog log)
    {
        _log = log;
        Root = Path.GetFullPath(Path.IsPathRooted(config.StoragePath)
            ? config.StoragePath
            : Path.Combine(AppContext.BaseDirectory, config.StoragePath));
        Directory.CreateDirectory(TempDir);
        CleanTempDir();
    }

    // ------------------------------------------------------------------ UPLOAD
    /// <summary>Tra ve null neu nguoi dung dang upload qua nhieu tep cung luc.</summary>
    public UploadState? Begin(int userId, int toUserId, int groupId, string tempId, string fileName, long size,
        long? replyToMessageId = null)
    {
        SweepStale();
        if (!IsSupportedFileName(fileName)) return null;
        if (_uploads.Values.Count(u => u.UserId == userId) >= MaxActivePerUser) return null;

        var id = Guid.NewGuid();
        string tempPath = Path.Combine(TempDir, id.ToString("N") + ".part");
        var state = new UploadState
        {
            Id = id, UserId = userId, ToUserId = toUserId, GroupId = groupId, TempId = tempId,
            FileName = SanitizeName(fileName), ReplyToMessageId = replyToMessageId, Size = size, TempPath = tempPath,
            Stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true)
        };
        _uploads[id] = state;
        return state;
    }

    public UploadState? Get(Guid id, int userId)
        => _uploads.TryGetValue(id, out var s) && s.UserId == userId ? s : null;

    public async Task AppendAsync(UploadState s, ReadOnlyMemory<byte> data)
    {
        await s.Stream.WriteAsync(data).ConfigureAwait(false);
        s.Written += data.Length;
        s.LastActivity = DateTime.UtcNow;
    }

    /// <summary>Dong file tam, chuyen vao kho chinh, tao anh thu nho neu la anh.</summary>
    public async Task<StoredFile> FinishAsync(UploadState s)
    {
        _uploads.TryRemove(s.Id, out _);
        await s.Stream.FlushAsync().ConfigureAwait(false);
        await s.Stream.DisposeAsync().ConfigureAwait(false);

        string ext = SafeExtension(s.FileName);
        string sub = DateTime.UtcNow.ToString("yyyyMM");
        string name = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.Combine(Root, sub));

        string rel = $"{sub}/{name}{ext}";
        string full = Resolve(rel);
        File.Move(s.TempPath, full);

        if (!await Task.Run(() => HasValidFileContent(full, ext)).ConfigureAwait(false))
        {
            File.Delete(full);
            throw new InvalidDataException("Loại tệp không khớp với nội dung thực tế.");
        }

        string mime = MimeByExt.TryGetValue(ext, out var m) ? m : "application/octet-stream";

        // WPF imaging khong can UI thread nhung phai tao + dung tren CUNG 1 thread -> gom het trong 1 Task
        string? thumbRel = null;
        bool isImage = false;
        int w = 0, h = 0;
        if (mime.StartsWith("image/") && mime != "image/webp" && s.Size <= MaxImageDecodeBytes)
        {
            string thumbExt = (ext is ".png" or ".gif") ? ".png" : ".jpg";
            string relThumb = $"{sub}/{name}_thumb{thumbExt}";
            (isImage, w, h) = await Task.Run(() => TryMakeThumbnail(full, Resolve(relThumb), thumbExt == ".png"))
                .ConfigureAwait(false);
            if (isImage) thumbRel = relThumb;
        }

        return new StoredFile(rel, thumbRel, mime, isImage, w, h);
    }

    public void Abort(UploadState s)
    {
        _uploads.TryRemove(s.Id, out _);
        try { s.Stream.Dispose(); } catch { }
        try { File.Delete(s.TempPath); } catch { }
    }

    public void DeleteStored(StoredFile f)
    {
        try { File.Delete(Resolve(f.StoredPath)); } catch { }
        if (f.ThumbPath != null) try { File.Delete(Resolve(f.ThumbPath)); } catch { }
    }

    // ---------------------------------------------------------------- DOWNLOAD
    /// <summary>Duong dan day du tu duong dan tuong doi trong DB (chan thoat ra ngoai thu muc Storage).</summary>
    public string Resolve(string relativePath)
    {
        string full = Path.GetFullPath(Path.Combine(Root, relativePath));
        if (!full.StartsWith(Root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Duong dan tep khong hop le.");
        return full;
    }

    // ----------------------------------------------------------------- HELPERS
    public static string SanitizeName(string name)
    {
        name = Path.GetFileName((name ?? "").Replace('\\', '/'));
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Trim().TrimEnd('.');
        if (name.Length == 0) name = "tep";
        if (name.Length > 100)
        {
            string ext = Path.GetExtension(name);
            if (ext.Length > 10) ext = "";
            name = name[..(100 - ext.Length)] + ext;
        }
        return name;
    }

    private static string SafeExtension(string fileName)
    {
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext.Length is >= 2 and <= 10 && ext.Skip(1).All(char.IsLetterOrDigit) ? ext : "";
    }

    public static bool IsSupportedFileName(string fileName)
        => MimeByExt.ContainsKey(SafeExtension(SanitizeName(fileName)));

    private static bool HasValidFileContent(string path, string extension)
    {
        byte[] header = new byte[16];
        using (var stream = File.OpenRead(path))
        {
            int count = stream.Read(header, 0, header.Length);
            if (count < 4) return false;
        }

        bool Is(byte[] signature) => header.AsSpan(0, signature.Length).SequenceEqual(signature);
        bool isZip = Is(new byte[] { 0x50, 0x4B, 0x03, 0x04 })
                     || Is(new byte[] { 0x50, 0x4B, 0x05, 0x06 })
                     || Is(new byte[] { 0x50, 0x4B, 0x07, 0x08 });

        return extension switch
        {
            ".jpg" or ".jpeg" => Is(new byte[] { 0xFF, 0xD8, 0xFF }),
            ".png" => Is(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".gif" => Is(Encoding.ASCII.GetBytes("GIF87a")) || Is(Encoding.ASCII.GetBytes("GIF89a")),
            ".bmp" => Is(Encoding.ASCII.GetBytes("BM")),
            ".webp" => Is(Encoding.ASCII.GetBytes("RIFF")) && Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            ".pdf" => Is(Encoding.ASCII.GetBytes("%PDF-")),
            ".zip" or ".docx" or ".xlsx" or ".pptx" => isZip && IsValidOfficeArchive(path, extension),
            ".rar" => Is(Encoding.ASCII.GetBytes("Rar!\x1A\x07")),
            ".7z" => Is(new byte[] { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C }),
            ".mp3" => Is(Encoding.ASCII.GetBytes("ID3")) || (header[0] == 0xFF && (header[1] & 0xE0) == 0xE0),
            ".wav" => Is(Encoding.ASCII.GetBytes("RIFF")) && Encoding.ASCII.GetString(header, 8, 4) == "WAVE",
            ".mp4" => Encoding.ASCII.GetString(header, 4, 4) == "ftyp",
            ".doc" or ".xls" or ".ppt" => Is(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }),
            ".txt" => !header.AsSpan(0, 16).Contains((byte)0),
            _ => false
        };
    }

    private static bool IsValidOfficeArchive(string path, string extension)
    {
        if (extension == ".zip") return true;

        try
        {
            using var archive = ZipFile.OpenRead(path);
            string requiredEntry = extension switch
            {
                ".docx" => "word/document.xml",
                ".xlsx" => "xl/workbook.xml",
                ".pptx" => "ppt/presentation.xml",
                _ => ""
            };
            return archive.GetEntry("[Content_Types].xml") != null && archive.GetEntry(requiredEntry) != null;
        }
        catch (InvalidDataException) { return false; }
    }

    private static (bool ok, int w, int h) TryMakeThumbnail(string path, string thumbPath, bool png)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var decoder = BitmapDecoder.Create(fs,
                BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];
            int w = frame.PixelWidth, h = frame.PixelHeight;
            if (w <= 0 || h <= 0) return (false, 0, 0);

            double scale = Math.Min(1.0, (double)ThumbSize / Math.Max(w, h));
            BitmapSource src = frame;
            if (scale < 1.0) src = new TransformedBitmap(src, new ScaleTransform(scale, scale));
            src = new FormatConvertedBitmap(src, png ? PixelFormats.Bgra32 : PixelFormats.Bgr32, null, 0);

            BitmapEncoder enc = png ? new PngBitmapEncoder() : new JpegBitmapEncoder { QualityLevel = 82 };
            enc.Frames.Add(BitmapFrame.Create(src));
            using var o = File.Create(thumbPath);
            enc.Save(o);
            return (true, w, h);
        }
        catch
        {
            try { File.Delete(thumbPath); } catch { }
            return (false, 0, 0);       // khong giai ma duoc -> gui nhu tep thuong
        }
    }

    private void SweepStale()
    {
        foreach (var s in _uploads.Values.Where(u => DateTime.UtcNow - u.LastActivity > StaleAfter).ToList())
        {
            _log.Warn($"Huy upload treo cua user #{s.UserId}: {s.FileName}");
            Abort(s);
        }
    }

    private void CleanTempDir()
    {
        try { foreach (var f in Directory.GetFiles(TempDir)) File.Delete(f); } catch { }
    }
}
