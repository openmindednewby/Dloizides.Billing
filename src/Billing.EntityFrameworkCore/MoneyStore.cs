using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore;

internal sealed class MoneyStore
{
    private readonly BillingDbContext _context;

    public MoneyStore(BillingDbContext context)
    {
        _context = context;
    }

    public void Add<T>(T row)
        where T : class => _context.Add(row);

    public Task SaveAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);

    public Task<bool> AccountExistsAsync(Guid accountId, CancellationToken cancellationToken) =>
        _context.Accounts.AnyAsync(account => account.AccountId == accountId, cancellationToken);

    public Task<Guid?> InvoiceAccountIdAsync(long invoiceId, CancellationToken cancellationToken) =>
        _context.IssuedInvoices
            .Where(invoice => invoice.Id == invoiceId)
            .Select(invoice => (Guid?)invoice.AccountId)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<IssuedInvoice> InvoiceWithLinesAsync(long invoiceId, CancellationToken cancellationToken) =>
        _context.IssuedInvoices
            .AsNoTracking()
            .Include(invoice => invoice.Lines.OrderBy(line => line.Position))
            .SingleAsync(invoice => invoice.Id == invoiceId, cancellationToken);

    public Task<Dictionary<long, CreditedLine>> CreditedLinesAsync(long invoiceId, CancellationToken cancellationToken, long beforeNoteId = long.MaxValue) =>
        _context.CreditNotes
            .Where(note => note.InvoiceId == invoiceId && note.Id < beforeNoteId)
            .SelectMany(note => note.Lines)
            .GroupBy(line => line.InvoiceLineId)
            .Select(group => new CreditedLine { InvoiceLineId = group.Key, Quantity = group.Sum(line => line.Quantity), Net = group.Sum(line => line.Net) })
            .ToDictionaryAsync(line => line.InvoiceLineId, cancellationToken);

    public async Task<IReadOnlyList<InvoiceLineCredit>> LineCreditsAsync(long invoiceId, CancellationToken cancellationToken)
    {
        var credited = await CreditedLinesAsync(invoiceId, cancellationToken);
        var lines = await _context.InvoiceLines
            .Where(line => line.InvoiceId == invoiceId)
            .OrderBy(line => line.Position)
            .Select(line => new { line.Id, line.Net })
            .ToListAsync(cancellationToken);
        return lines.ConvertAll(line =>
        {
            var creditedNet = credited.TryGetValue(line.Id, out var before) ? -before.Net : 0m;
            return new InvoiceLineCredit(line.Id, creditedNet, line.Net - creditedNet);
        });
    }

    public Task<PaymentRecord?> PaymentByOperationAsync(Guid accountId, Guid operationId, CancellationToken cancellationToken) =>
        _context.PaymentRecords
            .AsNoTracking()
            .Where(payment => payment.OperationId == operationId)
            .OrderByDescending(payment => payment.AccountId == accountId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<CreditNote?> CreditNoteByOperationAsync(Guid accountId, Guid operationId, CancellationToken cancellationToken) =>
        _context.CreditNotes
            .AsNoTracking()
            .Include(note => note.Lines.OrderBy(line => line.Position))
            .Where(note => note.OperationId == operationId)
            .OrderByDescending(note => note.AccountId == accountId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<AccessHoldEvent?> HoldEventByOperationAsync(Guid accountId, AccessHoldEventKind kind, Guid operationId, CancellationToken cancellationToken) =>
        _context.AccessHoldEvents
            .AsNoTracking()
            .Where(row => row.Kind == kind && row.OperationId == operationId)
            .OrderByDescending(row => row.AccountId == accountId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HoldEventExistsAsync(Guid accountId, AccessHoldEventKind kind, Guid operationId, CancellationToken cancellationToken) =>
        _context.AccessHoldEvents.AnyAsync(row => row.AccountId == accountId && row.Kind == kind && row.OperationId == operationId, cancellationToken);

    public async Task<CreditedTotals> CreditedTotalsAsync(long invoiceId, CancellationToken cancellationToken) =>
        await _context.CreditNotes
            .Where(note => note.InvoiceId == invoiceId)
            .GroupBy(note => note.InvoiceId)
            .Select(group => new CreditedTotals { Net = group.Sum(note => note.Net), VatAmount = group.Sum(note => note.VatAmount), Gross = group.Sum(note => note.Gross) })
            .SingleOrDefaultAsync(cancellationToken)
        ?? CreditedTotals.None;

    public Task<List<string>> UnpaidNumbersDueOnOrBeforeAsync(Guid accountId, DateOnly lastDueDate, CancellationToken cancellationToken) =>
        OpenInvoices()
            .Where(invoice => invoice.AccountId == accountId && invoice.DueDate <= lastDueDate && invoice.Open > 0m)
            .OrderBy(invoice => invoice.Id)
            .Select(invoice => invoice.Number)
            .ToListAsync(cancellationToken);

    public async Task<InvoiceBalance?> BalanceAsync(long invoiceId, CancellationToken cancellationToken)
    {
        var gross = await _context.IssuedInvoices
            .Where(invoice => invoice.Id == invoiceId)
            .Select(invoice => (decimal?)invoice.Gross)
            .SingleOrDefaultAsync(cancellationToken);
        if (gross is not { } invoiceGross)
        {
            return null;
        }

        var credits = await _context.CreditNotes
            .Where(note => note.InvoiceId == invoiceId)
            .OrderBy(note => note.Id)
            .Select(note => new { note.Number, note.Gross })
            .ToListAsync(cancellationToken);
        var paid = await _context.PaymentRecords.Where(payment => payment.InvoiceId == invoiceId).SumAsync(payment => payment.Amount, cancellationToken);
        var credited = credits.Sum(note => note.Gross);
        return new InvoiceBalance(invoiceId, invoiceGross, credited, paid, invoiceGross + credited - paid, credits.ConvertAll(note => note.Number));
    }

    public Task<decimal> OpenAmountAsync(long invoiceId, CancellationToken cancellationToken) =>
        OpenInvoices().Where(invoice => invoice.Id == invoiceId).Select(invoice => invoice.Open).SingleAsync(cancellationToken);

    public Task<List<OpenInvoice>> UnpaidDueOnOrBeforeAsync(DateOnly lastDueDate, CancellationToken cancellationToken) =>
        OpenInvoices()
            .Where(invoice => invoice.DueDate <= lastDueDate && invoice.Open > 0m)
            .OrderBy(invoice => invoice.Id)
            .ToListAsync(cancellationToken);

    public Task<decimal> OverdueTotalAsync(Guid accountId, DateOnly today, CancellationToken cancellationToken) =>
        OpenInvoices()
            .Where(invoice => invoice.AccountId == accountId && invoice.DueDate < today && invoice.Open > 0m)
            .SumAsync(invoice => invoice.Open, cancellationToken);

    public Task<List<SentReminder>> SentRemindersAsync(IReadOnlyCollection<long> invoiceIds, CancellationToken cancellationToken) =>
        _context.SentReminders.Where(row => invoiceIds.Contains(row.InvoiceId)).ToListAsync(cancellationToken);

    public async Task<HoldState> HoldStateAsync(Guid accountId, DateTime atUtc, CancellationToken cancellationToken)
    {
        var events = await _context.AccessHoldEvents
            .AsNoTracking()
            .Where(row => row.AccountId == accountId && row.AtUtc <= atUtc)
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        return HoldState.Of(events);
    }

    public async Task<bool> AutoBlockOnAsync(Guid accountId, DateOnly today, CancellationToken cancellationToken)
    {
        var value = await AutoBlockInForce(accountId, today).Select(setting => setting.ValueJson).FirstOrDefaultAsync(cancellationToken);
        return value is null || JsonSerializer.Deserialize<bool>(value);
    }

    public Task<bool> UsesGlobalAutoBlockAsync(Guid accountId, DateOnly today, CancellationToken cancellationToken) =>
        AutoBlockInForce(accountId, today).Select(setting => setting.Scope == SettingScope.Global).FirstOrDefaultAsync(cancellationToken);

    private IQueryable<BillingSetting> AutoBlockInForce(Guid accountId, DateOnly today) =>
        _context.BillingSettings
            .Where(setting => setting.Key == BillingSettingKeys.AutoBlock && setting.EffectiveFrom <= today)
            .Where(setting => setting.Scope == SettingScope.Global || setting.AccountId == accountId)
            .OrderByDescending(setting => setting.AccountId == accountId)
            .ThenByDescending(setting => setting.EffectiveFrom)
            .ThenByDescending(setting => setting.Id);

    private IQueryable<OpenInvoice> OpenInvoices() =>
        _context.IssuedInvoices.Select(invoice => new OpenInvoice
        {
            Id = invoice.Id,
            AccountId = invoice.AccountId,
            Number = invoice.Number,
            DueDate = invoice.DueDate,
            Open = invoice.Gross
                + _context.CreditNotes.Where(note => note.InvoiceId == invoice.Id).Sum(note => note.Gross)
                - _context.PaymentRecords.Where(payment => payment.InvoiceId == invoice.Id).Sum(payment => payment.Amount),
        });
}
