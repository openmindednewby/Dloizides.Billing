using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class PostgresFixture : IAsyncLifetime
{
    public const string ContainerImage = "postgres:17-alpine";

    private const string CloneLabel = "fixture";

    private PostgresServer? _server;
    private PostgresDatabase? _clone;
    private string _connectionString = string.Empty;

    public string AdminConnectionString => _server?.AdminConnectionString ?? throw new InvalidOperationException("The fixture has not started.");

    public async Task InitializeAsync()
    {
        _server = await PostgresServer.StartAsync(ContainerImage);
        if (_server.IsShared)
        {
            _clone = await BillingSchema.TemplateOn(_server.AdminConnectionString).CloneAsync(CloneLabel);
            _connectionString = _clone.ConnectionString;
            return;
        }

        _connectionString = _server.AdminConnectionString;
        await BillingSchema.MigrateAsync(_connectionString);
    }

    public async Task DisposeAsync()
    {
        if (_clone is not null)
        {
            await _clone.DisposeAsync();
        }

        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }

    public BillingDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<BillingDbContext>().UseNpgsql(_connectionString).AddInterceptors(interceptors).Options);

    public BillingDbContext CreateContext(Func<ExecutionStrategyDependencies, IExecutionStrategy> strategy) =>
        new(new DbContextOptionsBuilder<BillingDbContext>().UseNpgsql(_connectionString, npgsql => npgsql.ExecutionStrategy(strategy)).Options);
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "billing-postgres";
}
