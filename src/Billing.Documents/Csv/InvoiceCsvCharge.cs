namespace Billing.Documents;

/// <summary>One ledger row behind an invoice line, as written to the CSV export.</summary>
public sealed record InvoiceCsvCharge(long LedgerRowId, DateTime OccurredAtUtc, decimal Quantity, decimal UnitAmount, decimal Amount);
