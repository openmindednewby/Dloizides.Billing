namespace Billing.EntityFrameworkCore;

/// <summary>Issues numbered append-only credit notes, whole or part, never over what was invoiced.</summary>
public sealed class CreditNoteIssuer
{
    private readonly InvoicingStore _invoicing;
    private readonly MoneyStore _store;
    private readonly string _series;

    public CreditNoteIssuer(BillingDbContext context, string series)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(series);
        _invoicing = new InvoicingStore(context);
        _store = new MoneyStore(context);
        _series = series;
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

        return await AccountTransaction.RunAsync(_invoicing, accountId, token => IssueLockedAsync(new CreditWrite(request, issueDate, issuer), token), cancellationToken);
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

    private async Task<CreditNoteResult> IssueLockedAsync(CreditWrite write, CancellationToken cancellationToken)
    {
        var invoice = await _store.InvoiceWithLinesAsync(write.Request.InvoiceId, cancellationToken);
        var credited = await _store.CreditedLinesAsync(invoice.Id, cancellationToken);
        var plan = Plan(invoice, credited, write.Request.Lines);
        if (plan.Refusal is { } refused)
        {
            return new CreditNoteResult(refused);
        }

        var totals = CreditNoteMath.TotalsOfNets(plan.Lines.Select(line => line.Net), invoice.Vat);
        var sequence = await _invoicing.TakeNumberAsync(_series, write.IssueDate.Year, cancellationToken);
        var note = new CreditNote
        {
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
        await _store.SaveAsync(cancellationToken);
        return new CreditNoteResult(CreditNoteOutcome.Issued, note);
    }

    private sealed record CreditWrite(CreditNoteRequest Request, DateOnly IssueDate, Actor Issuer);

    private sealed record CreditPlan(CreditNoteOutcome? Refusal, IReadOnlyList<CreditNoteLine> Lines)
    {
        public static CreditPlan Refused(CreditNoteOutcome outcome) => new(outcome, []);
    }
}
