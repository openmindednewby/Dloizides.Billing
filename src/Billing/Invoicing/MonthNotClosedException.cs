namespace Billing;

public sealed class MonthNotClosedException : InvalidOperationException
{
    public MonthNotClosedException(BillingMonth month)
        : base($"Month {month.Year}-{month.Month:D2} has not ended yet; it cannot be drafted.")
    {
        Month = month;
    }

    public BillingMonth Month { get; }
}
