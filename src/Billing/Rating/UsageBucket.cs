namespace Billing.Rating;

public sealed record UsageBucket
{
    public required BillingMonth Month { get; init; }

    public required ChargeCode Code { get; init; }

    public required decimal UnitAmount { get; init; }

    public required IReadOnlyList<long> LedgerRowIds { get; init; }
}
