namespace Billing.Rating;

internal static class Money
{
    private const int Cents = 2;

    public static decimal Round(decimal amount) => Math.Round(amount, Cents, MidpointRounding.AwayFromZero);
}
