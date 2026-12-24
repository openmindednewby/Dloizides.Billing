namespace Billing;

public sealed record HoldInterval(DateTime FromUtc, DateTime? ToUtc);
