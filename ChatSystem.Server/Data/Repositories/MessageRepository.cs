using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ChatSystem.Shared.Dtos;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

/// <summary>Thong tin toi thieu cua 1 tin (de kiem tra quyen thu hoi / xoa / reaction).</summary>
public sealed class MessageInfo
{
    public long Id { get; set; }
    public int SenderId { get; set; }
    public int ReceiverId { get; set; }
    public int IsRecalled { get; set; }
    public int MessageType { get; set; }
    public string? Content { get; set; }
}

public sealed class MessageReplyContext
{
    public long MessageId { get; set; }
    public string Text { get; set; } = "";
    public string SenderName { get; set; } = "";
}

public sealed class MessageRepository
{
    private readonly DbConnectionFactory _db;
    private readonly SemaphoreSlim _reactionSchemaGate = new(1, 1);
    private ReactionSchema? _reactionSchema;

    public MessageRepository(DbConnectionFactory db) => _db = db;

    private sealed class ReactionColumn
    {
        public string ColumnName { get; set; } = "";
        public string DataType { get; set; } = "";
    }

    private sealed record ReactionSchema(bool HasReaction, bool HasReactionType, bool ReactionIsNumeric);

    private sealed class MessageRow
    {
        public long Id { get; set; }
        public int SenderId { get; set; }
        public int ReceiverId { get; set; }
        public string? Text { get; set; }
        public int MessageType { get; set; }
        public int IsRecalled { get; set; }
        public int Status { get; set; }
        public DateTime SentAt { get; set; }
        public long? ReplyToMessageId { get; set; }
        public string? ReplyToText { get; set; }
        public string? ReplyToSenderName { get; set; }
        public long? ForwardedFromMessageId { get; set; }
        public string? ForwardedFromSenderName { get; set; }
    }

    private sealed class ReactionRow
    {
        public long MessageId { get; set; }
        public int UserId { get; set; }
        public int Type { get; set; }
    }

    /// <summary>status: 0 = Da gui, 1 = Da nhan (nguoi nhan dang online luc gui). type: ChatMessageTypes.</summary>
    public async Task<long> InsertAsync(int senderId, int receiverId, string text, int status, DateTime sentAtUtc,
        int type = ChatMessageTypes.Text, long? replyToMessageId = null, long? forwardedFromMessageId = null)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Messages
                (SenderId, ReceiverId, MessageType, Content, Status, SentAt, ReplyToMessageId, ForwardedFromMessageId)
              VALUES (@senderId, @receiverId, @type, @text, @status, @sentAtUtc, @replyToMessageId, @forwardedFromMessageId);
              SELECT LAST_INSERT_ID();",
            new { senderId, receiverId, type, text, status, sentAtUtc, replyToMessageId, forwardedFromMessageId });
    }

    /// <summary>
    /// Lay toi da 'limit' tin gan nhat (cu -> moi), tuy chon chi lay tin truoc beforeId.
    /// Tin da thu hoi VAN tra ve (IsRecalled = true, Text rong) de hai ben deu thay "da bi thu hoi".
    /// Tin ma 'me' da xoa o phia minh thi khong tra ve.
    /// </summary>
    public async Task<List<ChatMessageDto>> GetHistoryAsync(int me, int peer, long? beforeId, int limit)
    {
        long before = beforeId ?? long.MaxValue;

        await using var conn = await _db.OpenAsync();
        var rows = (await conn.QueryAsync<MessageRow>(
            @"SELECT m.Id, m.SenderId, m.ReceiverId, m.Content AS Text,
                     CAST(m.MessageType AS SIGNED) AS MessageType,
                     CAST(m.IsRecalled AS SIGNED) AS IsRecalled,
                     m.Status, m.SentAt, m.ReplyToMessageId,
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
              LEFT JOIN Messages parent ON parent.Id = m.ReplyToMessageId
              LEFT JOIN Users replySender ON replySender.Id = parent.SenderId
              LEFT JOIN Messages forwarded ON forwarded.Id = m.ForwardedFromMessageId
              LEFT JOIN Users forwardSender ON forwardSender.Id = forwarded.SenderId
              WHERE m.GroupId IS NULL
                AND ((m.SenderId = @me AND m.ReceiverId = @peer)
                  OR (m.SenderId = @peer AND m.ReceiverId = @me))
                AND m.Id < @before
                AND NOT EXISTS (SELECT 1 FROM MessageDeletions d
                                WHERE d.MessageId = m.Id AND d.UserId = @me)
              ORDER BY m.Id DESC
              LIMIT @limit",
            new { me, peer, before, limit })).ToList();

        rows.Reverse();

        ILookup<long, ReactionRow> reactions = Enumerable.Empty<ReactionRow>().ToLookup(r => r.MessageId);
        if (rows.Count > 0)
        {
            var ids = rows.Where(r => r.IsRecalled == 0).Select(r => r.Id).ToArray();
            if (ids.Length > 0)
            {
                var reactionSchema = await GetReactionSchemaAsync(conn);
                string reactionType = BuildReactionTypeExpression(reactionSchema);
                reactions = (await conn.QueryAsync<ReactionRow>(
                    $@"SELECT MessageId, UserId, {reactionType} AS Type
                       FROM MessageReactions WHERE MessageId IN @ids",
                    new { ids })).ToLookup(r => r.MessageId);
            }
        }

        return rows.Select(r =>
        {
            bool recalled = r.IsRecalled != 0;
            return new ChatMessageDto
            {
                MessageId = r.Id,
                FromUserId = r.SenderId,
                ToUserId = r.ReceiverId,
                Text = recalled ? "" : r.Text ?? "",
                Type = r.MessageType,
                IsRecalled = recalled,
                Status = r.Status,
                SentAt = DateTime.SpecifyKind(r.SentAt, DateTimeKind.Utc),
                ReplyToMessageId = r.ReplyToMessageId,
                ReplyToText = r.ReplyToText ?? "",
                ReplyToSenderName = r.ReplyToSenderName ?? "",
                IsForwarded = r.ForwardedFromMessageId.HasValue,
                ForwardedFromSenderName = r.ForwardedFromSenderName ?? "",
                Reactions = recalled
                    ? new List<ReactionItemDto>()
                    : reactions[r.Id].Select(x => new ReactionItemDto { UserId = x.UserId, Type = x.Type }).ToList()
            };
        }).ToList();
    }

    public async Task<MessageReplyContext?> GetReplyContextAsync(long messageId, int me, int peer)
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
              WHERE m.Id = @messageId AND m.GroupId IS NULL
                AND ((m.SenderId = @me AND m.ReceiverId = @peer)
                  OR (m.SenderId = @peer AND m.ReceiverId = @me))
                AND NOT EXISTS (SELECT 1 FROM MessageDeletions d
                                WHERE d.MessageId = m.Id AND d.UserId = @me)",
            new { messageId, me, peer });
    }

    public async Task<List<ChatMessageDto>> SearchAsync(int me, int peer, string keyword, int limit)
    {
        string pattern = "%" + keyword.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<MessageRow>(
            @"SELECT m.Id, m.SenderId, m.ReceiverId, m.Content AS Text,
                     CAST(m.MessageType AS SIGNED) AS MessageType,
                     CAST(m.IsRecalled AS SIGNED) AS IsRecalled, m.Status, m.SentAt,
                     m.ReplyToMessageId, NULL AS ReplyToText, NULL AS ReplyToSenderName,
                     m.ForwardedFromMessageId, forwardSender.DisplayName AS ForwardedFromSenderName
              FROM Messages m
              LEFT JOIN Messages forwarded ON forwarded.Id = m.ForwardedFromMessageId
              LEFT JOIN Users forwardSender ON forwardSender.Id = forwarded.SenderId
              WHERE m.GroupId IS NULL AND m.IsRecalled = 0 AND m.MessageType = @textType
                AND ((m.SenderId = @me AND m.ReceiverId = @peer)
                  OR (m.SenderId = @peer AND m.ReceiverId = @me))
                AND m.Content LIKE @pattern ESCAPE '\\'
                AND NOT EXISTS (SELECT 1 FROM MessageDeletions d
                                WHERE d.MessageId = m.Id AND d.UserId = @me)
              ORDER BY m.Id DESC LIMIT @limit",
            new { me, peer, pattern, limit, textType = ChatMessageTypes.Text });

        return rows.Select(r => new ChatMessageDto
        {
            MessageId = r.Id, FromUserId = r.SenderId, ToUserId = r.ReceiverId,
            Text = r.Text ?? "", Type = r.MessageType, Status = r.Status,
            SentAt = DateTime.SpecifyKind(r.SentAt, DateTimeKind.Utc),
            ReplyToMessageId = r.ReplyToMessageId, IsForwarded = r.ForwardedFromMessageId.HasValue,
            ForwardedFromSenderName = r.ForwardedFromSenderName ?? ""
        }).ToList();
    }

    /// <summary>Danh dau 'da xem' moi tin peer gui cho me. Tra ve (so tin vua doi, id tin lon nhat).</summary>
    public async Task<(int Updated, long MaxId)> MarkSeenAsync(int me, int peer)
    {
        await using var conn = await _db.OpenAsync();
        int updated = await conn.ExecuteAsync(
            @"UPDATE Messages SET Status = 2
              WHERE SenderId = @peer AND ReceiverId = @me AND GroupId IS NULL AND Status < 2",
            new { me, peer });

        long? max = await conn.ExecuteScalarAsync<long?>(
            @"SELECT MAX(Id) FROM Messages
              WHERE SenderId = @peer AND ReceiverId = @me AND GroupId IS NULL",
            new { me, peer });

        return (updated, max ?? 0);
    }

    // ------------------------------------------------------------ THU HOI / XOA
    /// <summary>Tin chat 1-1 theo Id (null neu khong co).</summary>
    public async Task<MessageInfo?> GetInfoAsync(long messageId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<MessageInfo>(
            @"SELECT Id, SenderId, ReceiverId, CAST(IsRecalled AS SIGNED) AS IsRecalled,
                     CAST(MessageType AS SIGNED) AS MessageType, Content
              FROM Messages WHERE Id = @messageId AND GroupId IS NULL",
            new { messageId });
    }

    public async Task<bool> IsDeletedForUserAsync(long messageId, int userId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT EXISTS(SELECT 1 FROM MessageDeletions WHERE MessageId = @messageId AND UserId = @userId)",
            new { messageId, userId }) != 0;
    }

    /// <summary>Thu hoi tin (noi dung goc van giu trong DB, nhung khong bao gio gui lai cho Client).</summary>
    public async Task RecallAsync(long messageId, int senderId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "UPDATE Messages SET IsRecalled = 1 WHERE Id = @messageId AND SenderId = @senderId AND GroupId IS NULL",
            new { messageId, senderId });
    }

    /// <summary>Xoa tin phia 1 nguoi: chi them dong an, nguoi kia van thay.</summary>
    public async Task DeleteForUserAsync(long messageId, int userId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "INSERT IGNORE INTO MessageDeletions (MessageId, UserId) VALUES (@messageId, @userId)",
            new { messageId, userId });
    }

    // ----------------------------------------------------------------- REACTION
    /// <summary>type = 0: go cam xuc; 1..6: tha / doi cam xuc (moi nguoi toi da 1 cam xuc tren moi tin).</summary>
    public async Task SetReactionAsync(long messageId, int userId, int type)
    {
        await using var conn = await _db.OpenAsync();
        var schema = await GetReactionSchemaAsync(conn);
        if (type == ReactionTypes.None)
        {
            await conn.ExecuteAsync(
                "DELETE FROM MessageReactions WHERE MessageId = @messageId AND UserId = @userId",
                new { messageId, userId });
            return;
        }

        string label = ReactionLabel(type);
        if (schema.HasReaction && schema.HasReactionType)
        {
            string reactionType = type.ToString(System.Globalization.CultureInfo.InvariantCulture);
            object reaction = schema.ReactionIsNumeric ? type : label;
            await conn.ExecuteAsync(
                @"INSERT INTO MessageReactions (MessageId, UserId, ReactionType, Reaction)
                  VALUES (@messageId, @userId, @reactionType, @reaction)
                  ON DUPLICATE KEY UPDATE
                    ReactionType = VALUES(ReactionType),
                    Reaction = VALUES(Reaction)",
                new { messageId, userId, reactionType, reaction });
        }
        else if (schema.HasReaction)
        {
            object value = schema.ReactionIsNumeric ? type : label;
            await conn.ExecuteAsync(
                @"INSERT INTO MessageReactions (MessageId, UserId, Reaction)
                  VALUES (@messageId, @userId, @value)
                  ON DUPLICATE KEY UPDATE Reaction = VALUES(Reaction)",
                new { messageId, userId, value });
        }
        else
        {
            string reactionType = type.ToString(System.Globalization.CultureInfo.InvariantCulture);
            await conn.ExecuteAsync(
                @"INSERT INTO MessageReactions (MessageId, UserId, ReactionType)
                  VALUES (@messageId, @userId, @reactionType)
                  ON DUPLICATE KEY UPDATE ReactionType = VALUES(ReactionType)",
                new { messageId, userId, reactionType });
        }
    }

    public async Task<List<ReactionItemDto>> GetReactionsAsync(long messageId)
    {
        await using var conn = await _db.OpenAsync();
        var schema = await GetReactionSchemaAsync(conn);
        string reactionType = BuildReactionTypeExpression(schema);
        var rows = await conn.QueryAsync<ReactionRow>(
            $@"SELECT MessageId, UserId, {reactionType} AS Type
               FROM MessageReactions WHERE MessageId = @messageId ORDER BY UserId",
            new { messageId });
        return rows.Select(r => new ReactionItemDto { UserId = r.UserId, Type = r.Type }).ToList();
    }

    private async Task<ReactionSchema> GetReactionSchemaAsync(System.Data.Common.DbConnection conn)
    {
        if (_reactionSchema is not null) return _reactionSchema;

        await _reactionSchemaGate.WaitAsync();
        try
        {
            if (_reactionSchema is not null) return _reactionSchema;

            var columns = await conn.QueryAsync<ReactionColumn>(
                @"SELECT COLUMN_NAME AS ColumnName, DATA_TYPE AS DataType
                  FROM information_schema.COLUMNS
                  WHERE TABLE_SCHEMA = DATABASE()
                    AND LOWER(TABLE_NAME) = 'messagereactions'");
            var reaction = columns.FirstOrDefault(c => c.ColumnName.Equals("Reaction", StringComparison.OrdinalIgnoreCase));
            bool hasReactionType = columns.Any(c => c.ColumnName.Equals("ReactionType", StringComparison.OrdinalIgnoreCase));
            if (reaction is null && !hasReactionType)
                throw new InvalidOperationException("MessageReactions has no supported reaction column.");

            bool reactionIsNumeric = reaction?.DataType.ToLowerInvariant() is
                "tinyint" or "smallint" or "mediumint" or "int" or "bigint" or "decimal";
            _reactionSchema = new ReactionSchema(reaction is not null, hasReactionType, reactionIsNumeric);
            return _reactionSchema;
        }
        finally
        {
            _reactionSchemaGate.Release();
        }
    }

    private static string BuildReactionTypeExpression(ReactionSchema schema)
    {
        var values = new List<string>();
        if (schema.HasReaction) values.Add(BuildReactionValueExpression("Reaction"));
        if (schema.HasReactionType) values.Add(BuildReactionValueExpression("ReactionType"));
        return values.Count == 1 ? values[0] : $"COALESCE({string.Join(", ", values)}, 0)";
    }

    private static string BuildReactionValueExpression(string column)
        => $@"CASE LOWER(TRIM(CAST({column} AS CHAR)))
                WHEN 'like' THEN 1
                WHEN 'heart' THEN 2
                WHEN 'love' THEN 2
                WHEN 'haha' THEN 3
                WHEN 'wow' THEN 4
                WHEN 'sad' THEN 5
                WHEN 'angry' THEN 6
                ELSE CASE
                    WHEN TRIM(CAST({column} AS CHAR)) REGEXP '^[1-6]$'
                        THEN CAST({column} AS UNSIGNED)
                END
              END";

    private static string ReactionLabel(int type) => type switch
    {
        ReactionTypes.Like => "Like",
        ReactionTypes.Heart => "Heart",
        ReactionTypes.Haha => "Haha",
        ReactionTypes.Wow => "Wow",
        ReactionTypes.Sad => "Sad",
        ReactionTypes.Angry => "Angry",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported reaction type.")
    };
}
