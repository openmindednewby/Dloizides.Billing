namespace Billing.EntityFrameworkCore;

internal sealed record CreditedTotals
{
    public static readonly CreditedTotals None = new() { Net = 0m, VatAmount = 0m, Gross = 0m };

    public required decimal Net { get; init; }

    public required decimal VatAmount { get; init; }

    public required decimal Gross { get; init; }
}
