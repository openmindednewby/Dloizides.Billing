namespace Billing;

public readonly record struct BillingMonth(int Year, int Month)
{
    public DateOnly Start => new(Year, Month, 1);

    public DateOnly NextStart => Start.AddMonths(1);

    public DateOnly LastDay => NextStart.AddDays(-1);

    public int Days => DateTime.DaysInMonth(Year, Month);

    public static BillingMonth Of(DateOnly day) => new(day.Year, day.Month);

    public static BillingMonth Of(DateTime utc) => new(utc.Year, utc.Month);

    public BillingMonth Next() => Of(NextStart);
}
