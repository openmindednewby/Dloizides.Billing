using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Npgsql;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Holds;

public sealed class DunningOneAccountFailsTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public DunningOneAccountFailsTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task RunAsync_WhenOneSendThrows_StillRemindsTheOthersAndPlacesEveryHold()
    {
        var failing = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);
        var sender = new FailingReminderSender(new FormatException("the address cannot be read"), failing.AccountId);

        var run = await RunAsync(sender, failing.DueDate.AddDays(30));

        Assert.Equal(1, run.RemindersFailed);
        Assert.Contains(other.AccountId, sender.Sent);
        Assert.Single(await HoldEventsAsync(_postgres, failing.AccountId));
        Assert.Single(await HoldEventsAsync(_postgres, other.AccountId));
    }

    [Fact]
    public async Task RunAsync_WhenTheFailedSendWorksAgain_SendsItOnTheNextRun()
    {
        var failing = await IssuedInvoiceAsync(_postgres, units: 0);
        await RunAsync(new FailingReminderSender(new FormatException("the address cannot be read"), failing.AccountId), failing.DueDate.AddDays(7));
        var sender = new RecordingReminderSender();

        await DunAsync(_postgres, failing.DueDate.AddDays(7), sender);

        Assert.Single(sender.For(failing.AccountId));
    }

    [Fact]
    public async Task RunAsync_WhenTheDatabaseRefusesOneAccountsValue_StillRemindsTheOthers()
    {
        var failing = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);
        var refused = new PostgresException("value too long", "ERROR", "ERROR", PostgresErrorCodes.StringDataRightTruncation);
        var sender = new FailingReminderSender(refused, failing.AccountId);

        var run = await RunAsync(sender, failing.DueDate.AddDays(7));

        Assert.Equal(1, run.RemindersFailed);
        Assert.Contains(other.AccountId, sender.Sent);
    }

    [Fact]
    public async Task RunAsync_WhenTheDatabaseIsDownDuringASend_StopsTheRun()
    {
        var failing = await IssuedInvoiceAsync(_postgres, units: 0);
        var sender = new FailingReminderSender(new InvalidOperationException("send", new NpgsqlException("connection lost")), failing.AccountId);

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(sender, failing.DueDate.AddDays(30)));

        Assert.Empty(await HoldEventsAsync(_postgres, failing.AccountId));
    }

    [Fact]
    public async Task RunAsync_WhenOneAccountsHoldSettingCannotBeRead_StillHoldsTheOthers()
    {
        var failing = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);
        await AddAutoBlockAsync(_postgres, "\"sometimes\"", failing.AccountId);

        var run = await RunAsync(new RecordingReminderSender(), failing.DueDate.AddDays(30));

        Assert.Equal(1, run.HoldsFailed);
        Assert.Empty(await HoldEventsAsync(_postgres, failing.AccountId));
        Assert.Single(await HoldEventsAsync(_postgres, other.AccountId));
    }

    private async Task<DunningRun> RunAsync(IDunningReminderSender sender, DateOnly day)
    {
        await using var context = _postgres.CreateContext();
        return await new DunningService(context, sender, new RecordingAuditWriter(), On(day)).RunAsync(CancellationToken.None);
    }
}
