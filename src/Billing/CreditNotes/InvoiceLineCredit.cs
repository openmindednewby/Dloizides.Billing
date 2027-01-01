namespace Billing;

/// <summary>How much of one issued invoice line's net was credited and how much is left, both positive.</summary>
public sealed record InvoiceLineCredit(long InvoiceLineId, decimal Credited, decimal Left);
