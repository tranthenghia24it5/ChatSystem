using System;
using System.Collections.Generic;

namespace ChatSystem.Shared.Dtos;

public static class GroupLimits
{
    public const int MaxNameLength = 50;
    public const int MaxMembers = 50;
}

public sealed class GroupRemoveMemberRequest
{
    public int GroupId { get; set; }
    public int UserId { get; set; }
}

public sealed class GroupRenameRequest
{
    public int GroupId { get; set; }
    public string Name { get; set; } = "";
}

public sealed class GroupMemberDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsOwner { get; set; }
    public bool IsAdmin { get; set; }       // quan tri vien (truong nhom cung tinh la quan tri vien)
}

/// <summary>Vai tro cua 1 nguoi trong nhom.</summary>
public static class GroupRoles
{
    public const int Member = 0;
    public const int Admin = 1;
    public const int Owner = 2;
}

/// <summary>Mot nhom kem tin cuoi (dung cho danh sach doan chat).</summary>
public sealed class GroupDto
{
    public int GroupId { get; set; }
    public string Name { get; set; } = "";
    public int OwnerId { get; set; }
    public int MemberCount { get; set; }
    public int MyRole { get; set; }                  // GroupRoles, tinh cho nguoi nhan DTO
    public bool RequireApproval { get; set; }        // bat: thanh vien thuong them ban phai cho QTV duyet
    public int PendingCount { get; set; }            // so yeu cau cho duyet (chi co y nghia voi QTV)
    public int UnreadCount { get; set; }             // so tin chua doc cua nguoi nhan DTO (luu trong DB)
    public bool LastRecalled { get; set; }
    public string? LastMessage { get; set; }
    public int LastMessageType { get; set; }
    public int LastSenderId { get; set; }
    public string LastSenderName { get; set; } = "";
    public DateTime? LastMessageTime { get; set; }   // UTC
}

public sealed class GroupCreateRequest
{
    public string Name { get; set; } = "";
    public List<int> MemberIds { get; set; } = new();   // khong gom chinh minh
}

/// <summary>Phan hoi tao nhom / them thanh vien: Group la trang thai moi nhat cua nhom.</summary>
public sealed class GroupResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public GroupDto? Group { get; set; }
}

public sealed class GroupListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<GroupDto> Groups { get; set; } = new();
}

public sealed class GroupMembersResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<GroupMemberDto> Members { get; set; } = new();
}

/// <summary>Client->Server (Group_Send). Type: ChatMessageTypes.Text hoac Sticker.</summary>
public sealed class GroupSendDto
{
    public int GroupId { get; set; }
    public string Text { get; set; } = "";
    public string TempId { get; set; } = "";
    public int Type { get; set; }
    public long? ReplyToMessageId { get; set; }
}

public sealed class GroupHistoryRequest
{
    public int GroupId { get; set; }
    public long? BeforeMessageId { get; set; }
    public int Limit { get; set; } = 50;
}

/// <summary>Dung cho Group_Members va Group_Leave.</summary>
public sealed class GroupIdRequest
{
    public int GroupId { get; set; }
}

public sealed class GroupAddMembersRequest
{
    public int GroupId { get; set; }
    public List<int> MemberIds { get; set; } = new();
}

public sealed class GroupTypingDto
{
    public int GroupId { get; set; }
    public int UserId { get; set; }          // Server dien khi day cho thanh vien khac
    public string UserName { get; set; } = "";
    public bool IsTyping { get; set; }
}

/// <summary>Client->Server (Group_SetRole): IsAdmin true = bo nhiem QTV, false = go QTV.</summary>
public sealed class GroupRoleRequest
{
    public int GroupId { get; set; }
    public int UserId { get; set; }
    public bool IsAdmin { get; set; }
}

public sealed class GroupApprovalRequest
{
    public int GroupId { get; set; }
    public bool Enabled { get; set; }
}

/// <summary>Mot yeu cau them thanh vien dang cho quan tri vien duyet.</summary>
public sealed class GroupRequestDto
{
    public int RequestId { get; set; }
    public int UserId { get; set; }                  // nguoi duoc moi vao nhom
    public string UserName { get; set; } = "";
    public string Username { get; set; } = "";
    public int RequestedById { get; set; }
    public string RequestedByName { get; set; } = "";
}

public sealed class GroupRequestsResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<GroupRequestDto> Requests { get; set; } = new();
}

public sealed class GroupRespondRequest
{
    public int GroupId { get; set; }
    public int RequestId { get; set; }
    public bool Approve { get; set; }
}

/// <summary>Server->Client (Group_Notify). Kind: created | updated | disbanded | removed.</summary>
public sealed class GroupNotifyDto
{
    public string Kind { get; set; } = "";
    public int GroupId { get; set; }
    public string Message { get; set; } = "";
    public GroupDto? Group { get; set; }
}
