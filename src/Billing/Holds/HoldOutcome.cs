namespace Billing;

public enum HoldOutcome
{
    Done,
    ReasonRequired,
    AccountNotFound,
    AlreadyOnHold,
    NotOnHold,
    Conflict,
    InvalidOperationId,
}
