namespace Billing.EntityFrameworkCore;

/// <summary>Reads extra charges for a caller that rates a month itself, or lists them for one account.</summary>
public sealed class ExtraChargeReader
{
    private readonly ExtraChargeStore _store;

    public ExtraChargeReader(BillingDbContext context)
    {
        _store = new ExtraChargeStore(context);
    }

    /// <summary>The charges an invoice of these accounts would be rated with now; put each account's own in RatingInput.ExtraCharges.</summary>
    public Task<IReadOnlyList<ExtraCharge>> ForRatingAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accountIds);
        return _store.ForRatingAsync(accountIds, cancellationToken);
    }

    /// <summary>Every charge of one account that was not removed; null for an unknown account.</summary>
    public async Task<ExtraChargeOverview?> OverviewAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await _store.AccountAsync(accountId, cancellationToken) is not { } account)
        {
            return null;
        }

        var charges = await _store.AllLiveAsync([accountId], cancellationToken);
        var invoiced = await _store.LastInvoicedMonthsAsync([accountId], charges, cancellationToken);
        return new ExtraChargeOverview(
            await _store.FirstFreeMonthAsync(account, cancellationToken),
            charges.ConvertAll(charge => new ExtraChargeStatus(charge, invoiced.TryGetValue(charge.Code, out var last) ? last : null)));
    }
}
