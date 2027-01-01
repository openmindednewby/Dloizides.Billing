namespace Billing;

public enum CreditNoteOutcome
{
    Issued,
    ReasonRequired,
    InvoiceNotFound,
    LineNotFound,
    InvalidQuantity,
    ExceedsInvoiced,
    Conflict,
    InvalidOperationId,
    InvalidAmount,
}
