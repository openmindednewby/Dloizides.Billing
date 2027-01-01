namespace Billing.EntityFrameworkCore;

/// <summary>Reads an issued invoice's credited, paid and open amounts.</summary>
public sealed class InvoiceBalanceReader
{
    private readonly MoneyStore _store;

    public InvoiceBalanceReader(BillingDbContext context)
    {
        _store = new MoneyStore(context);
    }

    /// <summary>The balance of one invoice, or null when no such invoice was issued.</summary>
    public Task<InvoiceBalance?> GetAsync(long invoiceId, CancellationToken cancellationToken) =>
        _store.BalanceAsync(invoiceId, cancellationToken);

    /// <summary>The credited and remaining net of each line of one invoice, in invoice order; empty for an unknown invoice.</summary>
    public Task<IReadOnlyList<InvoiceLineCredit>> LineCreditsAsync(long invoiceId, CancellationToken cancellationToken) =>
        _store.LineCreditsAsync(invoiceId, cancellationToken);
}
