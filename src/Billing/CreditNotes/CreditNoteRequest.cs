namespace Billing;

/// <summary>A credit note against one issued invoice; no lines credits what is left of every line.</summary>
public sealed record CreditNoteRequest(long InvoiceId, string Reason, IReadOnlyList<CreditLineRequest>? Lines, Guid? OperationId = null);
