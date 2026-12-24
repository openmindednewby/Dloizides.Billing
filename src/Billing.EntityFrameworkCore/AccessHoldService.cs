using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore;

/// <summary>Places, postpones and lifts a hold by hand: one hold event and one audit entry per change.</summary>
public sealed class AccessHoldService
{
    public const string PlacedAction = "billing.hold.placed";
    public const string PostponedAction = "billing.hold.postponed";
    public const string LiftedAction = "billing.hold.lifted";

    private readonly InvoicingStore _invoicing;
    private readonly MoneyStore _store;
    private readonly HoldJournal _journal;
    private readonly TimeProvider _clock;

    public AccessHoldService(BillingDbContext context, IBillingAuditWriter audit, TimeProvider? clock = null)
    {
        _invoicing = new InvoicingStore(context);
        _store = new MoneyStore(context);
        _journal = new HoldJournal(_store, audit);
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Places a manual hold; refused when the account is already on hold.</summary>
    public Task<HoldOutcome> PlaceAsync(Guid accountId, string reason, Actor actor, CancellationToken cancellationToken) =>
        PlaceAsync(accountId, reason, actor, Guid.NewGuid(), cancellationToken);

    /// <summary>Places a manual hold once per operation id; refused when the account is already on hold.</summary>
    public Task<HoldOutcome> PlaceAsync(Guid accountId, string reason, Actor actor, Guid operationId, CancellationToken cancellationToken) =>
        ChangeAsync(new HoldChange(accountId, AccessHoldEventKind.Placed, HoldReason.Manual, reason, Until: null, actor, operationId), cancellationToken);

    /// <summary>Holds off the non-payment hold until the given day.</summary>
    public Task<HoldOutcome> PostponeAsync(Guid accountId, DateOnly until, string reason, Actor actor, CancellationToken cancellationToken) =>
        PostponeAsync(accountId, until, reason, actor, Guid.NewGuid(), cancellationToken);

    /// <summary>Holds off the non-payment hold until the given day, once per operation id.</summary>
    public Task<HoldOutcome> PostponeAsync(Guid accountId, DateOnly until, string reason, Actor actor, Guid operationId, CancellationToken cancellationToken) =>
        ChangeAsync(new HoldChange(accountId, AccessHoldEventKind.Postponed, HoldReason.NonPayment, reason, until, actor, operationId), cancellationToken);

    /// <summary>Lifts the account's hold; refused when it is not on hold.</summary>
    public Task<HoldOutcome> LiftAsync(Guid accountId, string reason, Actor actor, CancellationToken cancellationToken) =>
        LiftAsync(accountId, reason, actor, Guid.NewGuid(), cancellationToken);

    /// <summary>Lifts the account's hold once per operation id; refused when it is not on hold.</summary>
    public Task<HoldOutcome> LiftAsync(Guid accountId, string reason, Actor actor, Guid operationId, CancellationToken cancellationToken) =>
        ChangeAsync(new HoldChange(accountId, AccessHoldEventKind.Lifted, HoldReason.Manual, reason, Until: null, actor, operationId), cancellationToken);

    private static HoldOutcome? RefusalOf(AccessHoldEventKind kind, HoldState state) => kind switch
    {
        AccessHoldEventKind.Placed when state.Active => HoldOutcome.AlreadyOnHold,
        AccessHoldEventKind.Lifted when !state.Active => HoldOutcome.NotOnHold,
        _ => null,
    };

    private async Task<HoldOutcome> ChangeAsync(HoldChange change, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(change.Note))
        {
            return HoldOutcome.ReasonRequired;
        }

        if (change.OperationId == Guid.Empty)
        {
            return HoldOutcome.InvalidOperationId;
        }

        if (!await _store.AccountExistsAsync(change.AccountId, cancellationToken))
        {
            return HoldOutcome.AccountNotFound;
        }

        return await AccountTransaction.RunAsync(
            _invoicing,
            change.AccountId,
            token => ChangeLockedAsync(change, token),
            token => StoredAsync(change, token),
            HoldOutcome.Conflict,
            cancellationToken);
    }

    private static bool Replays(AccessHoldEvent row, HoldChange change) =>
        row.AccountId == change.AccountId
        && row.Reason == change.Reason
        && row.Until == change.Until
        && string.Equals(row.Note, change.Note, StringComparison.Ordinal);

    private async Task<ExecutionResult<HoldOutcome>> StoredAsync(HoldChange change, CancellationToken cancellationToken) =>
        await _store.HoldEventByOperationAsync(change.AccountId, change.Kind, change.OperationId, cancellationToken) is { } row
            ? new ExecutionResult<HoldOutcome>(successful: true, result: Replays(row, change) ? HoldOutcome.Done : HoldOutcome.Conflict)
            : new ExecutionResult<HoldOutcome>(successful: false, result: HoldOutcome.Done);

    private async Task<HoldOutcome> ChangeLockedAsync(HoldChange change, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var state = await _store.HoldStateAsync(change.AccountId, now, cancellationToken);
        if (RefusalOf(change.Kind, state) is { } refused)
        {
            return refused;
        }

        var row = new AccessHoldEvent
        {
            OperationId = change.OperationId,
            AccountId = change.AccountId,
            Kind = change.Kind,
            Reason = change.Reason,
            Note = change.Note,
            Until = change.Until,
            Actor = change.Actor,
            AtUtc = now,
        };
        await _journal.AppendAsync(state, row, cancellationToken);
        return HoldOutcome.Done;
    }

    private sealed record HoldChange(Guid AccountId, AccessHoldEventKind Kind, HoldReason Reason, string Note, DateOnly? Until, Actor Actor, Guid OperationId);
}
