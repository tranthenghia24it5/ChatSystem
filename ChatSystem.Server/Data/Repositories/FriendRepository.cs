using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Shared.Dtos;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

/// <summary>
/// Bang Friends luu moi quan he THEO HUONG: (UserId -> FriendId).
/// Pending: 1 dong (nguoi gui -> nguoi nhan, Status 0).
/// Chap nhan: dong do thanh Status 1 va them dong nguoc lai (Status 1), de moi ben co biet danh rieng.
/// </summary>
public sealed class FriendRepository
{
    private readonly DbConnectionFactory _db;

    public FriendRepository(DbConnectionFactory db) => _db = db;

    private sealed class FriendRow
    {
        public int UserId { get; set; }
        public string Username { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string? Nickname { get; set; }
        public string? LastMessage { get; set; }
        public int? LastType { get; set; }
        public int? LastRecalled { get; set; }
        public DateTime? LastMessageTime { get; set; }
        public int LastFromMe { get; set; }
        public int UnreadCount { get; set; }
    }

    private sealed class RelationRow
    {
        public int UserId { get; set; }
        public int Status { get; set; }
    }

    public async Task<List<UserSearchResultDto>> SearchAsync(int me, string keyword)
    {
        // Escape ky tu dac biet cua LIKE de nguoi dung go % hay _ van tim dung nghia den
        string like = "%" + keyword.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<UserSearchResultDto>(
            @"SELECT u.Id AS UserId, u.Username, u.DisplayName,
                     CASE WHEN fo.Status = 1 THEN 3
                          WHEN fo.UserId IS NOT NULL AND fo.Status = 0 THEN 1
                          WHEN fi.UserId IS NOT NULL AND fi.Status = 0 THEN 2
                          ELSE 0 END AS Relation
              FROM Users u
              LEFT JOIN Friends fo ON fo.UserId = @me AND fo.FriendId = u.Id
              LEFT JOIN Friends fi ON fi.UserId = u.Id AND fi.FriendId = @me
              WHERE u.Id <> @me AND u.IsBanned = 0
                AND (u.Username LIKE @like OR u.DisplayName LIKE @like)
              ORDER BY u.DisplayName
              LIMIT 20",
            new { me, like });
        return rows.ToList();
    }

    public async Task<bool> UserActiveAsync(int userId)
    {
        await using var conn = await _db.OpenAsync();
        int n = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Users WHERE Id = @userId AND IsBanned = 0", new { userId });
        return n > 0;
    }

    /// <summary>Tra ve trang thai dong (me -> other) va dong (other -> me); null neu khong co.</summary>
    public async Task<(int? Outgoing, int? Incoming)> GetRelationAsync(int me, int other)
    {
        await using var conn = await _db.OpenAsync();
        var rows = (await conn.QueryAsync<RelationRow>(
            @"SELECT UserId, Status FROM Friends
              WHERE (UserId = @me AND FriendId = @other) OR (UserId = @other AND FriendId = @me)",
            new { me, other })).ToList();

        int? outgoing = rows.Where(r => r.UserId == me).Select(r => (int?)r.Status).FirstOrDefault();
        int? incoming = rows.Where(r => r.UserId == other).Select(r => (int?)r.Status).FirstOrDefault();
        return (outgoing, incoming);
    }

    public async Task CreateRequestAsync(int me, int target)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "INSERT INTO Friends (UserId, FriendId, Status) VALUES (@me, @target, 0)",
            new { me, target });
    }

    /// <summary>Chap nhan loi moi cua fromId gui cho me. false neu khong co loi moi nao dang cho.</summary>
    public async Task<bool> AcceptAsync(int me, int fromId)
    {
        await using var conn = await _db.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        int updated = await conn.ExecuteAsync(
            "UPDATE Friends SET Status = 1 WHERE UserId = @fromId AND FriendId = @me AND Status = 0",
            new { me, fromId }, tx);
        if (updated == 0)
        {
            await tx.RollbackAsync();
            return false;
        }

        await conn.ExecuteAsync(
            @"INSERT INTO Friends (UserId, FriendId, Status) VALUES (@me, @fromId, 1)
              ON DUPLICATE KEY UPDATE Status = 1",
            new { me, fromId }, tx);

        await tx.CommitAsync();
        return true;
    }

    public async Task<bool> RejectAsync(int me, int fromId)
    {
        await using var conn = await _db.OpenAsync();
        int n = await conn.ExecuteAsync(
            "DELETE FROM Friends WHERE UserId = @fromId AND FriendId = @me AND Status = 0",
            new { me, fromId });
        return n > 0;
    }

    public async Task<List<FriendRequestDto>> GetPendingAsync(int me)
    {
        await using var conn = await _db.OpenAsync();
        var rows = (await conn.QueryAsync<FriendRequestDto>(
            @"SELECT u.Id AS UserId, u.Username, u.DisplayName, f.CreatedAt
              FROM Friends f JOIN Users u ON u.Id = f.UserId
              WHERE f.FriendId = @me AND f.Status = 0
              ORDER BY f.CreatedAt DESC",
            new { me })).ToList();

        foreach (var r in rows) r.CreatedAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc);
        return rows;
    }

    private const string RecalledPreview = "Tin nhắn đã bị thu hồi";
    private const string StickerPreview = "[Sticker]";
    private const string ImagePreview = "[Hình ảnh]";
    private const string FilePreview = "[Tệp đính kèm]";
    private const string VoiceMessagePreview = "[Tin nhắn thoại]";

    /// <summary>
    /// Danh sach ban be kem tin cuoi va so tin chua doc (dung cho cot "Doan chat").
    /// Tin cuoi: tin thu hoi hien "Tin nhan da bi thu hoi", sticker hien "[Sticker]",
    /// tin ma chinh 'me' da xoa o phia minh thi bi bo qua.
    /// </summary>
    public async Task<List<FriendDto>> GetFriendsAsync(int me)
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<FriendRow>(
            @"SELECT u.Id AS UserId, u.Username, u.DisplayName, f.Nickname,
                     lm.Content AS LastMessage,
                     CAST(lm.MessageType AS SIGNED) AS LastType,
                     CAST(lm.IsRecalled AS SIGNED) AS LastRecalled,
                     lm.SentAt AS LastMessageTime,
                     CASE WHEN lm.SenderId = @me THEN 1 ELSE 0 END AS LastFromMe,
                     (SELECT COUNT(*) FROM Messages x
                       WHERE x.SenderId = u.Id AND x.ReceiverId = @me
                         AND x.Status < 2 AND x.IsRecalled = 0
                         AND NOT EXISTS (SELECT 1 FROM MessageDeletions d
                                         WHERE d.MessageId = x.Id AND d.UserId = @me)) AS UnreadCount
              FROM Friends f
              JOIN Users u ON u.Id = f.FriendId
              LEFT JOIN Messages lm ON lm.Id = (
                    SELECT MAX(m.Id) FROM Messages m
                    WHERE m.GroupId IS NULL
                      AND ((m.SenderId = @me AND m.ReceiverId = u.Id)
                        OR (m.SenderId = u.Id AND m.ReceiverId = @me))
                      AND NOT EXISTS (SELECT 1 FROM MessageDeletions d
                                      WHERE d.MessageId = m.Id AND d.UserId = @me))
              WHERE f.UserId = @me AND f.Status = 1",
            new { me });

        return rows.Select(r =>
        {
            string? preview = r.LastMessage;
            if (r.LastRecalled == 1) preview = RecalledPreview;
            else if (r.LastType == ChatMessageTypes.Sticker) preview = StickerPreview;
            else if (r.LastType == ChatMessageTypes.Image) preview = ImagePreview;
            else if (r.LastType == ChatMessageTypes.File) preview = FilePreview;
            else if (r.LastType == ChatMessageTypes.VoiceMessage) preview = VoiceMessagePreview;
            else if (r.LastType == ChatMessageTypes.CallLog)
                preview = CallLogFormatter.Preview(r.LastMessage, viewerIsCaller: r.LastFromMe == 1);   // nguoi goi = nguoi gui tin

            return new FriendDto
            {
                UserId = r.UserId,
                Username = r.Username,
                DisplayName = r.DisplayName,
                Nickname = r.Nickname,
                LastMessage = preview,
                LastMessageTime = r.LastMessageTime.HasValue
                    ? DateTime.SpecifyKind(r.LastMessageTime.Value, DateTimeKind.Utc)
                    : null,
                LastMessageFromMe = r.LastFromMe == 1,
                UnreadCount = r.UnreadCount
            };
        }).ToList();
    }

    /// <summary>Dat / xoa (nickname = null) biet danh MA 'me' dat cho ban. Chi dong (me -> friend) bi sua nen nguoi kia khong thay.</summary>
    public async Task SetNicknameAsync(int me, int friendId, string? nickname)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "UPDATE Friends SET Nickname = @nickname WHERE UserId = @me AND FriendId = @friendId AND Status = 1",
            new { me, friendId, nickname });
    }

    public async Task<List<int>> GetFriendIdsAsync(int me)
    {
        await using var conn = await _db.OpenAsync();
        var ids = await conn.QueryAsync<int>(
            "SELECT FriendId FROM Friends WHERE UserId = @me AND Status = 1", new { me });
        return ids.ToList();
    }

    public async Task<bool> AreFriendsAsync(int a, int b)
    {
        await using var conn = await _db.OpenAsync();
        int n = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Friends WHERE UserId = @a AND FriendId = @b AND Status = 1",
            new { a, b });
        return n > 0;
    }
}