using MySqlConnector;

namespace ChatSystem.Server.Data;

public sealed class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(string connectionString) => _connectionString = connectionString;

    /// <summary>Moi lan goi tao 1 ket noi moi (MySqlConnector tu pool).</summary>
    public async Task<MySqlConnection> OpenAsync()
    {
        var conn = new MySqlConnection(_connectionString);
        await conn.OpenAsync().ConfigureAwait(false);
        return conn;
    }
}