using Billing.EntityFrameworkCore.Tests.Infrastructure;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.ExtraCharges;

public sealed class ExtraChargeChainTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public ExtraChargeChainTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Replace_WhenItStartsBeforeTheReplacedOne_ShortensTheFirstCharge()
    {
        var accountId = await AccountAsync(_postgres);
        var first = await AddedAsync(_postgres, Monthly(accountId, "First", 10m, January));
        var second = await AddedAsync(_postgres, Monthly(accountId, "Second", 20m, March) with { ReplacesId = first.Id });
        var audit = new RecordingAuditWriter();

        var third = await AddAsync(_postgres, Monthly(accountId, "Third", 30m, February) with { ReplacesId = second.Id }, audit);

        Assert.Equal(ExtraChargeOutcome.Saved, third.Outcome);
        Assert.Equal(["First"], NamesOn(await InvoiceAsync(_postgres, accountId, January)));
        Assert.Equal(["Third"], NamesOn(await InvoiceAsync(_postgres, accountId, February)));
        Assert.Equal(["Third"], NamesOn(await InvoiceAsync(_postgres, accountId, March)));
        Assert.Equal([ExtraChargeService.EndedAction, ExtraChargeService.ReplacedAction], audit.Entries.Select(entry => entry.Action));
    }

    [Fact]
    public async Task Replace_WhenThatMonthOfTheFirstChargeIsInvoiced_IsRefusedWithTheFirstFreeMonth()
    {
        var accountId = await AccountAsync(_postgres);
        var first = await AddedAsync(_postgres, Monthly(accountId, "First", 10m, January));
        var second = await AddedAsync(_postgres, Monthly(accountId, "Second", 20m, March) with { ReplacesId = first.Id });
        await InvoiceAsync(_postgres, accountId, January);
        await InvoiceAsync(_postgres, accountId, February);

        var third = await AddAsync(_postgres, Monthly(accountId, "Third", 30m, February) with { ReplacesId = second.Id });

        Assert.Equal((ExtraChargeOutcome.MonthInvoiced, March), (third.Outcome, third.FirstFreeMonth));
    }

    [Fact]
    public async Task EarlierCharge_WhenItsReplacementWasReplacedToo_CannotComeBack()
    {
        var accountId = await AccountAsync(_postgres);
        var first = await AddedAsync(_postgres, Monthly(accountId, "First", 10m, January));
        var second = await AddedAsync(_postgres, Monthly(accountId, "Second", 20m, March) with { ReplacesId = first.Id });
        await AddAsync(_postgres, Monthly(accountId, "Third", 30m, March) with { ReplacesId = second.Id });

        var reopened = await EndAsync(_postgres, first, lastMonth: null);
        var endedLater = await EndAsync(_postgres, first, March);
        var replacedAgain = await AddAsync(_postgres, Monthly(accountId, "Fourth", 40m, March) with { ReplacesId = first.Id });

        Assert.Equal(
            [ExtraChargeOutcome.AlreadyReplaced, ExtraChargeOutcome.AlreadyReplaced, ExtraChargeOutcome.AlreadyReplaced],
            new[] { reopened.Outcome, endedLater.Outcome, replacedAgain.Outcome });
    }

    [Fact]
    public async Task Remove_WithAReplacement_NamesTheEarlierChargeThatStaysEnded()
    {
        var accountId = await AccountAsync(_postgres);
        var first = await AddedAsync(_postgres, Monthly(accountId, "First", 10m, January));
        var second = await AddedAsync(_postgres, Monthly(accountId, "Second", 20m, March) with { ReplacesId = first.Id });

        var removed = await RemoveAsync(_postgres, second);
        var reopened = await EndAsync(_postgres, first, lastMonth: null);
        var alone = await RemoveAsync(_postgres, first);

        Assert.Equal((first.Id, February), (removed.StaysEnded?.Id, removed.StaysEnded?.LastMonth));
        Assert.Equal(ExtraChargeOutcome.Saved, reopened.Outcome);
        Assert.Null(alone.StaysEnded);
    }

    [Fact]
    public async Task Remove_WithAChargeInTheMiddleOfAChain_NamesTheEarlierChargeThatStaysEnded()
    {
        var accountId = await AccountAsync(_postgres);
        var first = await AddedAsync(_postgres, Monthly(accountId, "First", 10m, January));
        var second = await AddedAsync(_postgres, Monthly(accountId, "Second", 20m, February) with { ReplacesId = first.Id });
        await AddedAsync(_postgres, Monthly(accountId, "Third", 30m, March) with { ReplacesId = second.Id });

        var removed = await RemoveAsync(_postgres, second);
        var reopened = await EndAsync(_postgres, first, lastMonth: null);

        Assert.Equal((first.Id, January), (removed.StaysEnded?.Id, removed.StaysEnded?.LastMonth));
        Assert.Equal(ExtraChargeOutcome.AlreadyReplaced, reopened.Outcome);
    }

    private static IEnumerable<string?> NamesOn(IssuedInvoice invoice) =>
        invoice.Lines.Where(line => line.Code.ExtraChargeId is not null).Select(line => line.Name);
}
