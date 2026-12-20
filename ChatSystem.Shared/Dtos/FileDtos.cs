using System.Text;

namespace ChatSystem.Shared.Dtos;

public static class FileLimits
{
    public const long MaxFileSizeBytes = 50L * 1024 * 1024;   // 50 MB / tep
    public const int ChunkSize = 64 * 1024;                   // moi goi tin file toi da 64 KB (+16 byte ma truyen)
}

/// <summary>Client->Server (File_Transfer_Start): xin gui 1 tep cho ToUserId.</summary>
public sealed class FileStartRequest
{
    public int ToUserId { get; set; }            // chat 1-1
    public int GroupId { get; set; }             // > 0: gui vao nhom (ToUserId bo qua)
    public string FileName { get; set; } = "";
    public long FileSize { get; set; }
    public string TempId { get; set; } = "";
    public long? ReplyToMessageId { get; set; }
}

public sealed class FileStartResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public string UploadId { get; set; } = "";   // Guid dang "N"
    public int ChunkSize { get; set; }
}

/// <summary>Client->Server (File_Download). TransferId do Client sinh de dang ky nhan chunk TRUOC khi gui yeu cau.</summary>
public sealed class FileDownloadRequest
{
    public long FileId { get; set; }
    public bool Thumbnail { get; set; }          // true: chi lay anh thu nho (nhe) de xem truoc trong khung chat
    public string TransferId { get; set; } = "";
}

public sealed class FileDownloadStart
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public long FileId { get; set; }
    public string FileName { get; set; } = "";
    public long Size { get; set; }               // so byte se nhan
}

/// <summary>Noi dung (JSON) nam trong Messages.Content cua tin Image / File.</summary>
public sealed class FileAttachmentDto
{
    public long FileId { get; set; }
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public string Mime { get; set; } = "";
    public bool IsImage { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
