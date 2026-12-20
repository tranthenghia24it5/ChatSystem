using System.Threading.Tasks;
using Dapper;

namespace ChatSystem.Server.Data.Repositories;

public sealed class ServerStats
{
    public int TotalUsers { get; set; }
    public int TotalGroups { get; set; }
    public long TotalFileBytes { get; set; }
    public int TotalFileCount { get; set; }
    public int TotalImageCount { get; set; }
}

/// <summary>Cac so lieu tong hop cho Dashboard.</summary>
public sealed class StatsRepository
{
    private readonly DbConnectionFactory _db;
    private readonly FileRepository _files;

    public StatsRepository(DbConnectionFactory db)
    {
        _db = db;
        _files = new FileRepository(db);
    }

    public async Task<ServerStats> GetAsync()
    {
        await using var conn = await _db.OpenAsync();
        var stats = new ServerStats
        {
            TotalUsers = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Users"),
            TotalGroups = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM `Groups` WHERE IsDisbanded = 0")
        };

        // Tep that da gui (bang ChatFiles). Rieng khoi nay loi (chua chay file_transfer.sql) thi cac so khac van hien.
        try
        {
            var t = await _files.GetTotalsAsync();
            stats.TotalFileBytes = t.TotalBytes;
            stats.TotalFileCount = t.FileCount;
            stats.TotalImageCount = t.ImageCount;
        }
        catch
        {
        }
        return stats;
    }
}
