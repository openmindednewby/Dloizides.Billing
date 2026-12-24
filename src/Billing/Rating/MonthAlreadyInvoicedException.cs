namespace Billing.Rating;

public sealed class MonthAlreadyInvoicedException : InvalidOperationException
{
    public MonthAlreadyInvoicedException(BillingMonth month)
        : base($"Month {month.Year:D4}-{month.Month:D2} already has an issued invoice; correct it with a credit note.")
    {
        Month = month;
    }

    public BillingMonth Month { get; }
}
