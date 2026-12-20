using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Shared.Models;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

public sealed class UserRepository
{
    private readonly DbConnectionFactory _db;

    public UserRepository(DbConnectionFactory db) => _db = db;

    public async Task<User?> GetByUsernameAsync(string username)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QuerySingleOrDefaultAsync<User>(
            "SELECT * FROM Users WHERE Username = @username", new { username });
    }

    /// <summary>Them user moi, tra ve Id. Nem MySqlException(DuplicateKeyEntry) neu trung Username.</summary>
    public async Task<int> CreateAsync(string username, string passwordHash, string displayName)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<int>(
            @"INSERT INTO Users (Username, PasswordHash, DisplayName)
              VALUES (@username, @passwordHash, @displayName);
              SELECT LAST_INSERT_ID();",
            new { username, passwordHash, displayName });
    }

    public async Task SetOnlineAsync(int userId, bool online)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            @"UPDATE Users
              SET IsOnline = @online,
                  LastSeenAt = IF(@online = 0, UTC_TIMESTAMP(), LastSeenAt)
              WHERE Id = @id",
            new { online = online ? 1 : 0, id = userId });
    }

    // ----------------------------------------------------------- DANH CHO ADMIN
    public async Task<List<User>> GetAllAsync()
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<User>("SELECT * FROM Users ORDER BY Id");
        return rows.ToList();
    }

    public async Task SetBannedAsync(int userId, bool banned)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Users SET IsBanned = @banned WHERE Id = @userId",
            new { banned = banned ? 1 : 0, userId });
    }

    public async Task SetPasswordHashAsync(int userId, string passwordHash)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Users SET PasswordHash = @passwordHash WHERE Id = @userId",
            new { passwordHash, userId });
    }

    public async Task ResetPasswordAsync(int userId, string passwordHash)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Users SET PasswordHash = @passwordHash WHERE Id = @userId",
            new { passwordHash, userId });
    }

    public async Task ResetAllOnlineAsync()
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Users SET IsOnline = 0 WHERE IsOnline = 1");
    }
}
