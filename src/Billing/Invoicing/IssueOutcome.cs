namespace Billing;

public enum IssueOutcome
{
    Issued,
    StaleRedrafted,
    AlreadyIssued,
    MissingDetails,
    NotFound,
    Failed,
    Covered,
}
