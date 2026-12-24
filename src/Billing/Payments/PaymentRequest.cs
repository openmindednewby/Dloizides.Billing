namespace Billing;

/// <summary>A payment received against one issued invoice.</summary>
public sealed record PaymentRequest(long InvoiceId, DateOnly PaidOn, decimal Amount, string Reference, Guid? OperationId = null);
