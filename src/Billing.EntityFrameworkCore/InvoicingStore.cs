using System.Globalization;
using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Billing.EntityFrameworkCore;

internal sealed class InvoicingStore
{
    private const string DraftPerMonthIndex = "IX_InvoiceDrafts_AccountId_Month";

    private readonly BillingDbContext _context;
    private readonly ExtraChargeStore _extraCharges;

    public InvoicingStore(BillingDbContext context)
    {
        _context = context;
        _extraCharges = new ExtraChargeStore(context);
    }

    public static string NumberOf(string series, int year, int sequence) =>
        string.Create(CultureInfo.InvariantCulture, $"{series}-{year}-{sequence:D4}");

    public static IReadOnlyList<DraftWarning> WarningsFor(BillingAccount account)
    {
        var warnings = new List<DraftWarning>();
        if (account.Vat is null)
        {
            warnings.Add(DraftWarning.MissingVatTreatment);
        }

        if (string.IsNullOrWhiteSpace(account.BillingEmail))
        {
            warnings.Add(DraftWarning.MissingBillingEmail);
        }

        return warnings;
    }

    public Task<List<BillingAccount>> AccountsWithoutDraftAsync(BillingMonth month, CancellationToken cancellationToken) =>
        AccountsWithoutDraft(month).OrderBy(account => account.AccountId).ToListAsync(cancellationToken);

    public Task<List<BillingAccount>> AccountsWithoutDraftAsync(BillingMonth month, IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken) =>
        AccountsWithoutDraft(month)
            .Where(account => accountIds.Contains(account.AccountId))
            .OrderBy(account => account.AccountId)
            .ToListAsync(cancellationToken);

    public IExecutionStrategy ExecutionStrategy() => _context.Database.CreateExecutionStrategy();

    public void ForgetTracked() => _context.ChangeTracker.Clear();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        _context.Database.BeginTransactionAsync(cancellationToken);

    public Task<Guid?> DraftAccountIdAsync(long draftId, CancellationToken cancellationToken) =>
        _context.InvoiceDrafts
            .Where(row => row.Id == draftId)
            .Select(row => (Guid?)row.AccountId)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<InvoiceDraft> DraftAsync(long draftId, CancellationToken cancellationToken) =>
        _context.InvoiceDrafts.SingleAsync(row => row.Id == draftId, cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);

    public Task AddIssuedAsync(IssuedInvoice invoice, CancellationToken cancellationToken)
    {
        _context.IssuedInvoices.Add(invoice);
        return _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryAddDraftAsync(InvoiceDraft draft, CancellationToken cancellationToken)
    {
        var entry = _context.InvoiceDrafts.Add(draft);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: DraftPerMonthIndex })
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public Task<BillingAccount> AccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        _context.Accounts.AsNoTracking().SingleAsync(account => account.AccountId == accountId, cancellationToken);

    public Task LockAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        _context.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM billing."Accounts" WHERE "AccountId" = {accountId} FOR UPDATE""",
            cancellationToken);

    public Task<IssuedInvoice?> IssuedForDraftAsync(long draftId, CancellationToken cancellationToken) =>
        _context.IssuedInvoices
            .AsNoTracking()
            .Include(invoice => invoice.Lines.OrderBy(line => line.Position))
            .SingleOrDefaultAsync(invoice => invoice.DraftId == draftId, cancellationToken);

    public async Task<RatingInput?> RatingInputAsync(BillingAccount account, BillingMonth month, CancellationToken cancellationToken)
    {
        var issuedMonths = await _context.IssuedInvoices
            .Where(invoice => invoice.AccountId == account.AccountId)
            .Select(invoice => invoice.Month)
            .ToListAsync(cancellationToken);
        var invoiced = CoveredMonths(account.ActivationDate, issuedMonths);
        if (invoiced.Contains(month))
        {
            return null;
        }

        var endUtc = UtcDay.Start(month.NextStart);
        var settings = await _context.BillingSettings
            .AsNoTracking()
            .Where(setting => setting.Scope == SettingScope.Global || setting.AccountId == account.AccountId)
            .OrderBy(setting => setting.Id)
            .ToListAsync(cancellationToken);
        var ledgerStart = new SettingBook(settings, account.AccountId, account.Mode).LedgerStartFor(month);

        return new RatingInput
        {
            AccountId = account.AccountId,
            Month = month,
            ActivationDate = account.ActivationDate,
            Prices = await _context.PriceSchedules.AsNoTracking().Where(price => price.AccountId == account.AccountId).OrderBy(price => price.Id).ToListAsync(cancellationToken),
            Settings = settings,
            UsageEvents = [],
            UsageBuckets = await UnbilledUsage(account.AccountId, UtcDay.Start(ledgerStart), endUtc).ToListAsync(cancellationToken),
            ExtraCharges = await _extraCharges.ForRatingAsync([account.AccountId], cancellationToken),
            SeatChanges = await _context.SeatChanges.AsNoTracking().Where(row => row.AccountId == account.AccountId && row.AtUtc < endUtc).OrderBy(row => row.Id).ToListAsync(cancellationToken),
            Holds = [],
            InvoicedMonths = invoiced,
            Vat = account.Vat,
            Mode = account.Mode,
        };
    }

    public async Task<int> TakeNumberAsync(string series, int year, CancellationToken cancellationToken)
    {
        var taken = await _context.Database.SqlQuery<int>($"""
            INSERT INTO billing."DocumentSeries" ("Series", "Year", "Next") VALUES ({series}, {year}, 2)
            ON CONFLICT ("Series", "Year") DO UPDATE SET "Next" = billing."DocumentSeries"."Next" + 1
            RETURNING "Next" - 1 AS "Value"
            """).ToListAsync(cancellationToken);
        return taken.Single();
    }

    private IQueryable<UsageBucket> UnbilledUsage(Guid accountId, DateTime fromUtc, DateTime endUtc)
    {
        var billedRows = _context.IssuedInvoices
            .Where(invoice => invoice.AccountId == accountId)
            .SelectMany(invoice => invoice.Lines)
            .SelectMany(line => line.LedgerRowIds, (line, rowId) => new { line.Code, RowId = rowId });
        return _context.UsageEvents
            .Where(row => row.AccountId == accountId && row.OccurredAtUtc >= fromUtc && row.OccurredAtUtc < endUtc)
            .Where(row => !billedRows.Any(billed => billed.RowId == row.Id && billed.Code == row.Code))
            .GroupBy(row => new { row.OccurredAtUtc.Year, row.OccurredAtUtc.Month, row.Code, row.UnitPriceInForce })
            .Select(bucket => new UsageBucket
            {
                Month = new BillingMonth(bucket.Key.Year, bucket.Key.Month),
                Code = bucket.Key.Code,
                UnitAmount = bucket.Key.UnitPriceInForce,
                LedgerRowIds = EF.Functions.ArrayAgg(bucket.OrderBy(row => row.Id).Select(row => row.Id)),
            });
    }

    private IQueryable<BillingAccount> AccountsWithoutDraft(BillingMonth month)
    {
        var lastDay = month.LastDay;
        return _context.Accounts
            .AsNoTracking()
            .Where(account => account.Status != AccountStatus.Closed && account.ActivationDate <= lastDay)
            .Where(account => !_context.InvoiceDrafts.Any(draft => draft.AccountId == account.AccountId && draft.Month == month));
    }

    private static List<BillingMonth> CoveredMonths(DateOnly activation, IReadOnlyCollection<BillingMonth> issuedMonths)
    {
        var covered = new List<BillingMonth>();
        if (issuedMonths.Count == 0)
        {
            return covered;
        }

        var lastIssued = issuedMonths.MaxBy(issued => issued.Start);
        for (var month = BillingMonth.Of(activation); month.Start <= lastIssued.Start; month = month.Next())
        {
            covered.Add(month);
        }

        return covered;
    }
}
