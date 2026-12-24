using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Invoicing;

[Collection(PostgresCollection.Name)]
public sealed class InvoiceIssueTests
{
    private const string CheckViolation = "23514";
    private static readonly BillingMonth January = new(2027, 1);
    private static readonly DateOnly IssueDate = new(2027, 2, 1);

    private readonly PostgresFixture _postgres;

    public InvoiceIssueTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task AC_I1_MonthClose_OneDraftPerBillableAccount_NoNumber()
    {
        var active = await AccountAsync(_postgres, AccountStatus.Active);
        var incomplete = await AccountAsync(_postgres, AccountStatus.Incomplete, billingEmail: null);
        var closed = await AccountAsync(_postgres, AccountStatus.Closed);
        var notYetActive = await AccountAsync(_postgres, activation: new DateOnly(2027, 3, 1));
        await using var context = _postgres.CreateContext();

        var drafts = await new MonthCloseService(context, new RatingEngine(), AfterClose).DraftMonthAsync(January, CancellationToken.None);

        Assert.Single(drafts, draft => draft.AccountId == active);
        Assert.Single(drafts, draft => draft.AccountId == incomplete);
        Assert.DoesNotContain(drafts, draft => draft.AccountId == closed);
        Assert.DoesNotContain(drafts, draft => draft.AccountId == notYetActive);
        Assert.Null(typeof(InvoiceDraft).GetProperty("Number"));
    }

    [Fact]
    public async Task AC_I1_MonthClose_RunTwice_NoSecondDraft()
    {
        var accountId = await AccountAsync(_postgres);
        await DraftAsync(_postgres, accountId, January);
        await using var context = _postgres.CreateContext();

        var secondRun = await new MonthCloseService(context, new RatingEngine(), AfterClose).DraftMonthAsync(January, CancellationToken.None);

        Assert.DoesNotContain(secondRun, draft => draft.AccountId == accountId);
    }

    [Fact]
    public async Task AC_I2_MonthClose_MissingVatAndEmail_DraftWarns()
    {
        var missing = await AccountAsync(_postgres, AccountStatus.Incomplete, billingEmail: null, vat: null);
        await using (var context = _postgres.CreateContext())
        {
            await context.Accounts.Where(account => account.AccountId == missing).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Vat, (VatTreatment?)null));
        }

        var draft = await DraftAsync(_postgres, missing, January);

        Assert.Contains(DraftWarning.MissingVatTreatment, draft.Warnings);
        Assert.Contains(DraftWarning.MissingBillingEmail, draft.Warnings);
    }

    [Fact]
    public async Task AC_I2_MonthClose_CompleteAccount_NoWarnings()
    {
        var complete = await AccountAsync(_postgres, AccountStatus.Active, vat: Standard19);

        var draft = await DraftAsync(_postgres, complete, January);

        Assert.Empty(draft.Warnings);
    }

    [Fact]
    public async Task AC_I7_IssuedInvoice_UpdateAndDelete_Rejected23514()
    {
        var accountId = await AccountAsync(_postgres);
        var issued = await IssueAsync(_postgres, (await DraftAsync(_postgres, accountId, January)).Id, IssueDate);
        await using var context = _postgres.CreateContext();

        var updateState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("UPDATE billing.\"IssuedInvoices\" SET \"DueDate\" = \"DueDate\" + 1 WHERE \"AccountId\" = {0}", accountId));
        var deleteState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("DELETE FROM billing.\"IssuedInvoices\" WHERE \"AccountId\" = {0}", accountId));

        Assert.Equal(IssueOutcome.Issued, issued.Outcome);
        Assert.True(updateState == CheckViolation, $"UPDATE on an issued invoice must fail with {CheckViolation}, got {updateState ?? "no error"}");
        Assert.True(deleteState == CheckViolation, $"DELETE on an issued invoice must fail with {CheckViolation}, got {deleteState ?? "no error"}");
    }

    [Fact]
    public async Task AC_I8_Issue_StaleDraft_RefusedAndRedrafted()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);
        await AddUnitAsync(_postgres, accountId, new DateTime(2027, 1, 20, 10, 0, 0, DateTimeKind.Utc));

        var result = await IssueAsync(_postgres, draft.Id, IssueDate);

        Assert.Equal(IssueOutcome.StaleRedrafted, result.Outcome);
        Assert.Null(result.Invoice);
        Assert.NotNull(result.RedraftedDraft);
        Assert.Equal(1m, result.RedraftedDraft.Lines.Where(line => line.Code == Item).Sum(line => line.Quantity));
    }

    [Fact]
    public async Task AC_I9_Issue_AlreadyIssued_Refused()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);
        await IssueAsync(_postgres, draft.Id, IssueDate);

        var again = await IssueAsync(_postgres, draft.Id, IssueDate);

        Assert.Equal(IssueOutcome.AlreadyIssued, again.Outcome);
        Assert.Null(again.Invoice);
    }

    [Fact]
    public async Task AC_I10_IssueMany_OneFails_OthersIssued()
    {
        var first = await AccountAsync(_postgres);
        var failing = await AccountAsync(_postgres);
        var third = await AccountAsync(_postgres);
        await using var closeContext = _postgres.CreateContext();
        var drafts = await new MonthCloseService(closeContext, new RatingEngine(), AfterClose).DraftMonthAsync(January, CancellationToken.None);
        var draftIds = new[] { first, failing, third }.Select(accountId => drafts.Single(draft => draft.AccountId == accountId).Id).ToList();

        await using var context = _postgres.CreateContext(new FailIssuedInvoiceInsertInterceptor(failing));
        var results = await new InvoiceIssuer(context, new RatingEngine()).IssueManyAsync(draftIds, IssueDate, Issuer, CancellationToken.None);

        Assert.Equal([IssueOutcome.Issued, IssueOutcome.Failed, IssueOutcome.Issued], results.Select(result => result.Outcome).ToList());
    }

    [Fact]
    public async Task AC_I11_Issue_FirstInvoiceSetupFirstLine_SecondHasNone()
    {
        var accountId = await AccountAsync(_postgres, setup: 15000m);
        var januaryInvoice = await IssueAsync(_postgres, (await DraftAsync(_postgres, accountId, January)).Id, IssueDate);
        var februaryDraft = await DraftAsync(_postgres, accountId, new BillingMonth(2027, 2));

        var februaryInvoice = await IssueAsync(_postgres, februaryDraft.Id, new DateOnly(2027, 3, 1));

        Assert.Equal(ChargeCode.Setup, januaryInvoice.Invoice?.Lines[0].Code);
        Assert.Equal(15000.00m, januaryInvoice.Invoice?.Lines[0].Net);
        Assert.DoesNotContain(februaryInvoice.Invoice?.Lines ?? [], line => line.Code == ChargeCode.Setup);
    }

    [Fact]
    public async Task AC_I12_Issue_DueDateIsIssuePlus30()
    {
        var accountId = await AccountAsync(_postgres);
        var draft = await DraftAsync(_postgres, accountId, January);

        var result = await IssueAsync(_postgres, draft.Id, IssueDate);

        Assert.Equal(new DateOnly(2027, 3, 3), result.Invoice?.DueDate);
    }

    private static async Task<string?> SqlStateOfAsync(Func<Task<int>> act)
    {
        try
        {
            await act();
            return null;
        }
        catch (PostgresException exception)
        {
            return exception.SqlState;
        }
    }
}
