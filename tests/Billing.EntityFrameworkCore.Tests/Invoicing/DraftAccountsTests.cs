using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

public sealed class DraftAccountsTests : IClassFixture<PostgresFixture>
{
    private static readonly BillingMonth January = new(2027, 1);

    private readonly PostgresFixture _postgres;

    public DraftAccountsTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task DraftAccountsAsync_WithOneOfTwoAccounts_DraftsOnlyThatAccount()
    {
        var chosen = await AccountAsync(_postgres);
        var untouched = await AccountAsync(_postgres);
        await using var context = _postgres.CreateContext();

        var drafts = await new MonthCloseService(context, new RatingEngine(), AfterClose).DraftAccountsAsync(January, [chosen], CancellationToken.None);

        Assert.Equal(chosen, Assert.Single(drafts).AccountId);
        Assert.Empty(drafts.SkippedAccountIds);
        await using var check = _postgres.CreateContext();
        Assert.False(await check.InvoiceDrafts.AnyAsync(draft => draft.AccountId == untouched));
    }

    [Fact]
    public async Task DraftAccountsAsync_WithUnknownAndDraftedIds_SkipsAndReportsThem()
    {
        var drafted = await AccountAsync(_postgres);
        var unknown = Guid.NewGuid();
        await using (var first = _postgres.CreateContext())
        {
            await new MonthCloseService(first, new RatingEngine(), AfterClose).DraftAccountsAsync(January, [drafted], CancellationToken.None);
        }

        await using var context = _postgres.CreateContext();

        var drafts = await new MonthCloseService(context, new RatingEngine(), AfterClose).DraftAccountsAsync(January, [drafted, unknown], CancellationToken.None);

        Assert.Empty(drafts);
        Assert.Equal(2, drafts.Skipped);
        Assert.Equal(new[] { drafted, unknown }.Order(), drafts.SkippedAccountIds.Order());
    }
}
