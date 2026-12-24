namespace Billing.EntityFrameworkCore;

/// <summary>Reads an account's hold state and overdue total from its append-only hold events and invoices.</summary>
public sealed class AccessHoldReader : IAccessHoldReader
{
    private readonly MoneyStore _store;
    private readonly TimeProvider _clock;

    public AccessHoldReader(BillingDbContext context, TimeProvider? clock = null)
    {
        _store = new MoneyStore(context);
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<bool> IsOnHoldAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await _store.HoldStateAsync(accountId, _clock.GetUtcNow().UtcDateTime, cancellationToken)).Active;

    /// <inheritdoc/>
    public async Task<HoldStatus> StatusAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var state = await _store.HoldStateAsync(accountId, now, cancellationToken);
        var overdue = await _store.OverdueTotalAsync(accountId, DateOnly.FromDateTime(now), cancellationToken);
        return new HoldStatus(state.Active, state.SinceUtc, overdue);
    }
}
