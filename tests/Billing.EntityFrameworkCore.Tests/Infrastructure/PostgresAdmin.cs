using Npgsql;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public static class PostgresAdmin
{
    private const int CommandTimeoutSeconds = 300;

    public static async Task<NpgsqlConnection> OpenAsync(string adminConnectionString)
    {
        var settings = new NpgsqlConnectionStringBuilder(adminConnectionString) { Pooling = false, CommandTimeout = CommandTimeoutSeconds };
        var connection = new NpgsqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    public static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<bool> DatabaseExistsAsync(NpgsqlConnection connection, string name)
    {
        await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname = @name)", connection);
        command.Parameters.AddWithValue("name", name);
        return await command.ExecuteScalarAsync() is true;
    }

    public static async Task LockAsync(NpgsqlConnection connection, string key)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_lock(hashtextextended(@key, 0))", connection);
        command.Parameters.AddWithValue("key", key);
        await command.ExecuteNonQueryAsync();
    }
}
