using System;
using System.Collections.Generic;

namespace ChatSystem.Shared.Dtos;

public sealed class SimpleResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
}

/// <summary>Relation: 0 = chua ket ban, 1 = minh da gui loi moi, 2 = ho moi minh, 3 = ban be.</summary>
public sealed class UserSearchResultDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsOnline { get; set; }
    public int Relation { get; set; }
}

public sealed class FriendSearchRequest
{
    public string Keyword { get; set; } = "";
}

public sealed class FriendSearchResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<UserSearchResultDto> Users { get; set; } = new();
}

public sealed class FriendRequestRequest
{
    public int TargetUserId { get; set; }
}

public sealed class FriendRespondRequest
{
    public int FromUserId { get; set; }
    public bool Accept { get; set; }
}

public sealed class FriendDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? Nickname { get; set; }
    public bool IsOnline { get; set; }
    public string? LastMessage { get; set; }
    public DateTime? LastMessageTime { get; set; }   // UTC
    public bool LastMessageFromMe { get; set; }
    public int UnreadCount { get; set; }
}

public sealed class FriendRequestDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public DateTime CreatedAt { get; set; }          // UTC
}

public sealed class FriendListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<FriendDto> Friends { get; set; } = new();
    public List<FriendRequestDto> PendingRequests { get; set; } = new();
}

/// <summary>Kind: "request" (co loi moi moi) hoac "accepted" (loi moi cua minh da duoc chap nhan).</summary>
public sealed class FriendNotifyDto
{
    public string Kind { get; set; } = "";
    public int UserId { get; set; }
}

/// <summary>Client->Server (Friend_SetNickname): Nickname rong = xoa biet danh. Chi nguoi dat thay.</summary>
public sealed class FriendNicknameRequest
{
    public int FriendUserId { get; set; }
    public string? Nickname { get; set; }
}

public sealed class PresenceDto
{
    public int UserId { get; set; }
    public bool IsOnline { get; set; }
}