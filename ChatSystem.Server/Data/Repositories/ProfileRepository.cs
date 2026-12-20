using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChatSystem.Shared.Dtos;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

public sealed class ProfileRow
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? Bio { get; set; }
    public int Gender { get; set; }
    public DateTime? BirthDate { get; set; }
    public string? Phone { get; set; }
    public int AvatarVersion { get; set; }
    public string? AvatarPath { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public int IsOnline { get; set; }
}

public sealed class AvatarRow
{
    public int Id { get; set; }
    public int Version { get; set; }
    public string? AvatarPath { get; set; }
}

/// <summary>
/// SQL cua trang ca nhan (tach rieng khoi UserRepository). Can cac cot (xem Database/profile.sql):
/// Users.Bio, Gender, BirthDate, Phone, AvatarVersion va Users.AvatarPath.
/// </summary>
public sealed class ProfileRepository
{
    private readonly DbConnectionFactory _db;

    public ProfileRepository(DbConnectionFactory db) => _db = db;

    public async Task<ProfileRow?> GetAsync(int userId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<ProfileRow>(
            @"SELECT u.Id, u.Username, u.DisplayName, u.Bio,
                     CAST(u.Gender AS SIGNED) AS Gender, u.BirthDate, u.Phone,
                     CAST(u.AvatarVersion AS SIGNED) AS AvatarVersion, u.AvatarPath,
                     u.CreatedAt, u.LastSeenAt, CAST(u.IsOnline AS SIGNED) AS IsOnline
              FROM Users u WHERE u.Id = @userId", new { userId });
    }

    public async Task UpdateAsync(int userId, string displayName, string bio, int gender, DateTime? birthDate, string? phone)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            @"UPDATE Users
              SET DisplayName = @displayName, Bio = @bio, Gender = @gender, BirthDate = @birthDate, Phone = @phone
              WHERE Id = @userId",
            new { userId, displayName, bio, gender, birthDate, phone });
    }

    /// <summary>Dat duong dan anh moi (null = xoa anh) va tang phien ban. Tra ve phien ban moi.</summary>
    public async Task<int> SetAvatarAsync(int userId, string? path)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "UPDATE Users SET AvatarPath = @path, AvatarVersion = AvatarVersion + 1 WHERE Id = @userId",
            new { userId, path });
        return await conn.ExecuteScalarAsync<int>(
            "SELECT CAST(AvatarVersion AS SIGNED) FROM Users WHERE Id = @userId", new { userId });
    }

    public async Task<List<AvatarRow>> GetAvatarsAsync(IEnumerable<int> ids)
    {
        var list = ids.Distinct().ToArray();
        if (list.Length == 0) return new List<AvatarRow>();

        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<AvatarRow>(
            @"SELECT Id, CAST(AvatarVersion AS SIGNED) AS Version, AvatarPath
              FROM Users WHERE Id IN @list", new { list });
        return rows.ToList();
    }

    // ------------------------------------------------------------- ANH NHOM
    /// <summary>Anh dai dien nhom (cot Groups.AvatarPath / AvatarVersion, xem Database/posts_and_group_avatar.sql).</summary>
    public async Task<List<AvatarRow>> GetGroupAvatarsAsync(IEnumerable<int> groupIds)
    {
        var list = groupIds.Distinct().ToArray();
        if (list.Length == 0) return new List<AvatarRow>();

        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<AvatarRow>(
            @"SELECT Id, CAST(AvatarVersion AS SIGNED) AS Version, AvatarPath
              FROM `Groups` WHERE Id IN @list", new { list });
        return rows.ToList();
    }

    public async Task<int> SetGroupAvatarAsync(int groupId, string? path)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "UPDATE `Groups` SET AvatarPath = @path, AvatarVersion = AvatarVersion + 1 WHERE Id = @groupId",
            new { groupId, path });
        return await conn.ExecuteScalarAsync<int>(
            "SELECT CAST(AvatarVersion AS SIGNED) FROM `Groups` WHERE Id = @groupId", new { groupId });
    }

    public async Task<string?> GetPasswordHashAsync(int userId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<string?>("SELECT PasswordHash FROM Users WHERE Id = @userId", new { userId });
    }

    public async Task SetPasswordHashAsync(int userId, string hash)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Users SET PasswordHash = @hash WHERE Id = @userId", new { userId, hash });
    }

    // ---------------------------------------------------------------- SO LIEU
    public async Task<int> CountFriendsAsync(int userId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Friends WHERE UserId = @userId AND Status = 1", new { userId });
    }

    public async Task<int> CountGroupsAsync(int userId)
    {
        await using var conn = await _db.OpenAsync();
        try
        {
            return await conn.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM GroupMembers gm JOIN `Groups` g ON g.Id = gm.GroupId
                  WHERE gm.UserId = @userId AND g.IsDisbanded = 0", new { userId });
        }
        catch { return 0; }          // chua co bang nhom: coi nhu 0
    }

    public async Task<int> CountMutualFriendsAsync(int me, int other)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ExecuteScalarAsync<int>(
            @"SELECT COUNT(*) FROM Friends a JOIN Friends b ON a.FriendId = b.FriendId
              WHERE a.UserId = @me AND b.UserId = @other AND a.Status = 1 AND b.Status = 1",
            new { me, other });
    }
}
