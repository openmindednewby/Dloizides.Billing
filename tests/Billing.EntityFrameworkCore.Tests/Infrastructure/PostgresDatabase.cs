using Npgsql;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class PostgresDatabase : IAsyncDisposable
{
    private const string EmptyTemplate = "template0";
    private const int MaxNameLength = 63;

    private readonly string _adminConnectionString;

    private PostgresDatabase(string adminConnectionString, string name)
    {
        _adminConnectionString = adminConnectionString;
        Name = name;
        ConnectionString = new NpgsqlConnectionStringBuilder(adminConnectionString) { Database = name }.ConnectionString;
    }

    public string Name { get; }

    public string ConnectionString { get; }

    public static Task<PostgresDatabase> CreateEmptyAsync(string adminConnectionString, string prefix) =>
        CreateAsync(adminConnectionString, prefix, EmptyTemplate);

    public static async Task<PostgresDatabase> CreateAsync(string adminConnectionString, string prefix, string template)
    {
        var name = $"pct_{prefix}_{Guid.NewGuid():N}";
        if (name.Length > MaxNameLength)
        {
            throw new ArgumentException($"'{name}' is longer than the {MaxNameLength} characters Postgres keeps.", nameof(prefix));
        }

        await using var admin = await PostgresAdmin.OpenAsync(adminConnectionString);
        await PostgresAdmin.ExecuteAsync(admin, $"CREATE DATABASE \"{name}\" TEMPLATE \"{template}\"");
        return new PostgresDatabase(adminConnectionString, name);
    }

    public async ValueTask DisposeAsync()
    {
        await using (var pooled = new NpgsqlConnection(ConnectionString))
        {
            NpgsqlConnection.ClearPool(pooled);
        }

        await using var admin = await PostgresAdmin.OpenAsync(_adminConnectionString);
        await PostgresAdmin.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)");
    }
}
