namespace Billing;

/// <summary>A span during which a seat was open; ClosedUtc is null while still open.</summary>
public sealed record SeatInterval(Guid AccountId, string SeatId, DateTime OpenedUtc, DateTime? ClosedUtc);
