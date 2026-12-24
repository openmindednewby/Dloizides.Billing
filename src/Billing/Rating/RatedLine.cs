namespace Billing.Rating;

public sealed record RatedLine
{
    public required ChargeCode Code { get; init; }

    public required decimal Quantity { get; init; }

    public required decimal UnitAmount { get; init; }

    public required DateOnly From { get; init; }

    public required DateOnly To { get; init; }

    public required decimal Net { get; init; }

    public required IReadOnlyList<long> LedgerRowIds { get; init; }
}
