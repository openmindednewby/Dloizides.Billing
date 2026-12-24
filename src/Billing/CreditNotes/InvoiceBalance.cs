namespace Billing;

/// <summary>An issued invoice's gross, credited and paid sums and the amount still open.</summary>
public sealed record InvoiceBalance(long InvoiceId, decimal Gross, decimal Credited, decimal Paid, decimal Open, IReadOnlyList<string> CreditNoteNumbers);
