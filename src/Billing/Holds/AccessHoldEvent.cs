namespace Billing;

/// <summary>An append-only hold event of one account: placed, postponed until a date, or lifted.</summary>
public sealed class AccessHoldEvent
{
    public long Id { get; init; }

    public required Guid OperationId { get; init; }

    public required Guid AccountId { get; init; }

    public required AccessHoldEventKind Kind { get; init; }

    public required HoldReason Reason { get; init; }

    public required string Note { get; init; }

    public DateOnly? Until { get; init; }

    public required Actor Actor { get; init; }

    public required DateTime AtUtc { get; init; }
}
