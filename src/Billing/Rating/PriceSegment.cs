namespace Billing.Rating;

internal sealed record PriceSegment(PriceSchedule Price, DateOnly From, DateOnly ToExclusive)
{
    public int Days => ToExclusive.DayNumber - From.DayNumber;

    public DateOnly LastDay => ToExclusive.AddDays(-1);
}
