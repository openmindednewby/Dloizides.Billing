using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

public sealed class MonthCloseScaleTests : IClassFixture<PostgresFixture>
{
    private static readonly BillingMonth January = new(2027, 1);
    private static readonly BillingMonth February = new(2027, 2);
    private static readonly DateTime JanuaryLastSecond = new(2027, 1, 31, 23, 59, 59, DateTimeKind.Utc);
    private static readonly DateTime FebruaryFirstSecond = new(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly PostgresFixture _postgres;

    public MonthCloseScaleTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task DraftAccountsAsync_WithBilledLateAndRepricedUsage_LinksEachLineToItsRows()
    {
        var accountId = await AccountAsync(_postgres);
        await UsageAsync(accountId, JanuaryLastSecond, 2.00m);
        await IssueAsync(_postgres, (await DraftAsync(_postgres, accountId, January)).Id, February.Start);
        var late = await UsageAsync(accountId, JanuaryLastSecond, 2.00m);
        var firstCheap = await UsageAsync(accountId, FebruaryFirstSecond, 1.75m);
        var full = await UsageAsync(accountId, FebruaryFirstSecond, 2.00m);
        var secondCheap = await UsageAsync(accountId, FebruaryFirstSecond, 1.75m);
        await using var context = _postgres.CreateContext();

        var drafts = await Service(context).DraftAccountsAsync(February, [accountId], CancellationToken.None);

        Assert.Collection(
            Assert.Single(drafts).Lines.Where(line => line.Code == Item),
            line => AssertLine(line, January, 2.00m, 2.00m, [late]),
            line => AssertLine(line, February, 2.00m, 2.00m, [full]),
            line => AssertLine(line, February, 1.75m, 3.50m, [firstCheap, secondCheap]));
    }

    [Fact]
    public async Task DraftAccountsAsync_WhenItStopsHalfWay_NextRunDraftsOnlyTheRest()
    {
        Guid[] accounts = [await AccountAsync(_postgres), await AccountAsync(_postgres)];
        var ordered = accounts.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToList();
        await using (var stopping = _postgres.CreateContext(new AlterDraftInterceptor(ordered[1], _ => throw new InvalidOperationException("Forced stop at the second account."))))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Service(stopping).DraftAccountsAsync(January, accounts, CancellationToken.None));
        }

        await using var context = _postgres.CreateContext();

        var resumed = await Service(context).DraftAccountsAsync(January, accounts, CancellationToken.None);

        Assert.Equal(ordered[1], Assert.Single(resumed).AccountId);
        Assert.Equal(ordered[0], Assert.Single(resumed.SkippedAccountIds));
        Assert.Equal(accounts.Length, await context.InvoiceDrafts.CountAsync(draft => accounts.Contains(draft.AccountId)));
    }

    [Fact]
    public async Task DraftAccountsAsync_WithUsage_LeavesNothingTrackedInTheCallerContext()
    {
        var accountId = await AccountAsync(_postgres);
        await UsageAsync(accountId, JanuaryLastSecond, 2.00m);
        await using var context = _postgres.CreateContext();

        var drafts = await Service(context).DraftAccountsAsync(January, [accountId], CancellationToken.None);

        Assert.Single(drafts);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task DraftAccountsAsync_WhenCallerRollsBack_StoresNoDraft()
    {
        var accountId = await AccountAsync(_postgres);
        await using var context = _postgres.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var drafts = await Service(context).DraftAccountsAsync(January, [accountId], CancellationToken.None);

        await transaction.RollbackAsync();
        Assert.Single(drafts);
        Assert.False(await context.InvoiceDrafts.AnyAsync(draft => draft.AccountId == accountId));
    }

    private static MonthCloseService Service(BillingDbContext context) => new(context, new RatingEngine(), AfterClose);

    private static void AssertLine(RatedLine line, BillingMonth month, decimal unitAmount, decimal net, long[] rowIds)
    {
        Assert.Equal(month.Start, line.From);
        Assert.Equal(month.LastDay, line.To);
        Assert.Equal(unitAmount, line.UnitAmount);
        Assert.Equal(rowIds.Length, line.Quantity);
        Assert.Equal(net, line.Net);
        Assert.Equal(rowIds, line.LedgerRowIds);
    }

    private async Task<long> UsageAsync(Guid accountId, DateTime occurredAtUtc, decimal unitPrice)
    {
        await using var context = _postgres.CreateContext();
        var usage = new UsageEvent { AccountId = accountId, Code = Item, SubjectId = Guid.NewGuid().ToString("N"), Actor = Issuer, Channel = "app", OccurredAtUtc = occurredAtUtc, UnitPriceInForce = unitPrice };
        context.UsageEvents.Add(usage);
        await context.SaveChangesAsync();
        return usage.Id;
    }
}
