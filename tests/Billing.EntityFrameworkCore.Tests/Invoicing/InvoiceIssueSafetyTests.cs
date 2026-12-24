using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

[Collection(PostgresCollection.Name)]
public sealed class InvoiceIssueSafetyTests
{
    private static readonly BillingMonth January = new(2027, 1);
    private static readonly DateOnly IssueDate = new(2027, 2, 1);

    private readonly PostgresFixture _postgres;

    public InvoiceIssueSafetyTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task IssueAsync_WithMissingBillingEmail_ReturnsMissingDetails()
    {
        var accountId = await AccountAsync(_postgres, AccountStatus.Incomplete, billingEmail: null);
        var draft = await DraftAsync(_postgres, accountId, January);

        var result = await IssueAsync(_postgres, draft.Id, IssueDate);

        Assert.Equal(IssueOutcome.MissingDetails, result.Outcome);
        Assert.Null(result.Invoice);
    }

    [Fact]
    public async Task IssueAsync_WithUnknownDraftId_ReturnsNotFound()
    {
        const long unknownDraftId = long.MaxValue;

        var result = await IssueAsync(_postgres, unknownDraftId, IssueDate);

        Assert.Equal(IssueOutcome.NotFound, result.Outcome);
        Assert.Null(result.Invoice);
    }

    [Fact]
    public async Task IssueAsync_WithTwoDraftsOfOneAccountInParallel_BillsEachMonthOnce()
    {
        var accountId = await AccountAsync(_postgres);
        var januaryDraft = await DraftAsync(_postgres, accountId, January);
        var februaryDraft = await DraftAsync(_postgres, accountId, new BillingMonth(2027, 2));

        var results = await Task.WhenAll(IssueAsync(_postgres, januaryDraft.Id, IssueDate), IssueAsync(_postgres, februaryDraft.Id, IssueDate));

        var issued = results.Where(result => result.Outcome == IssueOutcome.Issued).Select(result => result.Invoice).OfType<IssuedInvoice>().ToList();
        Assert.Single(issued.SelectMany(invoice => invoice.Lines), line => line.Code == ChargeCode.Fee && line.From == January.Start);
        Assert.Equal(issued.Count, issued.Select(invoice => invoice.Number).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task IssueAsync_WhenRetriedAfterCommit_ReturnsTheOneIssuedInvoice()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);
        await using var context = _postgres.CreateContext(dependencies => new RetryAfterCommitStrategy(dependencies));

        var result = await new InvoiceIssuer(context, new RatingEngine()).IssueAsync(draft.Id, IssueDate, Issuer, CancellationToken.None);

        Assert.Equal(IssueOutcome.Issued, result.Outcome);
        Assert.Equal(draft.Id, result.Invoice?.DraftId);
    }

    [Fact]
    public async Task IssueAsync_WithLateUsageInInvoicedMonth_BillsItOnTheNextInvoiceOnce()
    {
        var accountId = await AccountAsync(_postgres);
        await IssueAsync(_postgres, (await DraftAsync(_postgres, accountId, January)).Id, IssueDate);
        await AddUnitAsync(_postgres, accountId, new DateTime(2027, 1, 20, 10, 0, 0, DateTimeKind.Utc));
        var february = await IssueAsync(_postgres, (await DraftAsync(_postgres, accountId, new BillingMonth(2027, 2))).Id, new DateOnly(2027, 3, 1));
        var marchDraft = await DraftAsync(_postgres, accountId, new BillingMonth(2027, 3));

        var march = await IssueAsync(_postgres, marchDraft.Id, new DateOnly(2027, 4, 1));

        var lateLine = Assert.Single(february.Invoice?.Lines ?? [], line => line.Code == Item);
        Assert.Equal(January.Start, lateLine.From);
        Assert.Equal(1m, lateLine.Quantity);
        Assert.DoesNotContain(march.Invoice?.Lines ?? [], line => line.Code == Item);
    }

    [Fact]
    public async Task DraftMonthAsync_WhenMonthEndsAfterToday_ThrowsMonthNotClosed()
    {
        var lastDayNoon = new FixedClock(new DateTimeOffset(2027, 1, 31, 12, 0, 0, TimeSpan.Zero));
        await using var context = _postgres.CreateContext();
        var service = new MonthCloseService(context, new RatingEngine(), lastDayNoon);

        var refusal = await Assert.ThrowsAsync<MonthNotClosedException>(() => service.DraftMonthAsync(January, CancellationToken.None));

        Assert.Equal(January, refusal.Month);
    }
}
