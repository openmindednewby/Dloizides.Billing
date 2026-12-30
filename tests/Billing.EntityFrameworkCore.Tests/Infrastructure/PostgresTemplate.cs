using System.Security.Cryptography;
using System.Text;
using Npgsql;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class PostgresTemplate
{
    private const int HashLength = 16;

    private readonly string _adminConnectionString;
    private readonly string _repo;
    private readonly Func<string, Task> _migrate;

    public PostgresTemplate(string adminConnectionString, string repo, string schemaScript, Func<string, Task> migrate)
    {
        _adminConnectionString = adminConnectionString;
        _repo = repo;
        _migrate = migrate;
        Name = $"tpl_{repo}_{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(schemaScript)))[..HashLength]}";
    }

    public string Name { get; }

    private string UnfinishedName => $"{Name}_building";

    public async Task<PostgresDatabase> CloneAsync(string label)
    {
        try
        {
            return await CopyAsync(label);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            await BuildOnceAsync();
            return await CopyAsync(label);
        }
    }

    public async Task DropAsync()
    {
        await using var admin = await PostgresAdmin.OpenAsync(_adminConnectionString);
        await PostgresAdmin.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS \"{UnfinishedName}\" WITH (FORCE)");
        await PostgresAdmin.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)");
    }

    private Task<PostgresDatabase> CopyAsync(string label) =>
        PostgresDatabase.CreateAsync(_adminConnectionString, $"{_repo}_{label}", Name);

    private async Task BuildOnceAsync()
    {
        await using var admin = await PostgresAdmin.OpenAsync(_adminConnectionString);
        await PostgresAdmin.LockAsync(admin, Name);
        if (await PostgresAdmin.DatabaseExistsAsync(admin, Name))
        {
            return;
        }

        await PostgresAdmin.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS \"{UnfinishedName}\" WITH (FORCE)");
        await PostgresAdmin.ExecuteAsync(admin, $"CREATE DATABASE \"{UnfinishedName}\" TEMPLATE template0");
        await _migrate(new NpgsqlConnectionStringBuilder(_adminConnectionString) { Database = UnfinishedName, Pooling = false }.ConnectionString);
        await PostgresAdmin.ExecuteAsync(admin, $"ALTER DATABASE \"{UnfinishedName}\" ALLOW_CONNECTIONS false");
        await PostgresAdmin.ExecuteAsync(admin, $"ALTER DATABASE \"{UnfinishedName}\" RENAME TO \"{Name}\"");
    }
}
