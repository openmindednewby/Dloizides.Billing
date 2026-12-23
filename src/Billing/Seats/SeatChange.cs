namespace Billing;

/// <summary>An append-only seat open or close row; a close is a second row, never an update.</summary>
public sealed class SeatChange
{
    public long Id { get; init; }

    public required Guid AccountId { get; init; }

    public required string SeatId { get; init; }

    public required SeatChangeKind Kind { get; init; }

    public required DateTime AtUtc { get; init; }

    public required Actor Actor { get; init; }

    public required string Channel { get; init; }
}
