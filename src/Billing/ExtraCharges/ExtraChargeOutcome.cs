namespace Billing;

public enum ExtraChargeOutcome
{
    Saved,
    AccountNotFound,
    AccountClosed,
    ChargeNotFound,
    InvalidName,
    InvalidAmount,
    InvalidKind,
    InvalidMonths,
    MonthInvoiced,
    AlreadyInvoiced,
    AlreadyReplaced,
    Conflict,
    InvalidOperationId,
}
