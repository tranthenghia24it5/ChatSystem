using System;
using System.Collections.Generic;

namespace ChatSystem.Shared.Dtos;

public static class ProfileLimits
{
    public const int MaxDisplayName = 50;
    public const int MaxBio = 150;
    public const int MaxPhone = 20;
    public const int MaxAvatarUploadBytes = 1024 * 1024;   // anh dai dien Client gui toi da 1 MB (da thu nho 256x256 nen ~20-60 KB)
    public const int AvatarSize = 256;
}

/// <summary>0 = chua cho biet, 1 = nam, 2 = nu, 3 = khac.</summary>
public static class Genders
{
    public const int Unspecified = 0;
    public const int Male = 1;
    public const int Female = 2;
    public const int Other = 3;

    public static string Name(int g) => g switch { 1 => "Nam", 2 => "Nữ", 3 => "Khác", _ => "Chưa cho biết" };
}

public sealed class ProfileDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Bio { get; set; } = "";
    public int Gender { get; set; }
    public string? BirthDate { get; set; }            // "yyyy-MM-dd"; chi chu nhan + ban be thay
    public string? Phone { get; set; }                // chi chu nhan + ban be thay
    public int AvatarVersion { get; set; }            // 0 = chua co anh
    public DateTime CreatedAt { get; set; }           // UTC
    public DateTime? LastSeenAt { get; set; }         // UTC
    public bool IsOnline { get; set; }
    public int FriendCount { get; set; }
    public int GroupCount { get; set; }               // chi chu nhan thay
    public int MutualFriends { get; set; }
    public bool IsFriend { get; set; }
    public bool IsSelf { get; set; }
}

public sealed class ProfileRequest
{
    public int UserId { get; set; }
}

public sealed class ProfileResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public ProfileDto? Profile { get; set; }
}

/// <summary>Client->Server (Profile_Update): thay toan bo cac truong co the sua.</summary>
public sealed class ProfileUpdateRequest
{
    public string DisplayName { get; set; } = "";
    public string Bio { get; set; } = "";
    public int Gender { get; set; }
    public string? BirthDate { get; set; }            // "yyyy-MM-dd" hoac null
    public string? Phone { get; set; }
}

/// <summary>Client->Server (Profile_SetAvatar): anh JPEG da thu nho; Server giai ma lai va chuan hoa 256x256.</summary>
public sealed class AvatarUploadRequest
{
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public int GroupId { get; set; }                   // > 0: doi anh cua NHOM (chi truong nhom / quan tri vien); 0 = anh cua chinh minh
}

public sealed class RemoveAvatarRequest
{
    public int GroupId { get; set; }                   // > 0: xoa anh nhom; 0 = anh cua chinh minh
}

public sealed class AvatarQueryItem
{
    /// <summary>Id nguoi dung (> 0) hoac -GroupId (am) cho anh dai dien cua nhom.</summary>
    public int UserId { get; set; }
    public int KnownVersion { get; set; } = -1;       // phien ban Client dang co (-1 = chua co gi)
}

public sealed class AvatarsRequest
{
    public List<AvatarQueryItem> Items { get; set; } = new();
}

public sealed class AvatarItemDto
{
    public int UserId { get; set; }
    public int Version { get; set; }
    public bool HasAvatar { get; set; }
    public bool NotModified { get; set; }              // KnownVersion trung Version: khong gui lai du lieu
    public byte[]? Data { get; set; }                  // JPEG 256x256
}

public sealed class AvatarsResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<AvatarItemDto> Items { get; set; } = new();
}

public sealed class ChangePasswordRequest
{
    public string OldPasswordHash { get; set; } = "";   // Client-side SHA256 pre-hash
    public string NewPasswordHash { get; set; } = "";
}

/// <summary>Server->Client (Profile_Changed): 1 nguoi ban vua doi thong tin hien thi.</summary>
public sealed class ProfileChangedDto
{
    public int UserId { get; set; }
    public string DisplayName { get; set; } = "";
    public int AvatarVersion { get; set; }
}
