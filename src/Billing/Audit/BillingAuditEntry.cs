namespace Billing;

/// <summary>One audited change to a mutable billing row, with its state before and after as JSON.</summary>
public sealed record BillingAuditEntry(Guid AccountId, string Action, Actor Actor, DateTime AtUtc, string? BeforeJson, string? AfterJson);
