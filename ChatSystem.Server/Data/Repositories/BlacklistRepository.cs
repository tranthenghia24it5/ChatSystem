using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using MySqlConnector;

namespace ChatSystem.Server.Data.Repositories;

public sealed class BlacklistWord
{
    public int Id { get; set; }
    public string Word { get; set; } = "";
}

public sealed class BlacklistRepository
{
    private readonly DbConnectionFactory _db;

    public BlacklistRepository(DbConnectionFactory db) => _db = db;

    public async Task<List<BlacklistWord>> GetAllAsync()
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync<BlacklistWord>("SELECT Id, Word FROM BlacklistWords ORDER BY Word");
        return rows.ToList();
    }

    /// <summary>false neu tu da ton tai.</summary>
    public async Task<bool> AddAsync(string word)
    {
        try
        {
            await using var conn = await _db.OpenAsync();
            await conn.ExecuteAsync("INSERT INTO BlacklistWords (Word) VALUES (@word)", new { word });
            return true;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            return false;
        }
    }

    public async Task RemoveAsync(int id)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("DELETE FROM BlacklistWords WHERE Id = @id", new { id });
    }
}
