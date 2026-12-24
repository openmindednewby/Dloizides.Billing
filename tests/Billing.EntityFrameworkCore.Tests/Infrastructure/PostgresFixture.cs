using Billing.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Testcontainers.PostgreSql;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public BillingDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<BillingDbContext>().UseNpgsql(_container.GetConnectionString()).AddInterceptors(interceptors).Options);

    public BillingDbContext CreateContext(Func<ExecutionStrategyDependencies, IExecutionStrategy> strategy) =>
        new(new DbContextOptionsBuilder<BillingDbContext>().UseNpgsql(_container.GetConnectionString(), npgsql => npgsql.ExecutionStrategy(strategy)).Options);
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "billing-postgres";
}
