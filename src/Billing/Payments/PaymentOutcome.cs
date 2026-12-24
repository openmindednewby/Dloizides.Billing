namespace Billing;

public enum PaymentOutcome
{
    Recorded,
    ReferenceRequired,
    InvalidAmount,
    InvoiceNotFound,
    Conflict,
    InvalidOperationId,
}
