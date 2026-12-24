namespace Billing.Rating;

internal static class UtcDay
{
    public static DateTime Start(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
}
