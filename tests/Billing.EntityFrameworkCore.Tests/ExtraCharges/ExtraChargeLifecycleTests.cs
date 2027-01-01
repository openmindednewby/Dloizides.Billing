using Billing.EntityFrameworkCore.Tests.Infrastructure;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.ExtraCharges;

public sealed class ExtraChargeLifecycleTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public ExtraChargeLifecycleTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Replace_FromMonth_HasNoGapOrOverlap()
    {
        var accountId = await AccountAsync(_postgres);
        var old = await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January));
        var january = await InvoiceAsync(_postgres, accountId, January);

        var replaced = await AddAsync(_postgres, Monthly(accountId, "Support plus", 60m, March) with { ReplacesId = old.Id });

        var february = await InvoiceAsync(_postgres, accountId, February);
        var march = await InvoiceAsync(_postgres, accountId, March);
        Assert.Equal(ExtraChargeOutcome.Saved, replaced.Outcome);
        Assert.Equal(("Support", 50m), ExtraOf(january));
        Assert.Equal(("Support", 50m), ExtraOf(february));
        Assert.Equal(("Support plus", 60m), ExtraOf(march));
    }

    [Fact]
    public async Task Replace_WhenFromItsFirstMonth_RemovesTheOldCharge()
    {
        var accountId = await AccountAsync(_postgres);
        var old = await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January));

        await AddAsync(_postgres, Monthly(accountId, "Support plus", 60m, January) with { ReplacesId = old.Id });

        Assert.Equal(("Support plus", 60m), ExtraOf(await InvoiceAsync(_postgres, accountId, January)));
    }

    [Fact]
    public async Task End_CanMoveWhileOpen()
    {
        var accountId = await AccountAsync(_postgres);
        var charge = await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January));

        var moves = new[]
        {
            await EndAsync(_postgres, charge, January),
            await EndAsync(_postgres, charge, March),
            await EndAsync(_postgres, charge, lastMonth: null),
            await EndAsync(_postgres, charge, February),
        };

        await InvoiceAsync(_postgres, accountId, January);
        var february = await InvoiceAsync(_postgres, accountId, February);
        var march = await InvoiceAsync(_postgres, accountId, March);
        Assert.Equal([January, March, null, February], moves.Select(move => move.Charge?.LastMonth));
        Assert.Equal(("Support", 50m), ExtraOf(february));
        Assert.DoesNotContain(march.Lines, line => line.Code.ExtraChargeId is not null);
    }

    [Fact]
    public async Task EachChange_RecalculatesOpenDrafts()
    {
        const decimal feeAndSeat = 2050m;
        var accountId = await AccountAsync(_postgres);
        var old = await AddedAsync(_postgres, Monthly(accountId, "Hosting", 10m, January));
        await InvoiceAsync(_postgres, accountId, January);
        var draft = await DraftAsync(_postgres, accountId, February);
        var nets = new List<decimal> { draft.Net };

        var once = await AddedAsync(_postgres, Once(accountId, "Custom report", 300m, February));
        nets.Add(await DraftNetAsync(_postgres, draft.Id));
        await AddAsync(_postgres, Monthly(accountId, "Hosting plus", 25m, February) with { ReplacesId = old.Id });
        nets.Add(await DraftNetAsync(_postgres, draft.Id));
        await RemoveAsync(_postgres, once);
        nets.Add(await DraftNetAsync(_postgres, draft.Id));

        Assert.Equal([feeAndSeat + 10m, feeAndSeat + 310m, feeAndSeat + 325m, feeAndSeat + 25m], nets);
    }

    [Fact]
    public async Task End_WithOpenDraftAfterIt_RecalculatesTheDraft()
    {
        var accountId = await AccountAsync(_postgres);
        var charge = await AddedAsync(_postgres, Monthly(accountId, "Hosting", 10m, January));
        await InvoiceAsync(_postgres, accountId, January);
        var draft = await DraftAsync(_postgres, accountId, February);

        await EndAsync(_postgres, charge, January);

        Assert.Equal(draft.Net - 10m, await DraftNetAsync(_postgres, draft.Id));
        Assert.Equal(IssueOutcome.Issued, (await IssueAsync(_postgres, draft.Id, March.Start)).Outcome);
    }

    [Fact]
    public async Task Credit_DoesNotRecharge()
    {
        var accountId = await AccountAsync(_postgres);
        await AddAsync(_postgres, Once(accountId, "Custom report", 300m, January));
        await AddAsync(_postgres, Monthly(accountId, "Support", 50m, January));
        var january = await InvoiceAsync(_postgres, accountId, January);

        var credit = await MoneySeed.CreditAsync(_postgres, new CreditNoteRequest(january.Id, "agreed", Lines: null), February.Start);

        var february = await InvoiceAsync(_postgres, accountId, February);
        Assert.Equal([null, null, "Custom report", "Support"], credit.Note?.Lines.Select(line => line.Name));
        Assert.Equal(("Support", 50m), ExtraOf(february));
    }

    [Fact]
    public async Task IssueAsync_WhenActivationMovedAfterTheOnceChargeWasBilled_DoesNotBillItAgain()
    {
        var accountId = await AccountAsync(_postgres);
        await AddAsync(_postgres, Once(accountId, "Custom report", 300m, January));
        await InvoiceAsync(_postgres, accountId, January);
        await using (var context = _postgres.CreateContext())
        {
            var account = await context.Accounts.FindAsync(accountId) ?? throw new InvalidOperationException("seed account missing");
            account.ActivationDate = March.Start;
            await context.SaveChangesAsync();
        }

        var march = await InvoiceAsync(_postgres, accountId, March);

        Assert.DoesNotContain(march.Lines, line => line.Code.ExtraChargeId is not null);
    }

    private static (string? Name, decimal Net) ExtraOf(IssuedInvoice invoice)
    {
        var line = Assert.Single(invoice.Lines, line => line.Code.ExtraChargeId is not null);
        return (line.Name, line.Net);
    }
}
