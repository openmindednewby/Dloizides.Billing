namespace Billing;

/// <summary>The outcome of issuing one draft, with the invoice when issued or the new draft when the old one was stale.</summary>
public sealed record IssueResult(long DraftId, IssueOutcome Outcome, IssuedInvoice? Invoice = null, InvoiceDraft? RedraftedDraft = null);
