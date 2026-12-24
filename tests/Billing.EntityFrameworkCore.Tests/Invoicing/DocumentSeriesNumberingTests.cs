using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

public sealed class DocumentSeriesNumberingTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _postgres;

    public DocumentSeriesNumberingTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task AC_I3_Issue_FirstOf2027_FR20270001()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, new BillingMonth(2027, 1));

        var result = await IssueAsync(_postgres, draft.Id, new DateOnly(2027, 2, 1));

        Assert.Equal(IssueOutcome.Issued, result.Outcome);
        Assert.Equal("FR-2027-0001", result.Invoice?.Number);
    }

    [Fact]
    public async Task AC_I4_Issue_20Parallel_DistinctConsecutiveNumbers()
    {
        var accountIds = new List<Guid>();
        for (var account = 0; account < 20; account++)
        {
            accountIds.Add(await AccountAsync(_postgres));
        }

        await using var closeContext = _postgres.CreateContext();
        var drafts = (await new MonthCloseService(closeContext, new RatingEngine(), AfterClose).DraftMonthAsync(new BillingMonth(2027, 2), CancellationToken.None))
            .Where(draft => accountIds.Contains(draft.AccountId))
            .ToList();

        var results = await Task.WhenAll(drafts.Select(draft => IssueAsync(_postgres, draft.Id, new DateOnly(2031, 3, 1))));

        Assert.Equal(20, drafts.Count);
        Assert.All(results, result => Assert.Equal(IssueOutcome.Issued, result.Outcome));
        var numbers = results.Select(result => result.Invoice?.Number ?? string.Empty).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(Enumerable.Range(1, 20).Select(n => $"FR-2031-{n:D4}").ToList(), numbers);
    }

    [Fact]
    public async Task AC_I5_Issue_FailsAfterNumbering_NoGap()
    {
        var first = await DraftAsync(_postgres, await AccountAsync(_postgres), new BillingMonth(2027, 3));
        var failingAccount = await AccountAsync(_postgres);
        var second = await DraftAsync(_postgres, failingAccount, new BillingMonth(2027, 3));
        var issueDate = new DateOnly(2032, 4, 1);
        var issuedFirst = await IssueAsync(_postgres, first.Id, issueDate);
        var failed = await IssueAsync(_postgres, second.Id, issueDate, new FailIssuedInvoiceInsertInterceptor(failingAccount));

        var retried = await IssueAsync(_postgres, second.Id, issueDate);

        Assert.Equal(IssueOutcome.Failed, failed.Outcome);
        Assert.Equal("FR-2032-0001", issuedFirst.Invoice?.Number);
        Assert.Equal("FR-2032-0002", retried.Invoice?.Number);
    }

    [Fact]
    public async Task AC_I6_Issue_NewYear_RestartsAt0001()
    {
        var drafts = new List<InvoiceDraft>();
        for (var account = 0; account < 3; account++)
        {
            drafts.Add(await DraftAsync(_postgres, await AccountAsync(_postgres), new BillingMonth(2027, 4)));
        }

        await IssueAsync(_postgres, drafts[0].Id, new DateOnly(2033, 12, 30));
        await IssueAsync(_postgres, drafts[1].Id, new DateOnly(2033, 12, 31));

        var newYear = await IssueAsync(_postgres, drafts[2].Id, new DateOnly(2034, 1, 1));

        Assert.Equal("FR-2034-0001", newYear.Invoice?.Number);
    }
}
