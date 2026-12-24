namespace Billing.Rating;

public sealed record RatedPeriod
{
    public required Guid AccountId { get; init; }

    public required BillingMonth Month { get; init; }

    public required IReadOnlyList<RatedLine> Lines { get; init; }

    public required decimal Net { get; init; }

    public required decimal VatAmount { get; init; }

    public required decimal Gross { get; init; }

    public string? VatText { get; init; }
}
