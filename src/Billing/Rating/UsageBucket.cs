namespace Billing.Rating;

/// <summary>The uses of one UTC month, code and unit price, with the ledger row behind each use in row id order.</summary>
public sealed record UsageBucket
{
    public required BillingMonth Month { get; init; }

    public required ChargeCode Code { get; init; }

    public required decimal UnitAmount { get; init; }

    public required IReadOnlyList<long> LedgerRowIds { get; init; }
}
