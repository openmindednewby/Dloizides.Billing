using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.ExtraCharges;

public sealed class ExtraChargeRefusalTests : IClassFixture<PostgresFixture>
{
    private const string CheckViolation = "23514";

    private readonly PostgresFixture _postgres;

    public ExtraChargeRefusalTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Theory]
    [InlineData("", "10", ExtraChargeOutcome.InvalidName)]
    [InlineData("   ", "10", ExtraChargeOutcome.InvalidName)]
    [InlineData("two\nlines", "10", ExtraChargeOutcome.InvalidName)]
    [InlineData("two\u2028lines", "10", ExtraChargeOutcome.InvalidName)]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901", "10", ExtraChargeOutcome.InvalidName)]
    [InlineData("Report", "0", ExtraChargeOutcome.InvalidAmount)]
    [InlineData("Report", "-5", ExtraChargeOutcome.InvalidAmount)]
    [InlineData("Report", "0.011", ExtraChargeOutcome.InvalidAmount)]
    [InlineData("Report", "1000000", ExtraChargeOutcome.InvalidAmount)]
    [InlineData("\u0388\u03ba\u03b8\u03b5\u03c3\u03b7", "999999.99", ExtraChargeOutcome.Saved)]
    public async Task AddAsync_WithNameAndAmount_ReturnsOutcome(string name, string amount, ExtraChargeOutcome expected)
    {
        var accountId = await AccountAsync(_postgres);
        var request = Once(accountId, name, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), January);

        var result = await AddAsync(_postgres, request);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(expected == ExtraChargeOutcome.Saved ? [name] : [], (await StoredAsync(_postgres, accountId)).Select(charge => charge.Name));
    }

    [Theory]
    [InlineData(2026, 12, null, ExtraChargeOutcome.InvalidMonths)]
    [InlineData(2029, 6, null, ExtraChargeOutcome.Saved)]
    [InlineData(2029, 7, null, ExtraChargeOutcome.InvalidMonths)]
    [InlineData(2027, 3, 2, ExtraChargeOutcome.InvalidMonths)]
    public async Task AddAsync_WithMonthsInJune2027_ReturnsOutcome(int year, int month, int? lastMonthOf2027, ExtraChargeOutcome expected)
    {
        var accountId = await AccountAsync(_postgres, activation: January1);
        BillingMonth? last = lastMonthOf2027 is { } value ? new BillingMonth(2027, value) : null;

        var result = await AddAsync(_postgres, Monthly(accountId, "Support", 50m, new BillingMonth(year, month), last));

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task AddAsync_WithUnbillableKindOrAccount_IsRefused()
    {
        var closed = await AccountAsync(_postgres, AccountStatus.Closed);
        var open = await AccountAsync(_postgres);

        var outcomes = new[]
        {
            (await AddAsync(_postgres, Once(closed, "Report", 10m, January))).Outcome,
            (await AddAsync(_postgres, Once(Guid.NewGuid(), "Report", 10m, January))).Outcome,
            (await AddAsync(_postgres, Once(open, "Report", 10m, January) with { Kind = ChargeKind.PerUnit })).Outcome,
            (await AddAsync(_postgres, Once(open, "Report", 10m, January) with { LastMonth = January })).Outcome,
            (await AddAsync(_postgres, Once(open, "Report", 10m, January) with { OperationId = Guid.Empty })).Outcome,
            (await AddAsync(_postgres, Once(open, "Report", 10m, January) with { ReplacesId = long.MaxValue })).Outcome,
        };

        Assert.Equal(
            [
                ExtraChargeOutcome.AccountClosed, ExtraChargeOutcome.AccountNotFound, ExtraChargeOutcome.InvalidKind,
                ExtraChargeOutcome.InvalidMonths, ExtraChargeOutcome.InvalidOperationId, ExtraChargeOutcome.ChargeNotFound,
            ],
            outcomes);
        Assert.Empty(await StoredAsync(_postgres, open));
    }

    [Fact]
    public async Task EveryChange_WhenTheMonthIsInvoiced_IsRefused()
    {
        var accountId = await AccountAsync(_postgres);
        var monthly = await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January));
        var once = await AddedAsync(_postgres, Once(accountId, "Report", 10m, January));
        var ended = await AddedAsync(_postgres, Monthly(accountId, "Hosting", 5m, January, lastMonth: February));
        await InvoiceAsync(_postgres, accountId, January);
        await InvoiceAsync(_postgres, accountId, February);

        var add = await AddAsync(_postgres, Once(accountId, "Late", 10m, February));
        var early = await EndAsync(_postgres, monthly, January);
        var reopened = await EndAsync(_postgres, ended, lastMonth: null);
        var removed = await RemoveAsync(_postgres, monthly);
        var replacedOnce = await AddAsync(_postgres, Once(accountId, "Report again", 10m, March) with { ReplacesId = once.Id });
        var atLastInvoiced = await EndAsync(_postgres, monthly, February);

        Assert.Equal((ExtraChargeOutcome.MonthInvoiced, March), (add.Outcome, add.FirstFreeMonth));
        Assert.Equal((ExtraChargeOutcome.MonthInvoiced, March), (early.Outcome, early.FirstFreeMonth));
        Assert.Equal(ExtraChargeOutcome.MonthInvoiced, reopened.Outcome);
        Assert.Equal(ExtraChargeOutcome.AlreadyInvoiced, removed.Outcome);
        Assert.Equal(ExtraChargeOutcome.AlreadyInvoiced, replacedOnce.Outcome);
        Assert.Equal(ExtraChargeOutcome.Saved, atLastInvoiced.Outcome);
    }

    [Fact]
    public async Task AddAsync_WithReplacementAfterAGap_IsRefused()
    {
        var accountId = await AccountAsync(_postgres);
        var old = await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January, lastMonth: January));

        var result = await AddAsync(_postgres, Monthly(accountId, "Support plus", 60m, March) with { ReplacesId = old.Id });

        Assert.Equal(ExtraChargeOutcome.InvalidMonths, result.Outcome);
        Assert.Equal(January, Assert.Single(await StoredAsync(_postgres, accountId)).LastMonth);
    }

    [Fact]
    public async Task ReplacedCharge_WhenChangedAgain_IsNeverBilledBesideItsReplacement()
    {
        var accountId = await AccountAsync(_postgres);
        var old = await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January));
        var replacement = Monthly(accountId, "Support plus", 60m, March) with { ReplacesId = old.Id };
        await AddAsync(_postgres, replacement);

        var second = await AddAsync(_postgres, replacement with { OperationId = Guid.NewGuid() });
        var reopened = await EndAsync(_postgres, old, lastMonth: null);
        var shortened = await EndAsync(_postgres, old, January);

        Assert.Equal(
            (ExtraChargeOutcome.AlreadyReplaced, ExtraChargeOutcome.AlreadyReplaced, ExtraChargeOutcome.Saved),
            (second.Outcome, reopened.Outcome, shortened.Outcome));
        Assert.Equal(2, (await StoredAsync(_postgres, accountId)).Count);
    }

    [Fact]
    public async Task EndAndRemove_WithChargeOfAnotherAccount_ReturnChargeNotFound()
    {
        var charge = await AddedAsync(_postgres, Monthly(await AccountAsync(_postgres), "Support", 50m, January));
        var other = await AccountAsync(_postgres);
        await using var context = _postgres.CreateContext();
        var service = new ExtraChargeService(context, new Billing.Rating.RatingEngine(), new RecordingAuditWriter(), AfterClose);

        var ended = await service.EndAsync(other, charge.Id, March, Issuer, CancellationToken.None);
        var removed = await service.RemoveAsync(other, charge.Id, Issuer, CancellationToken.None);

        Assert.Equal((ExtraChargeOutcome.ChargeNotFound, ExtraChargeOutcome.ChargeNotFound), (ended.Outcome, removed.Outcome));
    }

    [Fact]
    public async Task AddAsync_WhenTheAuditFails_SavesNothing()
    {
        var accountId = await AccountAsync(_postgres);
        var failing = new RecordingAuditWriter(ExtraChargeService.AddedAction);

        await Assert.ThrowsAsync<InvalidOperationException>(() => AddAsync(_postgres, Once(accountId, "Report", 10m, January), failing));

        Assert.Empty(await StoredAsync(_postgres, accountId));
    }

    [Theory]
    [InlineData("UPDATE billing.\"ExtraCharges\" SET \"Amount\" = 1 WHERE \"Id\" = {0}")]
    [InlineData("UPDATE billing.\"ExtraCharges\" SET \"Name\" = 'x' WHERE \"Id\" = {0}")]
    [InlineData("DELETE FROM billing.\"ExtraCharges\" WHERE \"Id\" = {0}")]
    public async Task ExtraCharges_WhenChangedByHand_AreRejected23514(string sql)
    {
        var charge = await AddedAsync(_postgres, Once(await AccountAsync(_postgres), "Report", 10m, January));
        await using var context = _postgres.CreateContext();

        var state = await MoneySeed.SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync(sql, charge.Id));

        Assert.Equal(CheckViolation, state);
    }

    [Fact]
    public async Task Reader_WithBilledRemovedAndOpenCharges_ReturnsWhatIsStillDue()
    {
        var accountId = await AccountAsync(_postgres);
        var billedOnce = await AddedAsync(_postgres, Once(accountId, "Report", 10m, January));
        var billedMonthly = await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January));
        await InvoiceAsync(_postgres, accountId, January);
        await RemoveAsync(_postgres, await AddedAsync(_postgres, Once(accountId, "Mistake", 1m, February)));
        var open = await AddedAsync(_postgres, Monthly(accountId, "Hosting", 5m, March));
        await using var context = _postgres.CreateContext();
        var reader = new ExtraChargeReader(context);

        var due = await reader.ForRatingAsync([accountId], CancellationToken.None);
        var overview = await reader.OverviewAsync(accountId, CancellationToken.None);
        var unknown = await reader.OverviewAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal([billedMonthly.Id, open.Id], due.Select(charge => charge.Id));
        Assert.Equal(February, overview?.FirstFreeMonth);
        Assert.Equal(
            [(billedOnce.Id, false, null), (billedMonthly.Id, false, January), (open.Id, true, March)],
            overview?.Charges.Select(status => (status.Charge.Id, status.CanRemove, status.EarliestEnd)));
        Assert.Null(unknown);
    }
}
