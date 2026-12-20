using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Shared.Dtos;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

public sealed class PostRow
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string AuthorName { get; set; } = "";
    public string Content { get; set; } = "";
    public string? ImagePath { get; set; }
    public int ImageWidth { get; set; }
    public int ImageHeight { get; set; }
    public int Visibility { get; set; }
    public int IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>SQL cua bai dang va cam xuc tren bai (bang Posts, PostReactions - xem Database/posts_and_group_avatar.sql).</summary>
public sealed class PostRepository
{
    private readonly DbConnectionFactory _db;

    public PostRepository(DbConnectionFactory db) => _db = db;

    private sealed class CountRow { public long PostId { get; set; } public int Type { get; set; } public int Cnt { get; set; } }
    private sealed class MineRow { public long PostId { get; set; } public int Type { get; set; } }

    public async Task<long> InsertAsync(int userId, string content, string? imagePath, int width, int height, int visibility)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Posts (UserId, Content, ImagePath, ImageWidth, ImageHeight, Visibility)
              VALUES (@userId, @content, @imagePath, @width, @height, @visibility);
              SELECT LAST_INSERT_ID();",
            new { userId, content, imagePath, width, height, visibility });
    }

    public async Task<PostRow?> GetRowAsync(long postId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<PostRow>(
            @"SELECT p.Id, p.UserId, u.DisplayName AS AuthorName, p.Content, p.ImagePath,
                     CAST(COALESCE(p.ImageWidth, 0) AS SIGNED) AS ImageWidth,
                     CAST(COALESCE(p.ImageHeight, 0) AS SIGNED) AS ImageHeight,
                     CAST(p.Visibility AS SIGNED) AS Visibility, CAST(p.IsDeleted AS SIGNED) AS IsDeleted, p.CreatedAt
              FROM Posts p JOIN Users u ON u.Id = p.UserId
              WHERE p.Id = @postId", new { postId });
    }

    /// <summary>Bai cua 'ownerId' cho nguoi xem 'viewerId' (canSeeFriendsOnly: chinh chu hoac ban be). Moi nhat truoc.</summary>
    public async Task<(List<PostDto> Posts, bool HasMore)> ListAsync(int ownerId, int viewerId, bool canSeeFriendsOnly,
        long? beforeId, int limit)
    {
        long before = beforeId ?? long.MaxValue;
        await using var conn = await _db.OpenAsync();
        var rows = (await conn.QueryAsync<PostRow>(
            @"SELECT p.Id, p.UserId, u.DisplayName AS AuthorName, p.Content, p.ImagePath,
                     CAST(COALESCE(p.ImageWidth, 0) AS SIGNED) AS ImageWidth,
                     CAST(COALESCE(p.ImageHeight, 0) AS SIGNED) AS ImageHeight,
                     CAST(p.Visibility AS SIGNED) AS Visibility, CAST(p.IsDeleted AS SIGNED) AS IsDeleted, p.CreatedAt
              FROM Posts p JOIN Users u ON u.Id = p.UserId
              WHERE p.UserId = @ownerId AND p.IsDeleted = 0 AND p.Id < @before
                AND (@all = 1 OR p.Visibility = 0)
              ORDER BY p.Id DESC
              LIMIT @take",
            new { ownerId, before, all = canSeeFriendsOnly ? 1 : 0, take = limit + 1 })).ToList();

        bool hasMore = rows.Count > limit;
        if (hasMore) rows.RemoveAt(rows.Count - 1);

        var dtos = rows.Select(ToDto).ToList();
        await FillReactionsAsync(conn, dtos, viewerId);
        return (dtos, hasMore);
    }

    public async Task<PostDto?> GetDtoAsync(long postId, int viewerId)
    {
        var row = await GetRowAsync(postId);
        if (row == null || row.IsDeleted != 0) return null;

        var dto = ToDto(row);
        await using var conn = await _db.OpenAsync();
        await FillReactionsAsync(conn, new List<PostDto> { dto }, viewerId);
        return dto;
    }

    private static PostDto ToDto(PostRow r) => new()
    {
        PostId = r.Id, UserId = r.UserId, AuthorName = r.AuthorName, Content = r.Content,
        HasImage = !string.IsNullOrEmpty(r.ImagePath), ImageWidth = r.ImageWidth, ImageHeight = r.ImageHeight,
        Visibility = r.Visibility, CreatedAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc)
    };

    private static async Task FillReactionsAsync(System.Data.Common.DbConnection conn, List<PostDto> posts, int viewerId)
    {
        if (posts.Count == 0) return;
        var ids = posts.Select(p => p.PostId).ToArray();

        var counts = (await conn.QueryAsync<CountRow>(
            @"SELECT PostId, CAST(ReactionType AS SIGNED) AS Type, COUNT(*) AS Cnt
              FROM PostReactions WHERE PostId IN @ids GROUP BY PostId, ReactionType", new { ids })).ToLookup(r => r.PostId);
        var mine = (await conn.QueryAsync<MineRow>(
            @"SELECT PostId, CAST(ReactionType AS SIGNED) AS Type
              FROM PostReactions WHERE PostId IN @ids AND UserId = @viewerId", new { ids, viewerId })).ToDictionary(r => r.PostId);

        foreach (var p in posts)
        {
            p.Reactions = counts[p.PostId].OrderBy(c => c.Type)
                .Select(c => new PostReactionCount { Type = c.Type, Count = c.Cnt }).ToList();
            p.MyReaction = mine.TryGetValue(p.PostId, out var m) ? m.Type : 0;
        }
    }

    // ------------------------------------------------------------------ XOA
    public async Task SoftDeleteAsync(long postId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Posts SET IsDeleted = 1 WHERE Id = @postId", new { postId });
    }

    // -------------------------------------------------------------- CAM XUC
    /// <summary>type = 0: go cam xuc; 1..6: tha / doi (moi nguoi toi da 1 cam xuc tren moi bai).</summary>
    public async Task SetReactionAsync(long postId, int userId, int type)
    {
        await using var conn = await _db.OpenAsync();
        if (type == ReactionTypes.None)
        {
            await conn.ExecuteAsync("DELETE FROM PostReactions WHERE PostId = @postId AND UserId = @userId",
                new { postId, userId });
            return;
        }

        await conn.ExecuteAsync(
            @"INSERT INTO PostReactions (PostId, UserId, ReactionType) VALUES (@postId, @userId, @type)
              ON DUPLICATE KEY UPDATE ReactionType = VALUES(ReactionType)",
            new { postId, userId, type });
    }
}
