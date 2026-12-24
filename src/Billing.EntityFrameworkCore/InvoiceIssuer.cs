using System.Globalization;
using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.EntityFrameworkCore;

/// <summary>Issues drafts as numbered, append-only invoices; one transaction per invoice, numbers gap-free per series and year.</summary>
public sealed class InvoiceIssuer
{
    public const string DefaultSeries = "INV";
    public const int PaymentTermDays = 30;

    private static readonly Action<ILogger, long, Exception?> LogIssueFailed = LoggerMessage.Define<long>(
        LogLevel.Error,
        new EventId(7411, "InvoiceIssueFailed"),
        "Issuing draft {DraftId} failed; no invoice number was used");

    private readonly IRatingEngine _engine;
    private readonly InvoicingStore _store;
    private readonly string _series;
    private readonly ILogger<InvoiceIssuer> _logger;

    public InvoiceIssuer(BillingDbContext context, IRatingEngine engine)
        : this(context, engine, DefaultSeries)
    {
    }

    public InvoiceIssuer(BillingDbContext context, IRatingEngine engine, string series, ILogger<InvoiceIssuer>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(series);
        _engine = engine;
        _store = new InvoicingStore(context);
        _series = series;
        _logger = logger ?? NullLogger<InvoiceIssuer>.Instance;
    }

    /// <summary>Issues one draft; a stale draft is re-rated and returned instead, a failed write leaves no number used.</summary>
    public async Task<IssueResult> IssueAsync(long draftId, DateOnly issueDate, Actor issuer, CancellationToken cancellationToken)
    {
        try
        {
            return await _store.ExecutionStrategy().ExecuteAsync(
                new IssueRequest(draftId, issueDate, issuer),
                (_, request, token) => IssueInTransactionAsync(request, token),
                (_, request, token) => VerifyIssuedAsync(request, token),
                cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            LogIssueFailed(_logger, draftId, exception);
            return new IssueResult(draftId, IssueOutcome.Failed);
        }
    }

    /// <summary>Issues each draft in order in its own transaction, so one failure stops only that invoice.</summary>
    public async Task<IReadOnlyList<IssueResult>> IssueManyAsync(IEnumerable<long> draftIds, DateOnly issueDate, Actor issuer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draftIds);
        var results = new List<IssueResult>();
        foreach (var draftId in draftIds)
        {
            results.Add(await IssueAsync(draftId, issueDate, issuer, cancellationToken));
        }

        return results;
    }

    private static IssuedInvoice Freeze(InvoiceDraft draft, RatedPeriod period, VatTreatment vat, IssueRequest request, string number) =>
        new()
        {
            Number = number,
            AccountId = draft.AccountId,
            Month = draft.Month,
            DraftId = draft.Id,
            IssueDate = request.IssueDate,
            DueDate = request.IssueDate.AddDays(PaymentTermDays),
            Net = period.Net,
            VatAmount = period.VatAmount,
            Gross = period.Gross,
            Vat = vat,
            IssuedBy = request.Issuer,
            Lines = period.Lines.Select((line, position) => new InvoiceLine
            {
                Position = position,
                Code = line.Code,
                Quantity = line.Quantity,
                UnitAmount = line.UnitAmount,
                From = line.From,
                To = line.To,
                Net = line.Net,
                LedgerRowIds = [.. line.LedgerRowIds],
            }).ToList(),
        };

    private async Task<ExecutionResult<IssueResult>> VerifyIssuedAsync(IssueRequest request, CancellationToken cancellationToken)
    {
        _store.ForgetTracked();
        var issued = await _store.IssuedForDraftAsync(request.DraftId, cancellationToken);
        return issued is null
            ? new ExecutionResult<IssueResult>(successful: false, result: new IssueResult(request.DraftId, IssueOutcome.Failed))
            : new ExecutionResult<IssueResult>(successful: true, result: new IssueResult(request.DraftId, IssueOutcome.Issued, issued));
    }

    private async Task<IssueResult> IssueInTransactionAsync(IssueRequest request, CancellationToken cancellationToken)
    {
        _store.ForgetTracked();
        await using var transaction = await _store.BeginTransactionAsync(cancellationToken);
        var accountId = await _store.DraftAccountIdAsync(request.DraftId, cancellationToken);
        if (accountId is not { } lockedAccount)
        {
            return new IssueResult(request.DraftId, IssueOutcome.NotFound);
        }

        await _store.LockAccountAsync(lockedAccount, cancellationToken);
        var draft = await _store.DraftAsync(request.DraftId, cancellationToken);

        if (draft.IssuedInvoiceNumber is not null)
        {
            return new IssueResult(draft.Id, IssueOutcome.AlreadyIssued);
        }

        var account = await _store.AccountAsync(draft.AccountId, cancellationToken);
        var warnings = InvoicingStore.WarningsFor(account);
        if (warnings.Count > 0 || account.Vat is not { } vat)
        {
            return new IssueResult(draft.Id, IssueOutcome.MissingDetails);
        }

        if (await _store.RatingInputAsync(account, draft.Month, cancellationToken) is not { } input)
        {
            return new IssueResult(draft.Id, IssueOutcome.Covered);
        }

        var period = _engine.Rate(input);
        if (!draft.Matches(period))
        {
            draft.Replace(period, warnings);
            await _store.SaveAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new IssueResult(draft.Id, IssueOutcome.StaleRedrafted, RedraftedDraft: draft);
        }

        var sequence = await _store.TakeNumberAsync(_series, request.IssueDate.Year, cancellationToken);
        var number = string.Create(CultureInfo.InvariantCulture, $"{_series}-{request.IssueDate.Year}-{sequence:D4}");
        var invoice = Freeze(draft, period, vat, request, number);
        draft.IssuedInvoiceNumber = invoice.Number;
        await _store.AddIssuedAsync(invoice, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new IssueResult(draft.Id, IssueOutcome.Issued, invoice);
    }

    private sealed record IssueRequest(long DraftId, DateOnly IssueDate, Actor Issuer);
}
