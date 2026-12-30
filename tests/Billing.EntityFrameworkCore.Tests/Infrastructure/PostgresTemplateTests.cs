using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class PostgresTemplateTests : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Label = "template";

    private readonly string _admin;
    private readonly string _uniqueScript = Guid.NewGuid().ToString("N");
    private int _migrations;

    public PostgresTemplateTests(PostgresFixture postgres)
    {
        _admin = postgres.AdminConnectionString;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => Template(CountedMigrateAsync).DropAsync();

    [Fact]
    public async Task CloneAsync_WhenTemplateExists_AppliesNoMigrations()
    {
        await using var first = await Template(CountedMigrateAsync).CloneAsync(Label);

        await using var second = await Template(CountedMigrateAsync).CloneAsync(Label);

        Assert.Equal(1, _migrations);
        Assert.Empty(await PendingMigrationsAsync(second));
    }

    [Fact]
    public async Task CloneAsync_WhenTwoStartTogether_SharesOneTemplateAndSeparatesRows()
    {
        var clones = await Task.WhenAll(Template(CountedMigrateAsync).CloneAsync(Label), Template(CountedMigrateAsync).CloneAsync(Label));
        await using var first = clones[0];
        await using var second = clones[1];
        await using var writer = BillingSchema.CreateContext(first.ConnectionString);
        await using var reader = BillingSchema.CreateContext(second.ConnectionString);
        writer.Accounts.Add(new BillingAccount { AccountId = Guid.NewGuid(), ActivationDate = InvoicingSeed.January1, Status = AccountStatus.Active });

        await writer.SaveChangesAsync();

        Assert.Equal(1, _migrations);
        Assert.Equal(1, await writer.Accounts.CountAsync());
        Assert.Equal(0, await reader.Accounts.CountAsync());
    }

    [Fact]
    public async Task CloneAsync_WhenEarlierBuildDied_BuildsFromTheStart()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Template(DieAfterMarkerAsync).CloneAsync(Label));

        await using var clone = await Template(CountedMigrateAsync).CloneAsync(Label);

        Assert.Equal(1, _migrations);
        Assert.Empty(await PendingMigrationsAsync(clone));
        Assert.False(await HasMarkerAsync(clone));
    }

    [Fact]
    public async Task CloneAsync_WhenTemplateWasDropped_RebuildsIt()
    {
        await using var first = await Template(CountedMigrateAsync).CloneAsync(Label);
        await Template(CountedMigrateAsync).DropAsync();

        await using var second = await Template(CountedMigrateAsync).CloneAsync(Label);

        Assert.Equal(2, _migrations);
        Assert.Empty(await PendingMigrationsAsync(second));
    }

    [Fact]
    public async Task DisposeAsync_WithPooledConnection_DropsTheClone()
    {
        var clone = await Template(CountedMigrateAsync).CloneAsync(Label);
        await PendingMigrationsAsync(clone);
        await using var admin = await PostgresAdmin.OpenAsync(_admin);
        var existedBefore = await PostgresAdmin.DatabaseExistsAsync(admin, clone.Name);

        await clone.DisposeAsync();

        Assert.True(existedBefore);
        Assert.False(await PostgresAdmin.DatabaseExistsAsync(admin, clone.Name));
    }

    [Fact]
    public void Name_WhenMigrationSqlIsEdited_Changes()
    {
        var edited = BillingSchema.Script.Replace("CREATE TABLE", "CREATE UNLOGGED TABLE", StringComparison.Ordinal);

        var name = new PostgresTemplate(_admin, BillingSchema.Repo, edited, CountedMigrateAsync).Name;

        Assert.NotEqual(BillingSchema.TemplateOn(_admin).Name, name);
    }

    private static async Task<IEnumerable<string>> PendingMigrationsAsync(PostgresDatabase database)
    {
        await using var context = BillingSchema.CreateContext(database.ConnectionString);
        return await context.Database.GetPendingMigrationsAsync();
    }

    private static async Task<bool> HasMarkerAsync(PostgresDatabase database)
    {
        await using var context = BillingSchema.CreateContext(database.ConnectionString);
        return await context.Database.SqlQuery<bool>($"SELECT to_regclass('public.unfinished_marker') IS NOT NULL AS \"Value\"").SingleAsync();
    }

    private static async Task DieAfterMarkerAsync(string connectionString)
    {
        await using var context = BillingSchema.CreateContext(connectionString);
        await context.Database.ExecuteSqlAsync($"CREATE TABLE public.unfinished_marker (id int)");
        throw new InvalidOperationException("The build died half way.");
    }

    private Task CountedMigrateAsync(string connectionString)
    {
        Interlocked.Increment(ref _migrations);
        return BillingSchema.MigrateAsync(connectionString);
    }

    private PostgresTemplate Template(Func<string, Task> migrate) => new(_admin, BillingSchema.Repo, _uniqueScript, migrate);
}
