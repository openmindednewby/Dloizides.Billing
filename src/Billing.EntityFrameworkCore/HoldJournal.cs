using System.Text.Json;

namespace Billing.EntityFrameworkCore;

internal sealed class HoldJournal
{
    private readonly MoneyStore _store;
    private readonly IBillingAuditWriter _audit;

    public HoldJournal(MoneyStore store, IBillingAuditWriter audit)
    {
        _store = store;
        _audit = audit;
    }

    public async Task AppendAsync(HoldState before, AccessHoldEvent row, CancellationToken cancellationToken)
    {
        _store.Add(row);
        await _store.SaveAsync(cancellationToken);
        var after = before.After(row);
        var entry = new BillingAuditEntry(row.AccountId, ActionOf(row.Kind), row.Actor, row.AtUtc, JsonSerializer.Serialize(before), JsonSerializer.Serialize(after));
        await _audit.WriteAsync(entry, cancellationToken);
    }

    private static string ActionOf(AccessHoldEventKind kind) => kind switch
    {
        AccessHoldEventKind.Placed => AccessHoldService.PlacedAction,
        AccessHoldEventKind.Postponed => AccessHoldService.PostponedAction,
        _ => AccessHoldService.LiftedAction,
    };
}
