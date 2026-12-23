namespace Billing;

/// <summary>Who caused a billing row: the user id and the account the user belongs to.</summary>
public sealed record Actor(string UserId, Guid TenantId);
