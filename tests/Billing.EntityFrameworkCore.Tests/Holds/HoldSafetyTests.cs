using Billing.EntityFrameworkCore.Tests.Infrastructure;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Holds;

public sealed class HoldSafetyTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public HoldSafetyTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task RunAsync_WhenInvoicePaidDuringRun_PlacesNoHold()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var holdDay = invoice.DueDate.AddDays(30);
        await using var context = _postgres.CreateContext();
        var dunning = new DunningService(context, new PayingReminderSender(_postgres, invoice), new RecordingAuditWriter(), On(holdDay));

        var run = await dunning.RunAsync(CancellationToken.None);

        Assert.Equal(0, run.HoldsPlaced);
        Assert.Empty(await HoldEventsAsync(_postgres, invoice.AccountId));
    }

    [Fact]
    public async Task PlaceAsync_WhenRetriedAfterCommit_DoneWithOneEvent()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await using var retrying = _postgres.CreateContext(dependencies => new RetryAfterCommitStrategy(dependencies));

        var outcome = await new AccessHoldService(retrying, new RecordingAuditWriter(), On(invoice.DueDate)).PlaceAsync(invoice.AccountId, "disputed usage", Clerk, CancellationToken.None);

        Assert.Equal(HoldOutcome.Done, outcome);
        Assert.Single(await HoldEventsAsync(_postgres, invoice.AccountId));
    }
}
