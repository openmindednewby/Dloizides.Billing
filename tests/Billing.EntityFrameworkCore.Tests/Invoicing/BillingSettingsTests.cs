using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

public sealed class BillingSettingsTests : IClassFixture<PostgresFixture>
{
    private const string SettingsMigrationSuffix = "_BillingSettings";
    private static readonly BillingMonth January = new(2027, 1);

    private readonly PostgresFixture _postgres;

    public BillingSettingsTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task DraftMonthAsync_WithGlobalLedgerStartSetting_IgnoresEarlierUsage()
    {
        var accountId = await AccountAsync(_postgres);
        await using (var seed = _postgres.CreateContext())
        {
            seed.BillingSettings.Add(new BillingSetting { Key = BillingSettingKeys.LedgerStart, ValueJson = "\"2027-01-15\"", EffectiveFrom = new DateOnly(2026, 12, 1), Scope = SettingScope.Global, SetBy = Issuer });
            await seed.SaveChangesAsync();
        }

        await AddUnitAsync(_postgres, accountId, new DateTime(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc));
        await AddUnitAsync(_postgres, accountId, new DateTime(2027, 1, 20, 9, 0, 0, DateTimeKind.Utc));

        var draft = await DraftAsync(_postgres, accountId, January);

        Assert.Equal(1, draft.Lines.Single(line => line.Code == Item).Quantity);
    }

    [Fact]
    public async Task Up_WhenAppliedOnPreviousMigration_CreatesAppendOnlySettingsTable()
    {
        await using var context = _postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();
        var (previous, settings) = SettingsMigrationAndPrevious(context);
        await migrator.MigrateAsync(previous);

        await migrator.MigrateAsync(settings);

        Assert.Equal(1, await CountAsync(context, "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'billing' AND table_name = 'BillingSettings'"));
        Assert.Equal(2, await CountAsync(context, "SELECT count(*)::int AS \"Value\" FROM pg_trigger WHERE tgname IN ('BillingSettings_reject_mutation', 'BillingSettings_reject_truncate')"));
        await migrator.MigrateAsync();
    }

    private static (string Previous, string Settings) SettingsMigrationAndPrevious(BillingDbContext context)
    {
        var ids = context.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var index = ids.FindIndex(id => id.EndsWith(SettingsMigrationSuffix, StringComparison.Ordinal));
        return (ids[index - 1], ids[index]);
    }

    private static Task<int> CountAsync(BillingDbContext context, string sql) =>
        context.Database.SqlQueryRaw<int>(sql).SingleAsync();
}
