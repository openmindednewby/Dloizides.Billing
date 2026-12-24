namespace Billing;

/// <summary>One payment reminder for an overdue invoice, sent at a number of days after its due date.</summary>
public sealed record DunningReminder(Guid AccountId, long InvoiceId, string InvoiceNumber, DateOnly DueDate, int DaysAfterDue, decimal OpenAmount);
