namespace Billing;

/// <summary>A detail missing on the account that stops its draft from being issued.</summary>
public enum DraftWarning
{
    MissingVatTreatment,
    MissingBillingEmail,
}
