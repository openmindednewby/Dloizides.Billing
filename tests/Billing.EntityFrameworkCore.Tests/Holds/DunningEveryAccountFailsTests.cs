using Billing.EntityFrameworkCore.Tests.Infrastructure;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Holds;

public sealed class DunningEveryAccountFailsTests : IAsyncLifetime
{
    private const string Unreadable = "\"sometimes\"";

    private readonly PostgresFixture _postgres = new();

    public Task InitializeAsync() => _postgres.InitializeAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync();

    [Fact]
    public async Task RunAsync_WhenEveryReminderFails_PlacesTheHoldsAndThenFails()
    {
        var first = await IssuedInvoiceAsync(_postgres, units: 0);
        var second = await IssuedInvoiceAsync(_postgres, units: 0);
        var sender = FailingFor(first.AccountId, second.AccountId);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(sender, first.DueDate.AddDays(30)));

        Assert.Contains("2 accounts", failure.Message, StringComparison.Ordinal);
        Assert.Single(await HoldEventsAsync(_postgres, first.AccountId));
        Assert.Single(await HoldEventsAsync(_postgres, second.AccountId));
    }

    [Fact]
    public async Task RunAsync_WhenEveryHoldSettingCannotBeRead_Fails()
    {
        var first = await IssuedInvoiceAsync(_postgres, units: 0);
        var second = await IssuedInvoiceAsync(_postgres, units: 0);
        await AddAutoBlockAsync(_postgres, Unreadable, first.AccountId);
        await AddAutoBlockAsync(_postgres, Unreadable, second.AccountId);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(FailingFor(), first.DueDate.AddDays(30)));

        Assert.Contains("2 accounts", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenOneOfTwoRemindersFails_CountsItAndEndsGood()
    {
        var failing = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);

        var run = await RunAsync(FailingFor(failing.AccountId), other.DueDate.AddDays(7));

        Assert.Equal(1, run.RemindersFailed);
        Assert.Equal(1, run.RemindersSent);
    }

    [Fact]
    public async Task RunAsync_WhenTheOnlyReminderFails_CountsItAndEndsGood()
    {
        var only = await IssuedInvoiceAsync(_postgres, units: 0);

        var run = await RunAsync(FailingFor(only.AccountId), only.DueDate.AddDays(7));

        Assert.Equal(1, run.RemindersFailed);
    }

    private static FailingReminderSender FailingFor(params Guid[] accounts) => new(new FormatException("the address cannot be read"), accounts);

    private async Task<DunningRun> RunAsync(IDunningReminderSender sender, DateOnly day)
    {
        await using var context = _postgres.CreateContext();
        return await new DunningService(context, sender, new RecordingAuditWriter(), On(day)).RunAsync(CancellationToken.None);
    }
}
