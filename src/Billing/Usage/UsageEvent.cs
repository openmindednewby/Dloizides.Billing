namespace Billing;

/// <summary>One append-only billable use; unique per account, code and subject, so a retry is a no-op.</summary>
public sealed class UsageEvent
{
    public long Id { get; init; }

    public required Guid AccountId { get; init; }

    public required ChargeCode Code { get; init; }

    public required string SubjectId { get; init; }

    public required Actor Actor { get; init; }

    /// <summary>True when the actor acted from a parent account on this account's behalf.</summary>
    public bool ActorIsParent { get; init; }

    public required string Channel { get; init; }

    public required DateTime OccurredAtUtc { get; init; }

    public required decimal UnitPriceInForce { get; init; }
}
