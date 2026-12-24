using Billing.Rating;
using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore;

internal sealed class InvoicingStore
{
    private readonly BillingDbContext _context;

    public InvoicingStore(BillingDbContext context)
    {
        _context = context;
    }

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

    public Task<List<BillingAccount>> AccountsWithoutDraftAsync(BillingMonth month, CancellationToken cancellationToken)
    {
        var lastDay = month.LastDay;
        return _context.Accounts
            .AsNoTracking()
            .Where(account => account.Status != AccountStatus.Closed && account.ActivationDate <= lastDay)
            .Where(account => !_context.InvoiceDrafts.Any(draft => draft.AccountId == account.AccountId && draft.Month == month))
            .OrderBy(account => account.AccountId)
            .ToListAsync(cancellationToken);
    }

    public Task<BillingAccount> AccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        _context.Accounts.AsNoTracking().SingleAsync(account => account.AccountId == accountId, cancellationToken);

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

        var endUtc = UtcStart(month.NextStart);
        var usage = _context.UsageEvents.Where(row => row.AccountId == account.AccountId && row.OccurredAtUtc < endUtc);
        if (invoiced.Count > 0)
        {
            var fromUtc = UtcStart(invoiced[^1].NextStart);
            usage = usage.Where(row => row.OccurredAtUtc >= fromUtc);
        }

        return new RatingInput
        {
            AccountId = account.AccountId,
            Month = month,
            ActivationDate = account.ActivationDate,
            Prices = await _context.PriceSchedules.Where(price => price.AccountId == account.AccountId).ToListAsync(cancellationToken),
            Settings = [],
            UsageEvents = await usage.ToListAsync(cancellationToken),
            SeatChanges = await _context.SeatChanges.Where(row => row.AccountId == account.AccountId && row.AtUtc < endUtc).ToListAsync(cancellationToken),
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

    private static DateTime UtcStart(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
}
