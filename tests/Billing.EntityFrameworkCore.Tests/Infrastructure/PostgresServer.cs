using Testcontainers.PostgreSql;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class PostgresServer : IAsyncDisposable
{
    private const string SharedServerVariable = "TEST_PG_ADMIN";

    private readonly PostgreSqlContainer? _container;

    private PostgresServer(string adminConnectionString, PostgreSqlContainer? container)
    {
        AdminConnectionString = adminConnectionString;
        _container = container;
    }

    public string AdminConnectionString { get; }

    public bool IsShared => _container is null;

    public static async Task<PostgresServer> StartAsync(string containerImage)
    {
        var shared = Environment.GetEnvironmentVariable(SharedServerVariable);
        if (!string.IsNullOrWhiteSpace(shared))
        {
            return new PostgresServer(shared, null);
        }

        var container = new PostgreSqlBuilder(containerImage).Build();
        await container.StartAsync();
        return new PostgresServer(container.GetConnectionString(), container);
    }

    public ValueTask DisposeAsync() => _container?.DisposeAsync() ?? ValueTask.CompletedTask;
}
