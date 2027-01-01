namespace Billing;

/// <summary>Credit this quantity of one issued invoice line, or with OfAmount a net amount in cents.</summary>
public sealed record CreditLineRequest(long InvoiceLineId, decimal Quantity)
{
    public decimal? Amount { get; init; }

    /// <summary>Credit a positive net amount of the line, at most what is left of it.</summary>
    public static CreditLineRequest OfAmount(long invoiceLineId, decimal amount) => new(invoiceLineId, Quantity: 0m) { Amount = amount };
}
