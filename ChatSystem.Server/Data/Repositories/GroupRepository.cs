using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Shared.Dtos;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

public sealed class GroupRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int OwnerId { get; set; }
    public int IsDisbanded { get; set; }
    public int RequireApproval { get; set; }
}

/// <summary>Mot dong tren trang quan ly nhom cua Admin.</summary>
public sealed class AdminGroupRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int OwnerId { get; set; }
    public string? OwnerName { get; set; }
    public int IsDisbanded { get; set; }
    public int RequireApproval { get; set; }
    public DateTime? CreatedAt { get; set; }
    public int MemberCount { get; set; }
    public int MessageCount { get; set; }
}

/// <summary>Tin nhan nhom (de kiem tra quyen thu hoi / xoa / reaction / dich).</summary>
public sealed class GroupMessageInfo
{
    public long Id { get; set; }
    public int GroupId { get; set; }
    public int SenderId { get; set; }
    public int IsRecalled { get; set; }
    public int MessageType { get; set; }
    public string? Content { get; set; }
}

public sealed class JoinRequestRow
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public int UserId { get; set; }
    public int RequestedBy { get; set; }
    public int Status { get; set; }
}

/// <summary>
/// Toan bo SQL cua chat nhom nam o day (xem Database/group_chat.sql va group_chat_v2.sql).
/// Cot can co: `Groups`(Id, Name, OwnerId, CreatedAt, IsDisbanded, RequireApproval);
/// GroupMembers(GroupId, UserId, Role, LastReadMessageId); GroupJoinRequests; Messages.GroupId (tin nhom: ReceiverId = NULL).
/// Vai tro: truong nhom = Groups.OwnerId; quan tri vien = GroupMembers.Role = 1; thanh vien = 0.
/// </summary>
public sealed class GroupRepository
{
    private readonly DbConnectionFactory _db;

    public GroupRepository(DbConnectionFactory db) => _db = db;

    private sealed class GroupListRow
    {
        public int GroupId { get; set; }
        public string Name { get; set; } = "";
        public int OwnerId { get; set; }
        public int RequireApproval { get; set; }
        public int MyRole { get; set; }
        public int MemberCount { get; set; }
        public int PendingCount { get; set; }
        public int UnreadCount { get; set; }
        public string? LastMessage { get; set; }
        public int? LastType { get; set; }
        public int? LastRecalled { get; set; }
        public int? LastSenderId { get; set; }
        public string? LastSenderName { get; set; }
        public DateTime? LastMessageTime { get; set; }
    }

    private sealed class HistoryRow
    {
        public long Id { get; set; }
        public int SenderId { get; set; }
        public string? SenderName { get; set; }
        public string? Text { get; set; }
        public int MessageType { get; set; }
        public int IsRecalled { get; set; }
        public DateTime SentAt { get; set; }
        public long? ReplyToMessageId { get; set; }
        public string? ReplyToText { get; set; }
        public string? ReplyToSenderName { get; set; }
        public long? ForwardedFromMessageId { get; set; }
        public string? ForwardedFromSenderName { get; set; }
    }

    // ----------------------------------------------------------------- NHOM
    /// <summary>Tao nhom + them truong nhom va cac thanh vien trong 1 giao dich. Tra ve GroupId.</summary>
    public async Task<int> CreateAsync(int ownerId, string name, IEnumerable<int> memberIds)
    {
        await using var conn = await _db.OpenAsync();
        using var tx = conn.BeginTransaction();

        int groupId = await conn.ExecuteScalarAsync<int>(
            @"INSERT INTO `Groups` (Name, OwnerId) VALUES (@name, @ownerId);
              SELECT LAST_INSERT_ID();", new { name, ownerId }, tx);

        foreach (int uid in memberIds.Append(ownerId).Distinct())
            await conn.ExecuteAsync("INSERT INTO GroupMembers (GroupId, UserId) VALUES (@groupId, @uid)",
                new { groupId, uid }, tx);

        tx.Commit();
        return groupId;
    }

    public async Task<GroupRow?> GetAsync(int groupId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<GroupRow>(
            @"SELECT Id, Name, OwnerId, CAST(IsDisbanded AS SIGNED) AS IsDisbanded,
                     CAST(RequireApproval AS SIGNED) AS RequireApproval
              FROM `Groups` WHERE Id = @groupId", new { groupId });
    }

    private const string GroupListSql = @"
        SELECT g.Id AS GroupId, g.Name, g.OwnerId,
               CAST(g.RequireApproval AS SIGNED) AS RequireApproval,
               CASE WHEN g.OwnerId = @me THEN 2 WHEN gm.Role = 1 THEN 1 ELSE 0 END AS MyRole,
               (SELECT COUNT(*) FROM GroupMembers x WHERE x.GroupId = g.Id) AS MemberCount,
               (SELECT COUNT(*) FROM GroupJoinRequests r WHERE r.GroupId = g.Id AND r.Status = 0) AS PendingCount,
               (SELECT COUNT(*) FROM Messages m2
                 WHERE m2.GroupId = g.Id AND m2.Id > gm.LastReadMessageId AND m2.SenderId <> @me
                   AND m2.IsRecalled = 0
                   AND NOT EXISTS (SELECT 1 FROM MessageDeletions d WHERE d.MessageId = m2.Id AND d.UserId = @me)
               ) AS UnreadCount,
               lm.Content AS LastMessage,
               CAST(lm.MessageType AS SIGNED) AS LastType,
               CAST(lm.IsRecalled AS SIGNED) AS LastRecalled,
               lm.SenderId AS LastSenderId,
               lu.DisplayName AS LastSenderName,
               lm.SentAt AS LastMessageTime
        FROM `Groups` g
        JOIN GroupMembers gm ON gm.GroupId = g.Id AND gm.UserId = @me
        LEFT JOIN Messages lm ON lm.Id = (
              SELECT MAX(m.Id) FROM Messages m
              WHERE m.GroupId = g.Id
                AND NOT EXISTS (SELECT 1 FROM MessageDeletions d WHERE d.MessageId = m.Id AND d.UserId = @me))
        LEFT JOIN Users lu ON lu.Id = lm.SenderId
        WHERE g.IsDisbanded = 0 AND (@groupId IS NULL OR g.Id = @groupId)";

    /// <summary>Cac nhom con hoat dong cua 'me': vai tro, so chua doc (DB), tin cuoi, so yeu cau cho duyet.</summary>
    public async Task<List<GroupDto>> GetForUserAsync(int me)
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<GroupListRow>(GroupListSql, new { me, groupId = (int?)null });
        return rows.Select(ToDto).ToList();
    }

    /// <summary>1 nhom nhin tu goc do 'forUserId' (vai tro, chua doc rieng cua nguoi do).</summary>
    public async Task<GroupDto?> GetDtoAsync(int groupId, int forUserId)
    {
        await using var conn = await _db.OpenAsync();
        var r = await conn.QueryFirstOrDefaultAsync<GroupListRow>(GroupListSql,
            new { me = forUserId, groupId = (int?)groupId });
        return r == null ? null : ToDto(r);
    }

    private static GroupDto ToDto(GroupListRow r) => new()
    {
        GroupId = r.GroupId, Name = r.Name, OwnerId = r.OwnerId, MemberCount = r.MemberCount,
        MyRole = r.MyRole, RequireApproval = r.RequireApproval != 0,
        PendingCount = r.MyRole >= GroupRoles.Admin ? r.PendingCount : 0,
        UnreadCount = r.UnreadCount,
        LastMessage = r.LastRecalled == 1 ? "" : r.LastMessage,
        LastRecalled = r.LastRecalled == 1,
        LastMessageType = r.LastType ?? 0,
        LastSenderId = r.LastSenderId ?? 0, LastSenderName = r.LastSenderName ?? "",
        LastMessageTime = r.LastMessageTime.HasValue
            ? DateTime.SpecifyKind(r.LastMessageTime.Value, DateTimeKind.Utc) : null
    };

    // --------------------------------------------------------- THANH VIEN / VAI TRO
    /// <summary>-1 = khong phai thanh vien (hoac nhom da giai tan); 0 thanh vien; 1 quan tri vien; 2 truong nhom.</summary>
    public async Task<int> GetRoleAsync(int groupId, int userId)
    {
        await using var conn = await _db.OpenAsync();
        int? role = await conn.ExecuteScalarAsync<int?>(
            @"SELECT CASE WHEN g.OwnerId = @userId THEN 2 WHEN gm.Role = 1 THEN 1 ELSE 0 END
              FROM GroupMembers gm
              JOIN `Groups` g ON g.Id = gm.GroupId
              WHERE gm.GroupId = @groupId AND gm.UserId = @userId AND g.IsDisbanded = 0",
            new { groupId, userId });
        return role ?? -1;
    }

    public async Task<bool> IsMemberAsync(int groupId, int userId) => await GetRoleAsync(groupId, userId) >= 0;

    public async Task<List<int>> GetMemberIdsAsync(int groupId)
    {
        await using var conn = await _db.OpenAsync();
        return (await conn.QueryAsync<int>("SELECT UserId FROM GroupMembers WHERE GroupId = @groupId",
            new { groupId })).ToList();
    }

    /// <summary>Quan tri vien + truong nhom (de bao tin / yeu cau cho duyet).</summary>
    public async Task<List<int>> GetAdminIdsAsync(int groupId)
    {
        await using var conn = await _db.OpenAsync();
        return (await conn.QueryAsync<int>(
            @"SELECT gm.UserId FROM GroupMembers gm JOIN `Groups` g ON g.Id = gm.GroupId
              WHERE gm.GroupId = @groupId AND (gm.Role = 1 OR g.OwnerId = gm.UserId)", new { groupId })).ToList();
    }

    public async Task<List<GroupMemberDto>> GetMembersAsync(int groupId)
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<GroupMemberDto>(
            @"SELECT u.Id AS UserId, u.Username, u.DisplayName,
                     CASE WHEN g.OwnerId = u.Id THEN 1 ELSE 0 END AS IsOwner,
                     CASE WHEN g.OwnerId = u.Id OR gm.Role = 1 THEN 1 ELSE 0 END AS IsAdmin
              FROM GroupMembers gm
              JOIN Users u ON u.Id = gm.UserId
              JOIN `Groups` g ON g.Id = gm.GroupId
              WHERE gm.GroupId = @groupId
              ORDER BY IsOwner DESC, IsAdmin DESC, u.DisplayName", new { groupId });
        return rows.ToList();
    }

    /// <summary>Them thanh vien; tin cu cua nhom tinh la "da doc" voi nguoi moi vao.</summary>
    public async Task AddMembersAsync(int groupId, IEnumerable<int> userIds)
    {
        await using var conn = await _db.OpenAsync();
        foreach (int uid in userIds.Distinct())
            await conn.ExecuteAsync(
                @"INSERT INTO GroupMembers (GroupId, UserId, LastReadMessageId)
                  SELECT @groupId, @uid, COALESCE((SELECT MAX(Id) FROM Messages WHERE GroupId = @groupId), 0) FROM DUAL
                  WHERE NOT EXISTS (SELECT 1 FROM GroupMembers WHERE GroupId = @groupId AND UserId = @uid)",
                new { groupId, uid });
    }

    public async Task RemoveMemberAsync(int groupId, int userId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("DELETE FROM GroupMembers WHERE GroupId = @groupId AND UserId = @userId",
            new { groupId, userId });
    }

    public async Task SetRoleAsync(int groupId, int userId, bool isAdmin)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE GroupMembers SET Role = @role WHERE GroupId = @groupId AND UserId = @userId",
            new { groupId, userId, role = isAdmin ? 1 : 0 });
    }

    public async Task SetApprovalAsync(int groupId, bool enabled)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE `Groups` SET RequireApproval = @v WHERE Id = @groupId",
            new { groupId, v = enabled ? 1 : 0 });
    }

    public async Task RenameAsync(int groupId, string name)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE `Groups` SET Name = @name WHERE Id = @groupId",
            new { groupId, name });
    }

    /// <summary>Nguoi ke nhiem khi truong nhom roi nhom: uu tien quan tri vien, sau do thanh vien cu nhat. null = het nguoi.</summary>
    public async Task<int?> PickNextOwnerAsync(int groupId, int excludeUserId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<int?>(
            @"SELECT UserId FROM GroupMembers WHERE GroupId = @groupId AND UserId <> @excludeUserId
              ORDER BY Role DESC, UserId LIMIT 1", new { groupId, excludeUserId });
    }

    public async Task SetOwnerAsync(int groupId, int userId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE `Groups` SET OwnerId = @userId WHERE Id = @groupId", new { groupId, userId });
    }

    public async Task<string> GetDisplayNameAsync(int userId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<string?>("SELECT DisplayName FROM Users WHERE Id = @userId",
            new { userId }) ?? "";
    }

    // ------------------------------------------------------ YEU CAU CHO DUYET
    /// <summary>Tao yeu cau them 'userId' vao nhom (bo qua neu da co yeu cau dang cho). Tra ve true neu tao moi.</summary>
    public async Task<bool> AddRequestAsync(int groupId, int userId, int requestedBy)
    {
        await using var conn = await _db.OpenAsync();
        int n = await conn.ExecuteAsync(
            @"INSERT INTO GroupJoinRequests (GroupId, UserId, RequestedBy, Status)
              SELECT @groupId, @userId, @requestedBy, 0 FROM DUAL
              WHERE NOT EXISTS (SELECT 1 FROM GroupJoinRequests
                                WHERE GroupId = @groupId AND UserId = @userId AND Status = 0)",
            new { groupId, userId, requestedBy });
        return n > 0;
    }

    public async Task<List<GroupRequestDto>> GetPendingAsync(int groupId)
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<GroupRequestDto>(
            @"SELECT r.Id AS RequestId, r.UserId, u.DisplayName AS UserName, u.Username,
                     r.RequestedBy AS RequestedById, b.DisplayName AS RequestedByName
              FROM GroupJoinRequests r
              JOIN Users u ON u.Id = r.UserId
              LEFT JOIN Users b ON b.Id = r.RequestedBy
              WHERE r.GroupId = @groupId AND r.Status = 0
              ORDER BY r.Id", new { groupId });
        return rows.ToList();
    }

    public async Task<JoinRequestRow?> GetRequestAsync(int requestId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<JoinRequestRow>(
            @"SELECT Id, GroupId, UserId, RequestedBy, CAST(Status AS SIGNED) AS Status
              FROM GroupJoinRequests WHERE Id = @requestId", new { requestId });
    }

    /// <summary>status: 1 = da duyet, 2 = tu choi.</summary>
    public async Task ResolveRequestAsync(int requestId, int status)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE GroupJoinRequests SET Status = @status WHERE Id = @requestId",
            new { requestId, status });
    }

    // ------------------------------------------------------------------ TIN
    public async Task<long> InsertMessageAsync(int groupId, int senderId, string content, int type, DateTime sentAtUtc,
        long? replyToMessageId = null, long? forwardedFromMessageId = null)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Messages
                (SenderId, GroupId, MessageType, Content, Status, SentAt, ReplyToMessageId, ForwardedFromMessageId)
              VALUES (@senderId, @groupId, @type, @content, 0, @sentAtUtc, @replyToMessageId, @forwardedFromMessageId);
              SELECT LAST_INSERT_ID();",
            new { senderId, groupId, type, content, sentAtUtc, replyToMessageId, forwardedFromMessageId });
    }

    public async Task<MessageReplyContext?> GetReplyContextAsync(long messageId, int groupId, int me)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<MessageReplyContext>(
            @"SELECT m.Id AS MessageId,
                     CASE WHEN m.IsRecalled <> 0 THEN 'Tin nhắn đã bị thu hồi'
                          WHEN m.MessageType = 1 THEN '[Sticker]'
                          WHEN m.MessageType = 2 THEN '[Hình ảnh]'
                          WHEN m.MessageType = 3 THEN '[Tệp đính kèm]'
                          WHEN m.MessageType = 5 THEN '[Tin nhắn thoại]'
                          ELSE LEFT(m.Content, 160) END AS Text,
                     u.DisplayName AS SenderName
              FROM Messages m JOIN Users u ON u.Id = m.SenderId
              WHERE m.Id = @messageId AND m.GroupId = @groupId
                AND EXISTS (SELECT 1 FROM GroupMembers gm WHERE gm.GroupId = @groupId AND gm.UserId = @me)
                AND NOT EXISTS (SELECT 1 FROM MessageDeletions d
                                WHERE d.MessageId = m.Id AND d.UserId = @me)",
            new { messageId, groupId, me });
    }

    public async Task<GroupMessageInfo?> GetMessageAsync(long messageId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<GroupMessageInfo>(
            @"SELECT Id, GroupId, SenderId, CAST(IsRecalled AS SIGNED) AS IsRecalled,
                     CAST(MessageType AS SIGNED) AS MessageType, Content
              FROM Messages WHERE Id = @messageId AND GroupId IS NOT NULL", new { messageId });
    }

    public async Task RecallAsync(long messageId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Messages SET IsRecalled = 1 WHERE Id = @messageId AND GroupId IS NOT NULL",
            new { messageId });
    }

    public async Task<bool> IsDeletedForUserAsync(long messageId, int userId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT EXISTS(SELECT 1 FROM MessageDeletions WHERE MessageId = @messageId AND UserId = @userId)",
            new { messageId, userId }) != 0;
    }

    /// <summary>Danh dau da doc toi tin moi nhat cua nhom (luu trong DB nen khong mat khi dang nhap lai).</summary>
    public async Task MarkReadAsync(int groupId, int userId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            @"UPDATE GroupMembers
              SET LastReadMessageId = COALESCE((SELECT MAX(m.Id) FROM Messages m WHERE m.GroupId = @groupId), 0)
              WHERE GroupId = @groupId AND UserId = @userId", new { groupId, userId });
    }

    /// <summary>Toi da 'limit' tin gan nhat (cu -> moi), kem ten nguoi gui. Bo tin 'me' da xoa o phia minh.</summary>
    public async Task<List<ChatMessageDto>> GetHistoryAsync(int groupId, int me, long? beforeId, int limit)
    {
        long before = beforeId ?? long.MaxValue;
        await using var conn = await _db.OpenAsync();
        var rows = (await conn.QueryAsync<HistoryRow>(
            @"SELECT m.Id, m.SenderId, u.DisplayName AS SenderName, m.Content AS Text,
                     CAST(m.MessageType AS SIGNED) AS MessageType,
                     CAST(m.IsRecalled AS SIGNED) AS IsRecalled, m.SentAt, m.ReplyToMessageId,
                     CASE WHEN parent.Id IS NULL THEN NULL
                          WHEN parent.IsRecalled <> 0 THEN 'Tin nhắn đã bị thu hồi'
                          WHEN parent.MessageType = 1 THEN '[Sticker]'
                          WHEN parent.MessageType = 2 THEN '[Hình ảnh]'
                          WHEN parent.MessageType = 3 THEN '[Tệp đính kèm]'
                          WHEN parent.MessageType = 5 THEN '[Tin nhắn thoại]'
                          ELSE LEFT(parent.Content, 160) END AS ReplyToText,
                     replySender.DisplayName AS ReplyToSenderName,
                     m.ForwardedFromMessageId, forwardSender.DisplayName AS ForwardedFromSenderName
              FROM Messages m
              LEFT JOIN Users u ON u.Id = m.SenderId
              LEFT JOIN Messages parent ON parent.Id = m.ReplyToMessageId
              LEFT JOIN Users replySender ON replySender.Id = parent.SenderId
              LEFT JOIN Messages forwarded ON forwarded.Id = m.ForwardedFromMessageId
              LEFT JOIN Users forwardSender ON forwardSender.Id = forwarded.SenderId
              WHERE m.GroupId = @groupId AND m.Id < @before
                AND NOT EXISTS (SELECT 1 FROM MessageDeletions d WHERE d.MessageId = m.Id AND d.UserId = @me)
              ORDER BY m.Id DESC
              LIMIT @limit", new { groupId, me, before, limit })).ToList();
        rows.Reverse();

        return rows.Select(r => new ChatMessageDto
        {
            MessageId = r.Id, FromUserId = r.SenderId, ToUserId = 0, GroupId = groupId,
            SenderName = r.SenderName ?? "",
            Text = r.IsRecalled != 0 ? "" : r.Text ?? "",
            Type = r.MessageType, IsRecalled = r.IsRecalled != 0, Status = 0,
            SentAt = DateTime.SpecifyKind(r.SentAt, DateTimeKind.Utc),
            ReplyToMessageId = r.ReplyToMessageId,
            ReplyToText = r.ReplyToText ?? "",
            ReplyToSenderName = r.ReplyToSenderName ?? "",
            IsForwarded = r.ForwardedFromMessageId.HasValue,
            ForwardedFromSenderName = r.ForwardedFromSenderName ?? ""
        }).ToList();
    }

    public async Task<List<ChatMessageDto>> SearchAsync(int groupId, int me, string keyword, int limit)
    {
        string pattern = "%" + keyword.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<HistoryRow>(
            @"SELECT m.Id, m.SenderId, u.DisplayName AS SenderName, m.Content AS Text,
                     CAST(m.MessageType AS SIGNED) AS MessageType,
                     CAST(m.IsRecalled AS SIGNED) AS IsRecalled, m.SentAt, m.ReplyToMessageId,
                     NULL AS ReplyToText, NULL AS ReplyToSenderName,
                     m.ForwardedFromMessageId, forwardSender.DisplayName AS ForwardedFromSenderName
              FROM Messages m
              LEFT JOIN Users u ON u.Id = m.SenderId
              LEFT JOIN Messages forwarded ON forwarded.Id = m.ForwardedFromMessageId
              LEFT JOIN Users forwardSender ON forwardSender.Id = forwarded.SenderId
              WHERE m.GroupId = @groupId AND m.IsRecalled = 0 AND m.MessageType = @textType
                AND m.Content LIKE @pattern ESCAPE '\\'
                AND NOT EXISTS (SELECT 1 FROM MessageDeletions d
                                WHERE d.MessageId = m.Id AND d.UserId = @me)
              ORDER BY m.Id DESC LIMIT @limit",
            new { groupId, me, pattern, limit, textType = ChatMessageTypes.Text });

        return rows.Select(r => new ChatMessageDto
        {
            MessageId = r.Id, FromUserId = r.SenderId, ToUserId = 0, GroupId = groupId,
            SenderName = r.SenderName ?? "", Text = r.Text ?? "", Type = r.MessageType,
            SentAt = DateTime.SpecifyKind(r.SentAt, DateTimeKind.Utc),
            ReplyToMessageId = r.ReplyToMessageId, IsForwarded = r.ForwardedFromMessageId.HasValue,
            ForwardedFromSenderName = r.ForwardedFromSenderName ?? ""
        }).ToList();
    }

    // ----------------------------------------------------------------- ADMIN
    public async Task<List<AdminGroupRow>> GetAllForAdminAsync()
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<AdminGroupRow>(
            @"SELECT g.Id, g.Name, g.OwnerId, o.Username AS OwnerName,
                     CAST(g.IsDisbanded AS SIGNED) AS IsDisbanded,
                     CAST(g.RequireApproval AS SIGNED) AS RequireApproval, g.CreatedAt,
                     (SELECT COUNT(*) FROM GroupMembers x WHERE x.GroupId = g.Id) AS MemberCount,
                     (SELECT COUNT(*) FROM Messages m WHERE m.GroupId = g.Id) AS MessageCount
              FROM `Groups` g
              LEFT JOIN Users o ON o.Id = g.OwnerId
              ORDER BY g.IsDisbanded, g.Id DESC");
        return rows.ToList();
    }

    /// <summary>Giai tan: danh dau IsDisbanded. Giu lai thanh vien va tin nhan de Admin con tra cuu.</summary>
    public async Task DisbandAsync(int groupId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE `Groups` SET IsDisbanded = 1 WHERE Id = @groupId", new { groupId });
    }
}
