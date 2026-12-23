namespace Billing;

/// <summary>Billing state of an account: missing details, billable, or closed.</summary>
public enum AccountStatus
{
    Incomplete,
    Active,
    Closed,
}
