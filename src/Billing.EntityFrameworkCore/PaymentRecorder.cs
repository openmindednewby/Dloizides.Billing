using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore;

/// <summary>Records a payment by hand; clearing the last overdue invoice lifts a non-payment hold.</summary>
public sealed class PaymentRecorder
{
    public const string RecordedAction = "billing.payment.recorded";

    private readonly InvoicingStore _invoicing;
    private readonly MoneyStore _store;
    private readonly HoldJournal _journal;
    private readonly IBillingAuditWriter _audit;
    private readonly TimeProvider _clock;

    public PaymentRecorder(BillingDbContext context, IBillingAuditWriter audit, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(audit);
        _invoicing = new InvoicingStore(context);
        _store = new MoneyStore(context);
        _journal = new HoldJournal(_store, audit);
        _audit = audit;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Records one payment once per operation id and returns the invoice's open amount after it.</summary>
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

        if (request.OperationId == Guid.Empty)
        {
            return new PaymentResult(PaymentOutcome.InvalidOperationId);
        }

        var write = new PaymentWrite(request, recorder, accountId, request.OperationId ?? Guid.NewGuid());
        return await AccountTransaction.RunAsync(
            _invoicing,
            accountId,
            token => RecordLockedAsync(write, token),
            token => StoredAsync(write, token),
            new PaymentResult(PaymentOutcome.Conflict),
            cancellationToken);
    }

    private static bool Replays(PaymentRecord payment, PaymentWrite write) =>
        payment.AccountId == write.AccountId
        && payment.InvoiceId == write.Request.InvoiceId
        && payment.Amount == write.Request.Amount
        && payment.PaidOn == write.Request.PaidOn
        && string.Equals(payment.Reference, write.Request.Reference, StringComparison.Ordinal);

    private static string AfterJson(PaymentRecord payment) =>
        JsonSerializer.Serialize(new RecordedPayment(payment.InvoiceId, payment.PaidOn, payment.Amount, payment.Reference));

    private async Task<ExecutionResult<PaymentResult>> StoredAsync(PaymentWrite write, CancellationToken cancellationToken)
    {
        if (await _store.PaymentByOperationAsync(write.AccountId, write.OperationId, cancellationToken) is not { } payment)
        {
            return new ExecutionResult<PaymentResult>(successful: false, result: new PaymentResult(PaymentOutcome.Recorded));
        }

        if (!Replays(payment, write))
        {
            return new ExecutionResult<PaymentResult>(successful: true, result: new PaymentResult(PaymentOutcome.Conflict));
        }

        var open = await _store.OpenAmountAsync(payment.InvoiceId, cancellationToken);
        var lifted = await _store.HoldEventExistsAsync(write.AccountId, AccessHoldEventKind.Lifted, write.OperationId, cancellationToken);
        return new ExecutionResult<PaymentResult>(successful: true, result: new PaymentResult(PaymentOutcome.Recorded, open, lifted));
    }

    private async Task<PaymentResult> RecordLockedAsync(PaymentWrite write, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var payment = new PaymentRecord
        {
            OperationId = write.OperationId,
            InvoiceId = write.Request.InvoiceId,
            AccountId = write.AccountId,
            PaidOn = write.Request.PaidOn,
            Amount = write.Request.Amount,
            Reference = write.Request.Reference,
            RecordedBy = write.Recorder,
            RecordedAtUtc = now,
        };
        _store.Add(payment);
        await _audit.WriteAsync(new BillingAuditEntry(payment.AccountId, RecordedAction, write.Recorder, now, BeforeJson: null, AfterJson(payment)), cancellationToken);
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
            OperationId = write.OperationId,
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

    private sealed record RecordedPayment(long InvoiceId, DateOnly PaidOn, decimal Amount, string Reference);

    private sealed record PaymentWrite(PaymentRequest Request, Actor Recorder, Guid AccountId, Guid OperationId);
}
