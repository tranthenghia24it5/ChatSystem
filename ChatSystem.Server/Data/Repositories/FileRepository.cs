using System.Threading.Tasks;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

public sealed class ChatFileRow
{
    public long Id { get; set; }
    public int SenderId { get; set; }
    public int ReceiverId { get; set; }
    public int GroupId { get; set; }          // > 0: tep trong nhom (ReceiverId = 0)
    public long? MessageId { get; set; }
    public string FileName { get; set; } = "";
    public string StoredPath { get; set; } = "";
    public string? ThumbPath { get; set; }
    public string MimeType { get; set; } = "";
    public long FileSize { get; set; }
    public int IsImage { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int? MsgRecalled { get; set; }
}

public sealed class FileTotals
{
    public int FileCount { get; set; }
    public int ImageCount { get; set; }
    public long TotalBytes { get; set; }
}

/// <summary>Bang ChatFiles: sieu du lieu cua moi tep da gui (file that nam trong thu muc Storage).</summary>
public sealed class FileRepository
{
    private readonly DbConnectionFactory _db;

    public FileRepository(DbConnectionFactory db) => _db = db;

    public async Task<long> InsertAsync(ChatFileRow f)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO ChatFiles
                (SenderId, ReceiverId, GroupId, FileName, StoredPath, ThumbPath, MimeType, FileSize, IsImage, Width, Height)
              VALUES
                (@SenderId, @ReceiverId, NULLIF(@GroupId, 0), @FileName, @StoredPath, @ThumbPath, @MimeType, @FileSize, @IsImage, @Width, @Height);
              SELECT LAST_INSERT_ID();", f);
    }

    public async Task SetMessageIdAsync(long fileId, long messageId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE ChatFiles SET MessageId = @messageId WHERE Id = @fileId",
            new { fileId, messageId });
    }

    public async Task<long> CloneForForwardAsync(long sourceFileId, long sourceMessageId, int senderId,
        int receiverId, int groupId)
    {
        await using var conn = await _db.OpenAsync();
        var source = await conn.QueryFirstOrDefaultAsync<ChatFileRow>(
            @"SELECT Id, SenderId, ReceiverId, CAST(COALESCE(GroupId, 0) AS SIGNED) AS GroupId,
                     MessageId, FileName, StoredPath, ThumbPath, MimeType, FileSize, IsImage, Width, Height
              FROM ChatFiles WHERE Id = @sourceFileId AND MessageId = @sourceMessageId",
            new { sourceFileId, sourceMessageId });
        if (source == null) return 0;

        return await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO ChatFiles
                (SenderId, ReceiverId, GroupId, FileName, StoredPath, ThumbPath, MimeType, FileSize, IsImage, Width, Height)
              VALUES (@senderId, @receiverId, NULLIF(@groupId, 0), @FileName, @StoredPath, @ThumbPath,
                      @MimeType, @FileSize, @IsImage, @Width, @Height);
              SELECT LAST_INSERT_ID();",
            new
            {
                senderId, receiverId, groupId,
                source.FileName, source.StoredPath, source.ThumbPath, source.MimeType, source.FileSize,
                source.IsImage, source.Width, source.Height
            });
    }

    public async Task DeleteAsync(long fileId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("DELETE FROM ChatFiles WHERE Id = @fileId AND MessageId IS NULL", new { fileId });
    }

    /// <summary>Tep kem trang thai thu hoi cua tin chua no (de chan tai tep da thu hoi).</summary>
    public async Task<ChatFileRow?> GetAsync(long fileId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<ChatFileRow>(
            @"SELECT f.Id, f.SenderId, f.ReceiverId,
                     CAST(COALESCE(f.GroupId, 0) AS SIGNED) AS GroupId, f.MessageId, f.FileName, f.StoredPath, f.ThumbPath,
                     f.MimeType, f.FileSize,
                     CAST(f.IsImage AS SIGNED) AS IsImage,
                     CAST(COALESCE(f.Width, 0) AS SIGNED) AS Width,
                     CAST(COALESCE(f.Height, 0) AS SIGNED) AS Height,
                     CAST(m.IsRecalled AS SIGNED) AS MsgRecalled
              FROM ChatFiles f
              LEFT JOIN Messages m ON m.Id = f.MessageId
              WHERE f.Id = @fileId", new { fileId });
    }

    /// <summary>So lieu that cho Dashboard.</summary>
    public async Task<FileTotals> GetTotalsAsync()
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstAsync<FileTotals>(
            @"SELECT CAST(COUNT(*) AS SIGNED) AS FileCount,
                     CAST(COALESCE(SUM(IsImage <> 0), 0) AS SIGNED) AS ImageCount,
                     CAST(COALESCE(SUM(FileSize), 0) AS SIGNED) AS TotalBytes
              FROM ChatFiles WHERE MessageId IS NOT NULL");
    }
}
