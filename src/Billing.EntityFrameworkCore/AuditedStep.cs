namespace Billing.EntityFrameworkCore;

internal sealed record AuditedStep(string Action, string? BeforeJson, string? AfterJson);
