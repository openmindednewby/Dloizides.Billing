namespace Billing.EntityFrameworkCore;

/// <summary>Records a payment by hand; clearing the last overdue invoice lifts a non-payment hold.</summary>
public sealed class PaymentRecorder
{
    private readonly InvoicingStore _invoicing;
    private readonly MoneyStore _store;
    private readonly HoldJournal _journal;
    private readonly TimeProvider _clock;

    public PaymentRecorder(BillingDbContext context, IBillingAuditWriter audit, TimeProvider? clock = null)
    {
        _invoicing = new InvoicingStore(context);
        _store = new MoneyStore(context);
        _journal = new HoldJournal(_store, audit);
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Records one payment and returns the invoice's open amount after it.</summary>
    public async Task<PaymentResult> RecordAsync(PaymentRequest request, Actor recorder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Reference))
        {
            return new PaymentResult(PaymentOutcome.ReferenceRequired);
        }

        if (request.Amount <= 0m)
        {
            return new PaymentResult(PaymentOutcome.InvalidAmount);
        }

        if (await _store.InvoiceAccountIdAsync(request.InvoiceId, cancellationToken) is not { } accountId)
        {
            return new PaymentResult(PaymentOutcome.InvoiceNotFound);
        }

        return await AccountTransaction.RunAsync(_invoicing, accountId, token => RecordLockedAsync(new PaymentWrite(request, recorder, accountId), token), cancellationToken);
    }

    private async Task<PaymentResult> RecordLockedAsync(PaymentWrite write, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        _store.Add(new PaymentRecord
        {
            InvoiceId = write.Request.InvoiceId,
            AccountId = write.AccountId,
            PaidOn = write.Request.PaidOn,
            Amount = write.Request.Amount,
            Reference = write.Request.Reference,
            RecordedBy = write.Recorder,
            RecordedAtUtc = now,
        });
        await _store.SaveAsync(cancellationToken);
        var open = await _store.OpenAmountAsync(write.Request.InvoiceId, cancellationToken);
        var lifted = await LiftWhenClearedAsync(write, now, cancellationToken);
        return new PaymentResult(PaymentOutcome.Recorded, open, lifted);
    }

    private async Task<bool> LiftWhenClearedAsync(PaymentWrite write, DateTime now, CancellationToken cancellationToken)
    {
        var state = await _store.HoldStateAsync(write.AccountId, now, cancellationToken);
        if (state is not { Active: true, Reason: HoldReason.NonPayment }
            || await _store.OverdueTotalAsync(write.AccountId, DateOnly.FromDateTime(now), cancellationToken) > 0m)
        {
            return false;
        }

        var row = new AccessHoldEvent
        {
            AccountId = write.AccountId,
            Kind = AccessHoldEventKind.Lifted,
            Reason = HoldReason.NonPayment,
            Note = $"paid: {write.Request.Reference}",
            Actor = write.Recorder,
            AtUtc = now,
        };
        await _journal.AppendAsync(state, row, cancellationToken);
        return true;
    }

    private sealed record PaymentWrite(PaymentRequest Request, Actor Recorder, Guid AccountId);
}
