using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore;

internal sealed class ExtraChargeStore
{
    private readonly BillingDbContext _context;

    public ExtraChargeStore(BillingDbContext context)
    {
        _context = context;
    }

    public void Add(ExtraCharge charge) => _context.ExtraCharges.Add(charge);

    public Task<BillingAccount?> AccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        _context.Accounts.AsNoTracking().SingleOrDefaultAsync(account => account.AccountId == accountId, cancellationToken);

    public Task<ExtraCharge?> ByOperationAsync(Guid accountId, Guid operationId, CancellationToken cancellationToken) =>
        _context.ExtraCharges
            .AsNoTracking()
            .SingleOrDefaultAsync(charge => charge.AccountId == accountId && charge.OperationId == operationId, cancellationToken);

    public Task<ExtraCharge?> LiveAsync(Guid accountId, long chargeId, CancellationToken cancellationToken) =>
        _context.ExtraCharges
            .SingleOrDefaultAsync(charge => charge.Id == chargeId && charge.AccountId == accountId && charge.RemovedAtUtc == null, cancellationToken);

    public Task<ExtraCharge?> RemovedAtAsync(Guid accountId, long chargeId, DateTime removedAtUtc, CancellationToken cancellationToken) =>
        _context.ExtraCharges
            .AsNoTracking()
            .SingleOrDefaultAsync(charge => charge.Id == chargeId && charge.AccountId == accountId && charge.RemovedAtUtc == removedAtUtc, cancellationToken);

    public Task<ExtraCharge?> LiveReplacementAsync(long chargeId, CancellationToken cancellationToken) =>
        _context.ExtraCharges
            .AsNoTracking()
            .SingleOrDefaultAsync(charge => charge.ReplacesId == chargeId && charge.RemovedAtUtc == null, cancellationToken);

    public Task<List<ExtraCharge>> AllLiveAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken) =>
        _context.ExtraCharges
            .AsNoTracking()
            .Where(charge => accountIds.Contains(charge.AccountId) && charge.RemovedAtUtc == null)
            .OrderBy(charge => charge.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ExtraCharge>> ForRatingAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        var live = await AllLiveAsync(accountIds, cancellationToken);
        var billed = await LastInvoicedMonthsAsync(accountIds, live.Where(charge => charge.Kind == ChargeKind.OneOff), cancellationToken);
        return live.Where(charge => charge.Kind != ChargeKind.OneOff || !billed.ContainsKey(charge.Code)).ToList();
    }

    public async Task<IReadOnlyDictionary<ChargeCode, BillingMonth>> LastInvoicedMonthsAsync(IReadOnlyCollection<Guid> accountIds, IEnumerable<ExtraCharge> charges, CancellationToken cancellationToken)
    {
        var codes = charges.Select(charge => charge.Code).ToList();
        if (codes.Count == 0)
        {
            return new Dictionary<ChargeCode, BillingMonth>();
        }

        return await _context.IssuedInvoices
            .Where(invoice => accountIds.Contains(invoice.AccountId))
            .SelectMany(invoice => invoice.Lines)
            .Where(line => codes.Contains(line.Code))
            .GroupBy(line => line.Code)
            .Select(lines => new { Code = lines.Key, LastFrom = lines.Max(line => line.From) })
            .ToDictionaryAsync(billed => billed.Code, billed => BillingMonth.Of(billed.LastFrom), cancellationToken);
    }

    public async Task<BillingMonth> FirstFreeMonthAsync(BillingAccount account, CancellationToken cancellationToken)
    {
        var activationMonth = BillingMonth.Of(account.ActivationDate);
        var lastIssued = await _context.IssuedInvoices
            .Where(invoice => invoice.AccountId == account.AccountId)
            .OrderByDescending(invoice => invoice.Month)
            .Select(invoice => (BillingMonth?)invoice.Month)
            .FirstOrDefaultAsync(cancellationToken);
        return lastIssued is { } issued && issued.Start >= activationMonth.Start ? issued.Next() : activationMonth;
    }

    public Task<List<InvoiceDraft>> OpenDraftsAsync(Guid accountId, CancellationToken cancellationToken) =>
        _context.InvoiceDrafts
            .Where(draft => draft.AccountId == accountId && draft.IssuedInvoiceNumber == null)
            .OrderBy(draft => draft.Month)
            .ToListAsync(cancellationToken);
}
