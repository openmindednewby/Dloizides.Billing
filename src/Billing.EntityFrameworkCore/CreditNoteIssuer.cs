using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore;

/// <summary>Issues numbered append-only credit notes, whole or part, never over what was invoiced.</summary>
public sealed class CreditNoteIssuer
{
    public const string IssuedAction = "billing.creditnote.issued";

    private readonly InvoicingStore _invoicing;
    private readonly MoneyStore _store;
    private readonly IBillingAuditWriter _audit;
    private readonly string _series;
    private readonly TimeProvider _clock;

    public CreditNoteIssuer(BillingDbContext context, IBillingAuditWriter audit, string series, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(series);
        _invoicing = new InvoicingStore(context);
        _store = new MoneyStore(context);
        _audit = audit;
        _series = series;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Issues one credit note; refused requests store nothing and use no number.</summary>
    public async Task<CreditNoteResult> IssueAsync(CreditNoteRequest request, DateOnly issueDate, Actor issuer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return new CreditNoteResult(CreditNoteOutcome.ReasonRequired);
        }

        if (await _store.InvoiceAccountIdAsync(request.InvoiceId, cancellationToken) is not { } accountId)
        {
            return new CreditNoteResult(CreditNoteOutcome.InvoiceNotFound);
        }

        if (request.OperationId == Guid.Empty)
        {
            return new CreditNoteResult(CreditNoteOutcome.InvalidOperationId);
        }

        var write = new CreditWrite(request, issueDate, issuer, request.OperationId ?? Guid.NewGuid());
        return await AccountTransaction.RunAsync(
            _invoicing,
            accountId,
            token => IssueLockedAsync(write, token),
            token => StoredAsync(write, accountId, token),
            new CreditNoteResult(CreditNoteOutcome.Conflict),
            cancellationToken);
    }

    private static CreditPlan Plan(IssuedInvoice invoice, IReadOnlyDictionary<long, CreditedLine> credited, IReadOnlyList<CreditLineRequest>? requested)
    {
        var wanted = requested is null
            ? invoice.Lines.Select(line => new CreditLineRequest(line.Id, line.Quantity - (credited.GetValueOrDefault(line.Id)?.Quantity ?? 0m))).Where(want => want.Quantity > 0m).ToList()
            : requested.GroupBy(want => want.InvoiceLineId).Select(group => new CreditLineRequest(group.Key, group.Sum(want => want.Quantity))).ToList();
        if (wanted.Count == 0)
        {
            return CreditPlan.Refused(CreditNoteOutcome.ExceedsInvoiced);
        }

        var invoiceLines = invoice.Lines.ToDictionary(line => line.Id);
        var lines = new List<CreditNoteLine>();
        foreach (var want in wanted)
        {
            if (!invoiceLines.TryGetValue(want.InvoiceLineId, out var line))
            {
                return CreditPlan.Refused(CreditNoteOutcome.LineNotFound);
            }

            if (want.Quantity <= 0m)
            {
                return CreditPlan.Refused(CreditNoteOutcome.InvalidQuantity);
            }

            var before = credited.GetValueOrDefault(line.Id);
            var remainingQuantity = line.Quantity - (before?.Quantity ?? 0m);
            if (want.Quantity > remainingQuantity)
            {
                return CreditPlan.Refused(CreditNoteOutcome.ExceedsInvoiced);
            }

            var remainingCredit = -(line.Net + (before?.Net ?? 0m));
            var net = want.Quantity == remainingQuantity
                ? remainingCredit
                : Math.Max(CreditNoteMath.LineNet(new CreditQuantity(want.Quantity, line.UnitAmount)), remainingCredit);
            lines.Add(new CreditNoteLine { Position = lines.Count, InvoiceLineId = line.Id, Code = line.Code, Quantity = want.Quantity, UnitAmount = line.UnitAmount, Net = net });
        }

        return new CreditPlan(Refusal: null, lines);
    }

    private static CreditNoteTotals TotalsAfter(IssuedInvoice invoice, CreditedTotals before, IReadOnlyList<CreditNoteLine> lines)
    {
        var planned = CreditNoteMath.TotalsOfNets(lines.Select(line => line.Net), invoice.Vat);
        var remainingVat = -(invoice.VatAmount + before.VatAmount);
        var creditsLastNet = before.Net + planned.Net == -invoice.Net;
        var vat = creditsLastNet ? remainingVat : Math.Max(planned.VatAmount, remainingVat);
        return new CreditNoteTotals(planned.Net, vat, planned.Net + vat);
    }

    private static string AfterJson(CreditNote note) =>
        JsonSerializer.Serialize(new IssuedCreditNote(note.Number, note.InvoiceId, note.IssueDate, note.Reason, note.Net, note.VatAmount, note.Gross));

    private async Task<ExecutionResult<CreditNoteResult>> StoredAsync(CreditWrite write, Guid accountId, CancellationToken cancellationToken)
    {
        if (await _store.CreditNoteByOperationAsync(accountId, write.OperationId, cancellationToken) is not { } note)
        {
            return new ExecutionResult<CreditNoteResult>(successful: false, result: new CreditNoteResult(CreditNoteOutcome.InvoiceNotFound));
        }

        var replays = note.AccountId == accountId
            && note.InvoiceId == write.Request.InvoiceId
            && string.Equals(note.Reason, write.Request.Reason, StringComparison.Ordinal);
        return new ExecutionResult<CreditNoteResult>(successful: true, result: replays ? new CreditNoteResult(CreditNoteOutcome.Issued, note) : new CreditNoteResult(CreditNoteOutcome.Conflict));
    }

    private async Task<CreditNoteResult> IssueLockedAsync(CreditWrite write, CancellationToken cancellationToken)
    {
        var invoice = await _store.InvoiceWithLinesAsync(write.Request.InvoiceId, cancellationToken);
        var credited = await _store.CreditedLinesAsync(invoice.Id, cancellationToken);
        var plan = Plan(invoice, credited, write.Request.Lines);
        if (plan.Refusal is { } refused)
        {
            return new CreditNoteResult(refused);
        }

        var before = await _store.CreditedTotalsAsync(invoice.Id, cancellationToken);
        var totals = TotalsAfter(invoice, before, plan.Lines);
        if (before.Gross + totals.Gross < -invoice.Gross)
        {
            return new CreditNoteResult(CreditNoteOutcome.ExceedsInvoiced);
        }

        var sequence = await _invoicing.TakeNumberAsync(_series, write.IssueDate.Year, cancellationToken);
        var note = new CreditNote
        {
            OperationId = write.OperationId,
            Number = InvoicingStore.NumberOf(_series, write.IssueDate.Year, sequence),
            InvoiceId = invoice.Id,
            AccountId = invoice.AccountId,
            IssueDate = write.IssueDate,
            Reason = write.Request.Reason,
            Net = totals.Net,
            VatAmount = totals.VatAmount,
            Gross = totals.Gross,
            Vat = invoice.Vat,
            IssuedBy = write.Issuer,
            Lines = [.. plan.Lines],
        };
        _store.Add(note);
        await _audit.WriteAsync(new BillingAuditEntry(note.AccountId, IssuedAction, write.Issuer, _clock.GetUtcNow().UtcDateTime, BeforeJson: null, AfterJson(note)), cancellationToken);
        await _store.SaveAsync(cancellationToken);
        return new CreditNoteResult(CreditNoteOutcome.Issued, note);
    }

    private sealed record IssuedCreditNote(string Number, long InvoiceId, DateOnly IssueDate, string Reason, decimal Net, decimal VatAmount, decimal Gross);

    private sealed record CreditWrite(CreditNoteRequest Request, DateOnly IssueDate, Actor Issuer, Guid OperationId);

    private sealed record CreditPlan(CreditNoteOutcome? Refusal, IReadOnlyList<CreditNoteLine> Lines)
    {
        public static CreditPlan Refused(CreditNoteOutcome outcome) => new(outcome, []);
    }
}
