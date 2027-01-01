using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.ExtraCharges;

public sealed class ExtraChargeMigrationTests : IClassFixture<PostgresFixture>
{
    private const string PreviousMigration = "20261224230256_BillingOperationIdScope";

    private readonly PostgresFixture _postgres;

    public ExtraChargeMigrationTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Update_OnExistingData_ChangesNoInvoice()
    {
        var accountId = await AccountAsync(_postgres);
        var january = await InvoiceAsync(_postgres, accountId, January);
        await MoneySeed.CreditAsync(_postgres, new CreditNoteRequest(january.Id, "agreed", Lines: null), February.Start);
        var draft = await DraftAsync(_postgres, accountId, February);
        await using var context = _postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration);
        var before = await StoredRowsAsync(context);

        await migrator.MigrateAsync();

        var after = await StoredRowsAsync(context);
        var february = await IssueAsync(_postgres, draft.Id, March.Start);
        Assert.Equal(7, before.Count);
        Assert.DoesNotContain(before, row => row.Contains("\"Name\"", StringComparison.Ordinal));
        Assert.Equal(before, after);
        Assert.Equal(IssueOutcome.Issued, february.Outcome);
        Assert.All(february.Invoice?.Lines ?? [], line => Assert.Null(line.Name));
    }

    private static Task<List<string>> StoredRowsAsync(BillingDbContext context) =>
        context.Database.SqlQuery<string>($"""
            SELECT row AS "Value" FROM (
                SELECT 1 AS part, "Id", jsonb_strip_nulls(to_jsonb(t))::text AS row FROM billing."IssuedInvoices" t
                UNION ALL SELECT 2, "Id", jsonb_strip_nulls(to_jsonb(t))::text FROM billing."InvoiceLines" t
                UNION ALL SELECT 3, "Id", jsonb_strip_nulls(to_jsonb(t))::text FROM billing."CreditNotes" t
                UNION ALL SELECT 4, "Id", jsonb_strip_nulls(to_jsonb(t))::text FROM billing."CreditNoteLines" t
                UNION ALL SELECT 5, "Id", jsonb_strip_nulls(to_jsonb(t))::text FROM billing."InvoiceDrafts" t WHERE "IssuedInvoiceNumber" IS NULL
            ) stored ORDER BY part, "Id"
            """).ToListAsync();
}
