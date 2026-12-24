using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

[Collection(PostgresCollection.Name)]
public sealed class InvoiceReviewFixTests
{
    private static readonly BillingMonth January = new(2027, 1);
    private static readonly BillingMonth February = new(2027, 2);
    private static readonly DateOnly IssueDate = new(2027, 3, 1);

    private readonly PostgresFixture _postgres;

    public InvoiceReviewFixTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task IssueAsync_WhenSaveFails_ReturnsFailedAndLogsError()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);
        var logger = new RecordingLogger<InvoiceIssuer>();
        await using var context = _postgres.CreateContext(new FailIssuedInvoiceInsertInterceptor(accountId));

        var result = await new InvoiceIssuer(context, new RatingEngine(), InvoiceIssuer.DefaultSeries, logger).IssueAsync(draft.Id, IssueDate, Issuer, CancellationToken.None);

        Assert.Equal(IssueOutcome.Failed, result.Outcome);
        Assert.Contains(LogLevel.Error, logger.Levels);
    }

    [Fact]
    public async Task IssueAsync_WithCancelledToken_ThrowsOperationCanceled()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);
        await using var context = _postgres.CreateContext();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var issue = () => new InvoiceIssuer(context, new RatingEngine()).IssueAsync(draft.Id, IssueDate, Issuer, cancelled.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(issue);
    }

    [Fact]
    public async Task IssueAsync_WhenDraftReadThrows_PropagatesTheException()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);
        await using var context = _postgres.CreateContext(new ThrowOnDraftReadInterceptor());

        var issue = () => new InvoiceIssuer(context, new RatingEngine()).IssueAsync(draft.Id, IssueDate, Issuer, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(issue);
    }

    [Fact]
    public async Task IssueAsync_WhenLaterMonthAlreadyIssued_ReturnsCovered()
    {
        var accountId = await AccountAsync(_postgres);
        var januaryDraft = await DraftAsync(_postgres, accountId, January);
        var februaryDraft = await DraftAsync(_postgres, accountId, February);
        await IssueAsync(_postgres, februaryDraft.Id, IssueDate);

        var result = await IssueAsync(_postgres, januaryDraft.Id, IssueDate);

        Assert.Equal(IssueOutcome.Covered, result.Outcome);
    }

    [Fact]
    public async Task IssueAsync_WithDefaultSeries_NumbersWithInvPrefix()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);
        await using var context = _postgres.CreateContext();

        var result = await new InvoiceIssuer(context, new RatingEngine()).IssueAsync(draft.Id, IssueDate, Issuer, CancellationToken.None);

        Assert.StartsWith("INV-2027-", result.Invoice?.Number, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DraftMonthAsync_WhenAnotherRunDraftsTheAccountFirst_SkipsItAndDraftsTheRest()
    {
        var raced = await AccountAsync(_postgres);
        var other = await AccountAsync(_postgres);
        await using var context = _postgres.CreateContext(new CompetingDraftInterceptor(_postgres, raced));

        var drafts = await new MonthCloseService(context, new RatingEngine(), AfterClose).DraftMonthAsync(January, CancellationToken.None);

        Assert.DoesNotContain(drafts, draft => draft.AccountId == raced);
        Assert.Single(drafts, draft => draft.AccountId == other);
        Assert.Equal(1, drafts.Skipped);
    }

    [Fact]
    public async Task DraftMonthAsync_WhenDraftIdCollides_ThrowsDbUpdateException()
    {
        var existing = await DraftAsync(_postgres, await AccountAsync(_postgres), February);
        var colliding = await AccountAsync(_postgres);
        await using var context = _postgres.CreateContext(new AlterDraftInterceptor(colliding, entry => entry.Property(draft => draft.Id).CurrentValue = existing.Id));

        var close = () => new MonthCloseService(context, new RatingEngine(), AfterClose).DraftMonthAsync(January, CancellationToken.None);

        await Assert.ThrowsAsync<DbUpdateException>(close);
    }

    [Fact]
    public async Task DraftMonthAsync_WhenDraftAccountIsUnknown_ThrowsDbUpdateException()
    {
        var accountId = await AccountAsync(_postgres);
        var unknownAccount = Guid.Parse("0f0e0d0c-0b0a-4908-8706-050403020100");
        await using var context = _postgres.CreateContext(new AlterDraftInterceptor(accountId, entry => entry.Property(draft => draft.AccountId).CurrentValue = unknownAccount));

        var close = () => new MonthCloseService(context, new RatingEngine(), AfterClose).DraftMonthAsync(January, CancellationToken.None);

        await Assert.ThrowsAsync<DbUpdateException>(close);
    }
}
