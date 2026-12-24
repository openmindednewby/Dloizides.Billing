namespace Billing;

/// <summary>The outcome of a credit note request, with the note when issued.</summary>
public sealed record CreditNoteResult(CreditNoteOutcome Outcome, CreditNote? Note = null);
