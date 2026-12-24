namespace Billing.Documents;

/// <summary>An invoice line with every ledger row behind it; the rows sum to the line amount.</summary>
public sealed record InvoiceCsvLine(int LineNumber, string Code, decimal Amount, IReadOnlyList<InvoiceCsvCharge> Charges);
