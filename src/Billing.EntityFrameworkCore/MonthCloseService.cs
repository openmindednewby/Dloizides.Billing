using Billing.Rating;

namespace Billing.EntityFrameworkCore;

/// <summary>Drafts one unnumbered invoice per billable account month that has no draft and no issued invoice yet.</summary>
public sealed class MonthCloseService
{
    private readonly BillingDbContext _context;
    private readonly IRatingEngine _engine;
    private readonly InvoicingStore _store;

    public MonthCloseService(BillingDbContext context, IRatingEngine engine)
    {
        _context = context;
        _engine = engine;
        _store = new InvoicingStore(context);
    }

    /// <summary>Rates each account on its own and saves its draft; returns only the drafts this run created.</summary>
    public async Task<IReadOnlyList<InvoiceDraft>> DraftMonthAsync(BillingMonth month, CancellationToken cancellationToken)
    {
        var drafts = new List<InvoiceDraft>();
        foreach (var account in await _store.AccountsWithoutDraftAsync(month, cancellationToken))
        {
            if (await _store.RatingInputAsync(account, month, cancellationToken) is not { } input)
            {
                continue;
            }

            var draft = InvoiceDraft.From(_engine.Rate(input), InvoicingStore.WarningsFor(account));
            _context.InvoiceDrafts.Add(draft);
            await _context.SaveChangesAsync(cancellationToken);
            drafts.Add(draft);
        }

        return drafts;
    }
}
