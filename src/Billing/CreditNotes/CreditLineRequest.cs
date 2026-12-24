namespace Billing;

/// <summary>Credit this quantity of one issued invoice line.</summary>
public sealed record CreditLineRequest(long InvoiceLineId, decimal Quantity);
