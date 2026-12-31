using Billing.EntityFrameworkCore.Tests.Infrastructure;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Holds;

public sealed class DunningSharedFaultTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public DunningSharedFaultTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task RunAsync_WhenTheGlobalHoldSettingCannotBeRead_FailsOnceAndStillHoldsWhoeverHasAnOwnSetting()
    {
        var withoutOwn = await IssuedInvoiceAsync(_postgres, units: 0);
        var withOwn = await IssuedInvoiceAsync(_postgres, units: 0);
        await AddAutoBlockAsync(_postgres, "\"sometimes\"", accountId: null);
        await AddAutoBlockAsync(_postgres, "true", withOwn.AccountId);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => DunAsync(_postgres, withOwn.DueDate.AddDays(30)));

        Assert.Contains("global automatic hold setting", failure.Message, StringComparison.Ordinal);
        Assert.Empty(await HoldEventsAsync(_postgres, withoutOwn.AccountId));
        Assert.Single(await HoldEventsAsync(_postgres, withOwn.AccountId));
    }
}
