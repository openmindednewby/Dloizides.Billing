namespace Billing;

/// <summary>What the account's own users see of a hold: active, since when, and the overdue total.</summary>
public sealed record HoldStatus(bool Active, DateTime? SinceUtc, decimal OverdueTotal);
