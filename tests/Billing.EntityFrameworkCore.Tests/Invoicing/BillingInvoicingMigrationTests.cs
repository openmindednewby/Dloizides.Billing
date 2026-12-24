using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

public sealed class BillingInvoicingMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261223075436_BillingActorFields";
    private const string InvoicingMigration = "20261224102301_BillingInvoicing";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    [Fact]
    public async Task Up_WhenAppliedOnPreviousMigration_CreatesAppendOnlyInvoiceTables()
    {
        await using var context = CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration);

        await migrator.MigrateAsync(InvoicingMigration);

        Assert.Equal(4, await InvoiceTableCountAsync(context));
        Assert.Equal(4, await InvoiceTriggerCountAsync(context));
    }

    [Fact]
    public async Task Down_WhenRolledBackToPreviousMigration_DropsInvoiceTablesAndTriggers()
    {
        await using var context = CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(InvoicingMigration);

        await migrator.MigrateAsync(PreviousMigration);

        Assert.Equal(0, await InvoiceTableCountAsync(context));
        Assert.Equal(0, await InvoiceTriggerCountAsync(context));
    }

    private static Task<int> InvoiceTableCountAsync(BillingDbContext context) =>
        context.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'billing' AND table_name IN ('InvoiceDrafts', 'IssuedInvoices', 'InvoiceLines', 'DocumentSeries')
            """).SingleAsync();

    private static Task<int> InvoiceTriggerCountAsync(BillingDbContext context) =>
        context.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM pg_trigger
            WHERE tgname IN ('IssuedInvoices_reject_mutation', 'IssuedInvoices_reject_truncate', 'InvoiceLines_reject_mutation', 'InvoiceLines_reject_truncate')
            """).SingleAsync();

    private BillingDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<BillingDbContext>().UseNpgsql(_container.GetConnectionString()).Options);
}
