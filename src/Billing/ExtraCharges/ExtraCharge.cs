namespace Billing;

/// <summary>A named charge added to one account, once or every month; only its last month and its removal change after saving.</summary>
public sealed class ExtraCharge
{
    public long Id { get; init; }

    public required Guid OperationId { get; init; }

    public required Guid AccountId { get; init; }

    public required string Name { get; init; }

    public required decimal Amount { get; init; }

    public required ChargeKind Kind { get; init; }

    public required BillingMonth FirstMonth { get; init; }

    public BillingMonth? LastMonth { get; set; }

    public BillingMonth? AddedLastMonth { get; init; }

    public long? ReplacesId { get; init; }

    public DateTime? RemovedAtUtc { get; set; }

    public required Actor AddedBy { get; init; }

    public required DateTime AddedAtUtc { get; init; }

    public ChargeCode Code => Kind == ChargeKind.OneOff ? ChargeCode.Once(Id) : ChargeCode.Monthly(Id);
}
