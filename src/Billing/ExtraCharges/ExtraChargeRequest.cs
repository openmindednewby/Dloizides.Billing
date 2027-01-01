namespace Billing;

/// <summary>Add one extra charge, or replace an earlier one from the new charge's first month.</summary>
public sealed record ExtraChargeRequest
{
    public required Guid OperationId { get; init; }

    public required Guid AccountId { get; init; }

    public required string Name { get; init; }

    public required decimal Amount { get; init; }

    public required ChargeKind Kind { get; init; }

    public required BillingMonth FirstMonth { get; init; }

    public BillingMonth? LastMonth { get; init; }

    public long? ReplacesId { get; init; }
}
