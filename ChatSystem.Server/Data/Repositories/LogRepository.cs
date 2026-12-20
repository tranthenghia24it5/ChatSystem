using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

public sealed class LogRepository
{
    private readonly DbConnectionFactory _db;

    public LogRepository(DbConnectionFactory db) => _db = db;

    public async Task InsertBatchAsync(IReadOnlyList<LogEntry> entries)
    {
        if (entries.Count == 0) return;

        var rows = entries.Select(e => new
        {
            e.Level,
            Message = e.Message.Length > 1000 ? e.Message[..1000] : e.Message,
            CreatedAt = e.Time.ToUniversalTime()
        }).ToList();

        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "INSERT INTO SystemLogs (Level, Message, CreatedAt) VALUES (@Level, @Message, @CreatedAt)",
            rows);
    }
}
